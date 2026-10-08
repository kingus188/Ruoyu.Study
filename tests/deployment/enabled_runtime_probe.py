#!/usr/bin/env python3
"""Controlled real Student-enabled Local/Platform production Host verification."""
import argparse
import base64
import datetime
import hashlib
import http.client
import http.server
import importlib.util
import json
import os
import pathlib
import re
import resource
import secrets
import shutil
import signal
import socket
import ssl
import struct
import subprocess
import sys
import threading
import traceback
import time
import urllib.parse
import urllib.request
import urllib.error
import uuid
import zlib

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import strict_local_probe as strict
from runtime_transport import CommitTransport, StudentTransport, S3Transport
Failure, require, oidc = strict.Failure, strict.require, strict.oidc


def fixture(path):
    config = strict.fixture(path)
    require(re.fullmatch(r'[^\s]+@sha256:[a-f0-9]{64}', config.get('runtime_image', '')) is not None, 'FIXTURE_RUNTIME_IMAGE')
    control = config.get('issuer_control', {})
    for key in ('container', 'label', 'owner'):
        require(isinstance(control.get(key), str) and re.fullmatch(r'[A-Za-z0-9_.-]+', control[key]), 'FIXTURE_ISSUER_CONTROL')
    return config


def docker_inventory():
    ids = strict.command(['docker', 'ps', '-aq']).decode().split()
    objects = json.loads(strict.command(['docker', 'inspect', *ids])) if ids else []
    return [{'id': v['Id'], 'name': v['Name'].lstrip('/'), 'image': v['Image'],
             'running': v['State']['Running'], 'started_at': v['State']['StartedAt'],
             'finished_at': v['State']['FinishedAt'], 'restart_count': v['RestartCount'],
             'networks': sorted(v['NetworkSettings']['Networks']),
             'mounts': sorted(v['Mounts'], key=lambda mount: mount['Destination'])}
            for v in objects]


def owned_container(name, label, owner):
    values = json.loads(strict.command(['docker', 'inspect', name]))
    require(len(values) == 1 and values[0]['Name'] == '/' + name
            and values[0]['Config'].get('Labels', {}).get(label) == owner, 'RESOURCE_OWNER')
    return values[0]


def sql(args, database, query):
    require(re.fullmatch(r'[a-z0-9_]+', database), 'OWNED_DATABASE_NAME')
    result = subprocess.run(['docker', 'exec', '-i', args.pg_container, 'psql', '-X', '-At',
                             '-v', 'ON_ERROR_STOP=1', '-U', args.pg_user, '-d', database],
                            input=query.encode(), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if result.returncode:
        (args.private / 'last-sql-error.log').write_bytes(result.stderr)
        raise Failure('OWNED_SQL')
    return result.stdout.decode()


def quote(value):
    return "'" + str(value).replace("'", "''") + "'"


def facts(args, database):
    tables = sql(args, database, "SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
    result = {}
    for table in tables:
        rows = sql(args, database, 'SELECT row_to_json(x)::text FROM "' + table.replace('"', '""') + '" x ORDER BY row_to_json(x)::text COLLATE "C"')
        result[table] = {'rows': len(rows.splitlines()), 'sha256': hashlib.sha256(rows.encode()).hexdigest()}
    return result



def row_snapshot(args, database):
    """A repeatable-read, lossless owned snapshot for precise restart diagnostics."""
    tables = sql(args, database, "SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename").splitlines()
    query = 'BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;'
    for table in tables:
        identifier = '"' + table.replace('"', '""') + '"'
        query += "SELECT json_build_object('table'," + quote(table) + ",'rows',coalesce(json_agg(row_to_json(x)::text ORDER BY row_to_json(x)::text COLLATE \"C\"),'[]'::json)) FROM " + identifier + ' x;'
    query += 'COMMIT;'
    return {row['table']: row['rows'] for line in sql(args, database, query).splitlines() if line.startswith('{') for row in [json.loads(line)]}


def row_facts(snapshot):
    return {table: {'rows': len(rows), 'sha256': hashlib.sha256(('\n'.join(rows) + ('\n' if rows else '')).encode()).hexdigest()} for table, rows in snapshot.items()}



def restart_facts(before, after, student_db, window=None, worker_log=''):
    """Keep every durable field exact; prove only this worker's three restart saves."""
    require(set(before) == set(after), 'RESTART_DATABASE_SET')
    changes = []
    for database, tables in before.items():
        require(set(tables) == set(after[database]), 'RESTART_TABLE_SET')
        for table, rows in tables.items():
            observed = after[database][table]
            if rows == observed: continue
            require(database == student_db and table == 'image_upload_record' and window is not None, 'RESTART_FIXED_TABLE_CHANGED')
            old = {json.loads(row)['id']: json.loads(row) for row in rows}
            new = {json.loads(row)['id']: json.loads(row) for row in observed}
            require(len(old) == len(rows) and len(new) == len(observed) and set(old) == set(new), 'RESTART_CURRENT_ROW_SET')
            for ident, value in old.items():
                current = new[ident]
                if value == current: continue
                columns = {key for key in value if value[key] != current.get(key)}
                require(set(value) == set(current) and columns == {'updated_at', 'version', 'processing_entered_at'} and value['status'] == current['status'] == 2 and current['version'] == value['version'] + 3, 'RESTART_CURRENT_FIXED_FACTS')
                entered = datetime.datetime.fromisoformat(current['processing_entered_at']).timestamp()
                updated = datetime.datetime.fromisoformat(current['updated_at']).timestamp()
                require(window[0] <= entered <= updated <= window[1] and entered > datetime.datetime.fromisoformat(value['processing_entered_at']).timestamp(), 'RESTART_METADATA_WINDOW')
                require(('Upload record ' + ident + ': classified ') in worker_log, 'RESTART_CLASSIFICATION_CAUSE')
                changes.append({'id_sha256': hashlib.sha256(ident.encode()).hexdigest(), 'version_before': value['version'], 'version_after': current['version'], 'processing_entered_at': current['processing_entered_at'], 'updated_at': current['updated_at']})
    if changes:
        require(('Reset ' + str(len(changes)) + ' stale Processing records back to Pending') in worker_log and ('Enqueued ' + str(len(changes)) + ' Pending records for classification') in worker_log, 'RESTART_RECOVERY_CAUSE')
    return changes


def png(number):
    def chunk(kind, data):
        return struct.pack('!I', len(data)) + kind + data + struct.pack('!I', zlib.crc32(kind + data))
    raw = (bytes([0]) + bytes([number % 256, (number // 256) % 256, (number // 65536) % 256, 255]) * 4) * 4
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('!IIBBBBB', 4, 4, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw)) + chunk(b'IEND', b'')


class VlFixture:
    """The authorized bounded deterministic OpenAI-compatible VL dependency."""
    def __init__(self):
        self.calls = 0
        self.completions = 0
        self.responses = []
        self.fail = False
        self.delay = 0
        self.groups = None
        owner = self
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_GET(self):
                self.send_response(200); self.send_header('Content-Length', '0'); self.end_headers()
            def do_POST(self):
                if self.headers.get('Transfer-Encoding', '').lower() == 'chunked':
                    parts, size = [], 0
                    while True:
                        length = int(self.rfile.readline().split(b';', 1)[0], 16)
                        if length == 0:
                            while self.rfile.readline().strip(): pass
                            break
                        size += length
                        if size > 8 * 1024 * 1024: self.send_error(413); return
                        parts.append(self.rfile.read(length)); self.rfile.read(2)
                    data = b''.join(parts)
                else:
                    size = int(self.headers.get('Content-Length', '0'))
                    if size > 8 * 1024 * 1024: self.send_error(413); return
                    data = self.rfile.read(size)
                request = json.loads(data)
                owner.calls += 1
                call_id = owner.calls
                started = time.monotonic()
                if owner.delay: time.sleep(owner.delay)
                if owner.fail:
                    self.send_response(503); self.send_header('Content-Length', '0'); self.end_headers(); return
                images = sum(1 for message in request.get('messages', []) for part in message.get('content', [])
                             if isinstance(part, dict) and part.get('type') == 'image_url')
                groups = owner.groups or [{'imageIndices': list(range(images)), 'subject': 1, 'grade': 7, 'rootCause': 'Owned deterministic runtime analysis'}]
                content = json.dumps(groups)
                if any('refined one-sentence' in str(message.get('content', '')) for message in request.get('messages', [])): content = json.dumps({'rootCause': 'Owned refined diagnosis'})
                result = json.dumps({'id': 'owned-runtime', 'object': 'chat.completion',
                                     'choices': [{'index': 0, 'message': {'role': 'assistant', 'content': content}, 'finish_reason': 'stop'}]}).encode()
                owner.completions += 1
                outcome = {"call": call_id, "started": started, "attempted": time.monotonic(), "write_succeeded": False}
                try:
                    self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(result))); self.end_headers()
                    self.wfile.write(result); self.wfile.flush()
                    outcome["write_succeeded"] = True
                except (BrokenPipeError, ConnectionResetError): pass
                finally: owner.responses.append(outcome)
        self.server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True); self.thread.start()
        self.url = 'http://127.0.0.1:' + str(self.server.server_port) + '/v1'
    def close(self):
        self.server.shutdown(); self.server.server_close(); self.thread.join()


class StudentHost:
    def __init__(self, args, config, name, environment):
        self.args, self.config, self.name = args, config, name
        self.environment = environment.copy()
        env = args.private / (name + '.env')
        env.write_text(''.join(k + '=' + v + '\n' for k, v in environment.items())); env.chmod(0o600)
        strict.command(['docker', 'run', '-d', '--name', name, '--label', 'ruoyu.deployverify.owner=' + args.owner,
                        '--network', args.network, '--memory=450m', '--memory-swap=450m', '--ulimit', 'core=0:0', '--user', str(os.getuid()) + ':' + str(os.getgid()),
                        '--env-file', str(env), '-v', str(pathlib.Path(args.student_publish).resolve()) + ':/app:ro',
                        '-v', str(args.private / 'service.pub') + ':/keys/service.pub:ro', '-w', '/app',
                        config['runtime_image'], 'dotnet', 'Ruoyu.Study.Student.Host.dll'])
        value = owned_container(name, 'ruoyu.deployverify.owner', args.owner)
        self.endpoint = value['NetworkSettings']['Networks'][args.network]['IPAddress'] + ':5005'
        self.wait()
    def wait(self):
        for attempt in range(300):
            value = owned_container(self.name, 'ruoyu.deployverify.owner', self.args.owner)
            if not value['State']['Running']:
                self.logs('failed-start'); raise Failure('STUDENT_HOST_START')
            try:
                connection = http.client.HTTPConnection(self.endpoint, timeout=1)
                connection.request('GET', '/health'); response = connection.getresponse(); response.read(); connection.close()
                if response.status == 200: return
            except Exception: pass
            time.sleep(.2)
        self.logs('start-timeout'); raise Failure('STUDENT_HOST_READY_TIMEOUT')
    def logs(self, label):
        (self.args.private / (self.name + '-' + label + '.log')).write_bytes(subprocess.run(['docker', 'logs', self.name], stdout=subprocess.PIPE, stderr=subprocess.STDOUT).stdout)
    def stop(self, kill=False):
        owned_container(self.name, 'ruoyu.deployverify.owner', self.args.owner)
        start = time.monotonic(); strict.command(['docker', 'kill' if kill else 'stop', *([] if kill else ['--time', '30']), self.name]); require(time.monotonic() - start < 31, 'STUDENT_SHUTDOWN_TIMEOUT')
    def restart(self):
        owned_container(self.name, 'ruoyu.deployverify.owner', self.args.owner); strict.command(['docker', 'start', self.name]); self.wait()
    def remove(self):
        owned_container(self.name, 'ruoyu.deployverify.owner', self.args.owner); strict.command(['docker', 'rm', '-fv', self.name])


class DockerCommitTransport:
    def __init__(self, args, mode):
        self.args = args
        self.name = args.owner + '-pg-transport-' + mode.lower()
        self.token = secrets.token_urlsafe(40)
        self.port, control_port = strict.available_port(), strict.available_port()
        self.base = 'http://127.0.0.1:' + str(control_port)
        self.event = self
        env = args.private / (self.name + '.env')
        env.write_text('OWNED_PG_HOST=' + args.pg_container + '\nOWNED_CONTROL=' + self.token + '\n'); env.chmod(0o600)
        strict.command(['docker', 'run', '-d', '--name', self.name, '--label', 'ruoyu.deployverify.owner=' + args.owner,
                        '--network', args.network, '--memory=80m', '--memory-swap=80m', '--ulimit', 'core=0:0', '--env-file', str(env),
                        '-p', '127.0.0.1:' + str(self.port) + ':5433', '-p', '127.0.0.1:' + str(control_port) + ':8089',
                        '-v', str(HERE) + ':/transport:ro', '-w', '/transport', args.transport_image,
                        'python3', 'runtime_transport_server.py'])
        self.wait_ready()
    def wait_ready(self):
        for attempt in range(150):
            try:
                self.call('GET', '/event'); return
            except (OSError, urllib.error.URLError, http.client.HTTPException): time.sleep(.1)
        raise Failure('OWNED_PG_TRANSPORT_START')
    def call(self, method, path, body=None):
        request = urllib.request.Request(self.base + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={'Authorization': 'Bearer ' + self.token, 'Content-Type': 'application/json'})
        with oidc.client().open(request, timeout=3) as response: return json.loads(response.read())
    def select(self, database, table, phase): self.call('POST', '/select', {'database': database, 'table': table, 'phase': phase})
    def wait(self, seconds):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            if self.call('GET', '/event')['event']: return True
            time.sleep(.1)
        return False
    @property
    def result(self): return self.call('GET', '/event')['result']
    @property
    def arm(self): return None
    @arm.setter
    def arm(self, value):
        require(value is None, 'PG_TRANSPORT_CONTROL'); self.call('POST', '/cancel', {})
    def close(self):
        value = owned_container(self.name, 'ruoyu.deployverify.owner', self.args.owner)
        if value['State']['Running']: strict.command(['docker', 'stop', '--time', '30', self.name])
        (self.args.private / (self.name + '-final.log')).write_bytes(subprocess.run(['docker', 'logs', self.name], stdout=subprocess.PIPE, stderr=subprocess.STDOUT).stdout)


class Runtime:
    def __init__(self, args, config, mode, tokens, identities):
        self.args, self.config, self.mode, self.tokens, self.identities = args, config, mode, tokens, identities
        self.results = []
        self.sequence = secrets.randbelow(0xffff00)
        self.directory = args.private / mode.lower(); self.directory.mkdir(mode=0o700)
        suffix = secrets.token_hex(6)
        self.student_db = 'runtime_student_' + mode.lower() + '_' + suffix
        self.mistake_db = 'runtime_mistake_' + mode.lower() + '_' + suffix
        self.student_host = self.host = self.student_transport = self.commit_transport = self.vl = self.public = self.s3_transport = None
        self.admin_token, self.admin_actor, self.ordinary_token, self.ordinary_actor = identities
        self.initial_admin_token = self.admin_token
        connection = dict(part.split('=', 1) for part in os.environ['ConnectionStrings__MistakeLocal'].split(';') if '=' in part)
        self.pg_endpoint = (connection['Host'], int(connection['Port']))
        self.pg_password = connection['Password']
        self.connections = connection
        self.oss_env = {key: os.environ[key] for key in ('Mistake__Local__Oss__InternalEndpoint', 'Mistake__Local__Oss__AccessKey', 'Mistake__Local__Oss__SecretKey', 'Mistake__Local__Oss__BucketName')}
        self.oss_endpoint = self.oss_env['Mistake__Local__Oss__InternalEndpoint']
        self.source_bytes = {}
        self.operations = []
        self.profile = {}

    def request(self, target, method, path, body=None, token='admin', raw=None, content_type='application/json'):
        current = self.admin_token if token == 'admin' else self.ordinary_token if token == 'ordinary' else token
        if current:
            claims = json.loads(oidc.un64(current.split('.')[1]))
            if claims['exp'] < time.time() + 30:
                if token == 'admin': self.admin_token, self.admin_actor = self.tokens.token(); current = self.admin_token
                elif token == 'ordinary': self.ordinary_token, self.ordinary_actor = self.tokens.token(admin=False); current = self.ordinary_token
        url = (self.student_transport.url if target == 'student' else self.host.base) + path
        opener = oidc.client(str(self.args.private / 'ca.crt')) if target == 'student' else oidc.client()
        headers = {'Content-Type': content_type}
        if current: headers['Authorization'] = 'Bearer ' + current
        data = raw if raw is not None else None if body is None else json.dumps(body).encode()
        request = urllib.request.Request(url, method=method, data=data, headers=headers)
        try: response = opener.open(request, timeout=45)
        except urllib.error.HTTPError as error: response = error
        with response: status, payload = response.status, response.read()
        result = json.loads(payload) if payload else None
        return status, result

    def ok(self, target, method, path, body=None, **kwargs):
        status, result = self.request(target, method, path, body, **kwargs)
        require(status in (200, 201, 202), 'BUSINESS_HTTP_' + str(status))
        return result.get('data', result)

    def cell(self, name, action):
        start = time.monotonic()
        try:
            action()
            result = {'mode': self.mode, 'cell': name, 'passed': True, 'seconds': round(time.monotonic() - start, 3)}
            print(self.mode, name, 'PASS', flush=True)
        except Exception as error:
            if isinstance(error, Failure) and str(error) == 'INTERRUPTED': raise
            result = {'mode': self.mode, 'cell': name, 'passed': False, 'error': str(error) if isinstance(error, Failure) else type(error).__name__, 'seconds': round(time.monotonic() - start, 3)}
            print(self.mode, name, 'FAIL', result['error'], flush=True)
            (self.directory / (re.sub(r'[^A-Za-z0-9_-]', '_', name) + '-failure.txt')).write_text(traceback.format_exc())
        self.results.append(result)
        (self.args.evidence / (self.mode.lower() + '-cells.json')).write_text(json.dumps(self.results, indent=2) + '\n')
        return result['passed']

    def setup(self):
        for database in (self.student_db, self.mistake_db):
            sql(self.args, 'postgres', 'CREATE DATABASE "' + database + '"')
        network = json.loads(strict.command(['docker', 'network', 'inspect', self.args.network]))[0]
        require(network.get('Labels', {}).get('ruoyu.deployverify.owner') == self.args.owner, 'NETWORK_OWNER')
        gateway = network['IPAM']['Config'][0]['Gateway']
        self.commit_transport = DockerCommitTransport(self.args, self.mode)
        self.public = strict.ObjectProxy(self.oss_endpoint, self.oss_env['Mistake__Local__Oss__BucketName'], 'owned-runtime-' + secrets.token_hex(6))
        self.vl = VlFixture()
        self.s3_transport = S3Transport(self.oss_endpoint)
        student_connection = 'Host=' + self.commit_transport.name + ';Port=5433' + ';Database=' + self.student_db + ';Username=' + self.args.pg_user + ';Password=' + self.pg_password + ';SSL Mode=Disable;'
        student_env = {'ASPNETCORE_ENVIRONMENT': 'Production', 'CONSUL_HOST': '127.0.0.1', 'CONSUL_PORT': '1', 'Consul__EnableCache': 'false', 'Consul__RetryCount': '0', 'Consul__TimeoutMs': '100', 'Loki__Uri': 'http://127.0.0.1:1',
                       'ConnectionStrings__StudentDb': student_connection, 'ConnectionStrings__Default': student_connection,
                       'Oss__InternalEndpoint': self.args.s3_container + ':9000', 'Oss__InternalSecure': 'false',
                       'Oss__AccessKey': self.oss_env['Mistake__Local__Oss__AccessKey'], 'Oss__SecretKey': self.oss_env['Mistake__Local__Oss__SecretKey'],
                       'Oss__BucketName': self.oss_env['Mistake__Local__Oss__BucketName'], 'Oss__PublicBaseUrl': self.public.url,
                       'Student__Integration__Mistake__RequireAuthentication': 'true', 'Student__Integration__Mistake__SourceSnapshots__Enabled': 'true', 'Student__Integration__Mistake__SourceHandoffsEnabled': 'true',
                       'Student__Integration__Mistake__PublicKeys__0__KeyId': 'runtime', 'Student__Integration__Mistake__PublicKeys__0__PublicKeyPath': '/keys/service.pub', 'Logging__LogLevel__Default': 'Warning'}
        self.student_host = StudentHost(self.args, self.config, self.args.owner + '-student-' + self.mode.lower(), student_env)
        self.student_transport = StudentTransport(self.student_host.endpoint, str(self.args.private / 'server.crt'), str(self.args.private / 'server.key'))
        connection = 'Host=127.0.0.1;Port=' + str(self.commit_transport.port) + ';Database=' + self.mistake_db + ';Username=' + self.args.pg_user + ';Password=' + self.pg_password + ';SSL Mode=Disable;'
        self.profile = {**{key: value for key, value in os.environ.items() if not key.upper().endswith('_PROXY')}, 'ASPNETCORE_ENVIRONMENT': 'Production', 'DOTNET_SHUTDOWNTIMEOUTSECONDS': '10', 'Mistake__ConfigMode': self.mode, 'Mistake__Http__Port': str(strict.available_port()),
                        'ConnectionStrings__MistakeLocal': connection, 'ConnectionStrings__Default': connection, 'CONSUL_HOST': '127.0.0.1', 'CONSUL_PORT': str(strict.available_port()), 'Consul__EnableCache': 'false', 'Consul__RetryCount': '0', 'Consul__TimeoutMs': '100', 'Loki__Uri': 'http://127.0.0.1:1',
                        'Mistake__Student__Enabled': 'true', 'Mistake__Local__Student__Url': self.student_transport.url, 'StudentService__Url': self.student_transport.url,
                        'Mistake__Student__ServiceAuthentication__Enabled': 'true', 'Mistake__Student__ServiceAuthentication__KeyId': 'runtime', 'Mistake__Student__ServiceAuthentication__PrivateKeyPath': str(self.args.private / 'service.key'),
                        'IdentityService__Authority': self.config['issuer'], 'IdentityService__Issuer': self.config['issuer'], 'IdentityService__Audience': 'ADMIN', 'IdentityService__AdminAudience': 'ADMIN', 'IdentityService__ClockSkewSeconds': '30',
                        'IdentityService__MistakeApiStrictAuth': 'true', 'IdentityService__MistakeApiResourceAuth': 'true', 'SSL_CERT_FILE': str(self.args.private / 'bundle.pem'),
                        'VlAnalyzer__ApiKey': 'owned-bounded-VL', 'VlAnalyzer__BaseUrl': self.vl.url, 'VlAnalyzer__Model': 'owned-runtime',
                        'Mistake__Workers__UploadPollingWorker__Enabled': 'false', 'Mistake__Workers__ReanalyzeJobHostedService__Enabled': 'true', 'Mistake__Workers__ReanalyzeJobCleanupService__Enabled': 'false',
                        **self.oss_env, 'Mistake__Local__Oss__InternalSecure': 'false', 'Mistake__Local__Oss__PublicBaseUrl': self.public.url,
                        'Oss__InternalEndpoint': self.oss_endpoint, 'Oss__InternalSecure': 'false', 'Oss__AccessKey': self.oss_env['Mistake__Local__Oss__AccessKey'], 'Oss__SecretKey': self.oss_env['Mistake__Local__Oss__SecretKey'], 'Oss__BucketName': self.oss_env['Mistake__Local__Oss__BucketName'], 'Oss__PublicBaseUrl': self.public.url}
        self.profile['Mistake__Local__Oss__InternalEndpoint'] = self.s3_transport.url
        self.profile['Oss__InternalEndpoint'] = self.s3_transport.url
        for capability in ('SourceIntake', 'SourceTargets', 'SourceReturns', 'SourceHandoffs'): self.profile['Mistake__' + capability + '__Enabled'] = 'true'
        (self.directory / 'mistake-profile.json').write_text(json.dumps(self.profile, indent=2))
        (self.directory / 'mistake-profile.json').chmod(0o600)
        for settings in pathlib.Path(self.args.host_dll).parent.glob('appsettings*.json'): shutil.copy2(settings, self.directory)
        for attempt in range(2):
            result = subprocess.run(['dotnet', self.args.host_dll, '--upgrade-empty-db'], cwd=self.directory, env=self.profile, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            (self.directory / ('upgrade-' + str(attempt) + '.log')).write_bytes(result.stdout)
            require(result.returncode == 0, 'EXPLICIT_EMPTY_UPGRADE')
        self.host = strict.Host(self.args.host_dll, self.directory, self.profile); self.host.start('normal-start')
        data = self.ok('student', 'POST', '/api/students', {'name': 'Owned Runtime Learner', 'grade': 7, 'identityAccountIds': [self.ordinary_actor]})
        self.student = data['id']
        require(sql(self.args, self.mistake_db, 'SELECT count(*) FROM "__EFMigrationsHistory"').strip() == str(self.migration_count()), 'EXACT_SCHEMA_HISTORY')

    def schema_fixture(self):
        fixture_dll = str(pathlib.Path(self.args.student_publish).parent / 'schema-fixture' / 'RuntimeSchemaFixture.dll')
        require(pathlib.Path(fixture_dll).is_file(), 'PUBLISHED_EXACT_SCHEMA_FIXTURE')
        return fixture_dll

    def migration_count(self):
        # The fixture reads the migrations compiled into the same Mistake build; no connection is involved.
        if getattr(self, '_migration_count', None) is None:
            result = subprocess.run(['dotnet', self.schema_fixture(), 'count'], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            count = result.stdout.decode().strip()
            require(result.returncode == 0 and count.isdigit() and int(count) > 0, 'EXACT_SCHEMA_MIGRATION_COUNT')
            self._migration_count = int(count)
        return self._migration_count

    def upload(self, count=1, mixed=False):
        staging, data_set = [], []
        for i in range(count):
            self.sequence += 1; data = png(self.sequence); data_set.append(data)
            boundary = 'owned' + secrets.token_hex(12)
            raw = ('--' + boundary + '\r\nContent-Disposition: form-data; name="file"; filename="upload.png"\r\nContent-Type: image/png\r\n\r\n').encode() + data + ('\r\n--' + boundary + '--\r\n').encode()
            status, body = self.request('student', 'POST', '/api/oss/stage-image', raw=raw, content_type='multipart/form-data; boundary=' + boundary)
            require(status == 200, 'ACTUAL_HTTP_STAGE'); staging.append(body['data']['stagingPath'])
        value = self.ok('student', 'POST', '/api/students/' + self.student + '/uploads', {'stagingPaths': staging})
        require(value['success'] and value.get('record'), 'ACTUAL_HTTP_UPLOAD')
        record = value['record']
        for attempt in range(300):
            record = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + record['id'])
            if record['status'] == 2: break
            time.sleep(.2)
        require(record['status'] == 2 and len(record['imageEntries']) == count, 'REAL_CLASSIFICATION_WORKER')
        for entry, data in zip(record['imageEntries'], data_set): self.source_bytes[entry['path']] = data
        if mixed:
            # The production classifier currently marks every image mistake. Seed only the additional approved type,
            # after a real HTTP upload/classification and before any acquired snapshot, through the normal SQL guard.
            paths = record['imageEntries']; paths[-1]['type'] = 'homework'
            sql(self.args, self.student_db, 'UPDATE image_upload_record SET image_paths=' + quote(json.dumps(paths)) + ' WHERE id=' + quote(record['id']))
            record = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + record['id'])
        return record

    def create(self, record, paths=None, regions=None, key=None):
        key = key or str(uuid.uuid4())
        common = {'studentId': self.student, 'sourceUploadId': record['id'], 'expectedContentRevision': record['contentRevision'], 'requestKey': key, 'subject': 1, 'grade': 7, 'rootCause': 'Owned runtime creation'}
        path = '/api/mistakes' if regions is not None else '/api/mistakes/upload'
        body = {**common, **({'sourceRegions': regions} if regions is not None else {'imagePaths': paths or [entry['path'] for entry in record['imageEntries'] if entry['type'] == 'mistake']})}
        for attempt in range(300):
            status, result = self.request('mistake', 'POST', path, body)
            if status == 409 and result.get('errorKind') == 'intake_busy': time.sleep(.2); continue
            if status not in (200, 201, 202):
                (self.directory / 'last-create-failure.json').write_text(json.dumps({'status': status, 'body': result}, indent=2))
            require(status in (200, 201, 202), 'BUSINESS_HTTP_' + str(status))
            result = result.get('data', result)
            break
        else: raise Failure('CREATE_LEASE_BUSY_BOUNDED')
        if regions is not None: ids = [result['id']]
        else:
            require(result['success'], 'MANUAL_CREATE_SUCCESS'); ids = result['createdItemIds']
        require(len(ids) == 1, 'ONE_MANUAL_GROUP_ITEM')
        self.operations.append({'record': record, 'key': key, 'paths': paths, 'regions': regions, 'ids': ids})
        return ids[0]

    def intake_path(self, record): return '/api/mistakes/intakes/' + record['id'] + '/' + record['contentRevision']
    def intake(self, record): return self.ok('mistake', 'GET', self.intake_path(record))
    def targets(self, record):
        for attempt in range(120):
            status, _ = self.request('mistake', 'POST', self.intake_path(record) + '/targets')
            if status == 200 and self.intake(record)['targetReady']: return
            time.sleep(.2)
        raise Failure('TARGETS_VERIFIED_TIMEOUT')
    def confirm(self, item):
        result = self.ok('mistake', 'POST', '/api/mistakes/' + item + '/review', {'reviewStatus': 2, 'reviewerId': self.admin_actor})
        require(result['success'], 'REVIEW_CONFIRM')
    def handoff(self, record):
        for attempt in range(180):
            status, body = self.request('mistake', 'POST', self.intake_path(record) + '/handoff')
            if status == 200 and body['data']['success']: return body['data']
            require(status in (202, 409, 503), 'HANDOFF_RECOVERY_HTTP'); time.sleep(.25)
        raise Failure('HANDOFF_COMPLETION_TIMEOUT')
    def reverse(self, item):
        body = {'reviewStatus': 3, 'reviewerId': self.admin_actor, 'returnReason': 'Owned runtime return'}
        for attempt in range(180):
            status, result = self.request('mistake', 'POST', '/api/mistakes/' + item + '/review', body)
            if status == 200 and result['data']['success']: return result['data']
            require(status in (202, 409, 503), 'RETURN_RECOVERY_HTTP'); time.sleep(.25)
        raise Failure('RETURN_COMPLETION_TIMEOUT')
    def restart(self, label, extra=None):
        self.host.stop(); self.host.start(label, extra)
    def close(self, success):
        if self.host: self.host.stop()
        if self.student_host:
            self.student_host.logs('final-' + self.mode.lower()); self.student_host.stop()
            if success: self.student_host.remove()
        for dependency in (self.student_transport, self.commit_transport, self.public, self.vl, self.s3_transport):
            if dependency: dependency.close()
        # A constructor can create its owned container before readiness fails.
        # Preserve failure data while still stopping that exact child resource.
        for suffix in ('-student-', '-pg-transport-'):
            name = self.args.owner + suffix + self.mode.lower()
            inspected = subprocess.run(['docker', 'inspect', name], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            if inspected.returncode: continue
            value = json.loads(inspected.stdout)[0]
            require(value['Name'] == '/' + name and value['Config'].get('Labels', {}).get('ruoyu.deployverify.owner') == self.args.owner, 'FAILED_CHILD_RESOURCE_OWNER')
            if value['State']['Running']: strict.command(['docker', 'stop', '--time', '30', name])
            (self.directory / (name + '-retained-final.log')).write_bytes(subprocess.run(['docker', 'logs', name], stdout=subprocess.PIPE, stderr=subprocess.STDOUT).stdout)

    def startup(self):
        code, live = self.request('mistake', 'GET', '/health/live', token=None)
        require(code == 200 and live['status'] == 'ok', 'LIVE_HEALTH')
        code, ready = self.request('mistake', 'GET', '/health/ready', token=None)
        (self.directory / 'ready-first.json').write_text(json.dumps({'status': code, 'body': ready}, indent=2))
        checks = {v['name']: v['ok'] for v in ready['checks']}
        require(code == 200 and set(checks) == {'db', 'oss', 'student', 'vl', 'issuer'} and all(checks.values()), 'COMPLETE_REQUIRED_DEPENDENCIES')
        log = (self.directory / 'normal-start.log').read_text()
        require('Mode=' + self.mode in log and 'Endpoint: HTTP=' + self.profile['Mistake__Http__Port'] in log, 'ACTUAL_MODE_AND_CUSTOM_LISTENER')
        if self.mode == 'Platform': require('Consul KV load failed' in log and 'Consul startup diagnostics' in log, 'EXPLICIT_PLATFORM_FALLBACK')
        connection = http.client.HTTPConnection('127.0.0.1', int(self.profile['Mistake__Http__Port']))
        connection.request('GET', '/health/live'); response = connection.getresponse(); response.read(); require(response.version == 11, 'CUSTOM_HTTP1_LISTENER'); connection.close()

    def invalid_enabled_profiles(self):
        before = {database: facts(self.args, database) for database in (self.student_db, self.mistake_db)}
        cases = [('issuer', {'IdentityService__Authority': ''}, 'IdentityService:Authority'),
                 ('service-key', {'Mistake__Student__ServiceAuthentication__PrivateKeyPath': ''}, 'PrivateKeyPath'),
                 ('student-off', {'Mistake__Student__Enabled': 'false'}, 'Source intake requires Student'),
                 ('capability-boolean', {'Mistake__SourceHandoffs__Enabled': 'invalid'}, 'Mistake:SourceHandoffs:Enabled')]
        if self.mode == 'Local': cases.append(('local-address', {'Mistake__Local__Student__Url': ''}, 'Mistake:Local:Student:Url'))
        for name, changes, key in cases:
            result = subprocess.run(['dotnet', self.args.host_dll], cwd=self.directory, env={**self.profile, **changes}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=45)
            (self.directory / ('invalid-enabled-' + name + '.log')).write_bytes(result.stdout)
            require(result.returncode != 0 and key.encode() in result.stdout, 'ENABLED_INVALID_PROFILE_' + name.upper())
            require(not any(marker in result.stdout for marker in (b'Database: PostgreSQL', b'Mistake database schema verified', b'Npgsql.NpgsqlException')), 'INVALID_PROFILE_BEFORE_SCHEMA_PHASE')
        require({database: facts(self.args, database) for database in before} == before, 'INVALID_PROFILES_ZERO_DB_SIDE_EFFECTS')
        self.fault_record('invalid-enabled-profiles', {'cases': [case[0] for case in cases], 'all_exit_nonzero': True, 'schema_phase_not_started': True, 'database_facts_equal': True})

    def service(self, method, path, scope, *, token=None, body=None):
        if token is None:
            now = int(time.time())
            header = oidc.b64(json.dumps({'alg': 'RS256', 'typ': 'JWT', 'kid': 'runtime'}, separators=(',', ':')).encode())
            payload = oidc.b64(json.dumps({'iss': 'urn:ruoyu:mistake', 'aud': 'urn:ruoyu:student-integration', 'sub': 'ruoyu.mistake', 'iat': now, 'nbf': now, 'exp': now + 60, 'scope': scope}, separators=(',', ':')).encode())
            signing = (header + '.' + payload).encode()
            signature = strict.command(['openssl', 'dgst', '-sha256', '-sign', str(self.args.private / 'service.key')], data=signing)
            token = header + '.' + payload + '.' + oidc.b64(signature)
        request = urllib.request.Request(self.student_transport.url + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={'Authorization': 'Bearer ' + token, 'Content-Type': 'application/json'})
        opener = oidc.client(str(self.args.private / 'ca.crt'))
        try: response = opener.open(request, timeout=45)
        except urllib.error.HTTPError as error: response = error
        with response:
            result = json.loads(response.read())
            return response.status, result.get('data', result)

    def signed(self, path, expected):
        result = self.ok('mistake', 'POST', '/api/mistakes/presigned-url', {'objectPath': path, 'expirySeconds': 300, 'size': 'full'})
        status, _, data = oidc.request(oidc.client(), result['url'])
        require(status == 200 and data == expected, 'REAL_SIGNED_PUBLIC_BYTES')

    def manual_lifecycle(self):
        single = self.upload(); item = self.create(single); self.targets(single)
        self.single, self.single_item = single, item
        target = self.intake(single)['targets'][0]['targetKey']; self.signed(target, self.source_bytes[single['imageEntries'][0]['path']])
        mixed = self.upload(3, mixed=True); paths = [v['path'] for v in mixed['imageEntries'] if v['type'] == 'mistake']
        first = self.create(mixed, paths=paths)
        second = self.create(mixed, regions=[{'sourceImagePath': paths[1], 'boundingBox': {'x1': 0, 'y1': 0, 'x2': 2, 'y2': 2}}])
        third = self.create(mixed, regions=[{'sourceImagePath': paths[1], 'boundingBox': {'x1': 2, 'y1': 2, 'x2': 4, 'y2': 4}}])
        require(len({first, second, third}) == 3, 'MANUAL_MULTI_BATCH_AND_CROPS')
        self.targets(mixed)
        view = self.intake(mixed); require(view['targetReady'] and not view['handoffCompleted'] and view['sourceState'] == 'SourceRetained', 'READY_NOT_COMPLETE')
        for target in view['targets']: self.signed(target['targetKey'], self.source_bytes[target['sourcePath']])
        self.confirm(first); self.confirm(second); self.reverse(third); self.handoff(mixed)
        view = self.intake(mixed); require(view['handoffCompleted'] and view['sourceState'] == 'SourceRetained', 'DURABLE_COMPLETE_SOURCE_RETAINED')
        current = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + mixed['id'])
        require(len(current['imageEntries']) == 1 and current['imageEntries'][0]['type'] == 'homework', 'EXACT_MIXED_CONSUMPTION')
        status, receipt = self.service('GET', '/api/integrations/mistake/uploads/' + mixed['id'] + '/snapshots/' + mixed['contentRevision'] + '/handoff', 'uploads.handoff')
        require(status == 200 and receipt.get('receiptId'), 'ACTUAL_HISTORICAL_HANDOFF_RECEIPT')
        return_op = 'mistake-return:' + third
        status, returned = self.service('GET', '/api/integrations/mistake/returns/' + return_op + '/receipt', 'uploads.return')
        require(status == 200 and returned.get('uploadRecordId'), 'ACTUAL_HISTORICAL_RETURN_RECEIPT')
        require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(mixed['id'])).strip() == '1', 'ONE_STUDENT_RECEIPT')
        require(sql(self.args, self.mistake_db, 'SELECT count(*) FROM source_return WHERE item_id=' + quote(third) + " AND phase='Completed'").strip() == '1', 'ONE_COMPLETED_RETURN')
        self.mixed, self.mixed_items, self.original_receipt = mixed, [first, second, third], receipt
        self.confirm(item); self.handoff(single)
        require(self.request('student', 'GET', '/api/students/' + self.student + '/uploads/' + single['id'])[0] == 404, 'ALL_MISTAKE_CONSUMED_CURRENT')

    def replay_and_learning(self):
        for operation in tuple(self.operations):
            before = int(sql(self.args, self.mistake_db, 'SELECT count(*) FROM mistake_item'))
            result = self.create(operation['record'], operation['paths'], operation['regions'], operation['key'])
            require(result == operation['ids'][0] and int(sql(self.args, self.mistake_db, 'SELECT count(*) FROM mistake_item')) == before, 'PERMANENT_CREATE_REPLAY')
        item = self.mixed_items[0]
        practice_path = 'mistakes/runtime-practice/' + str(uuid.uuid4()) + '.png'; content = png(self.sequence + 100)
        strict.s3_request(self.oss_env, 'PUT', '/' + self.oss_env['Mistake__Local__Oss__BucketName'] + '/' + practice_path, payload=content)
        body = {'mistakeItemId': item, 'studentId': self.student, 'imagePaths': [practice_path], 'studentAnswer': 'owned', 'isCorrect': True}
        value = self.ok('mistake', 'POST', '/api/mistakes/' + item + '/practices', body, token='ordinary')
        require(value.get('id'), 'REAL_OWNER_PRACTICE')
        self.signed(practice_path, content)
        result = self.ok('mistake', 'POST', '/api/mistakes/' + item + '/reanalyze', {'id': item, 'studentId': self.student, 'reviewerId': self.admin_actor, 'teacherDescription': 'owned'})
        require(result['success'] and result['jobId'], 'REAL_REANALYSIS_ENQUEUE')
        for attempt in range(300):
            state = sql(self.args, self.mistake_db, 'SELECT status FROM reanalyze_job WHERE id=' + quote(result['jobId'])).strip()
            if state in ('3', '4'): break
            time.sleep(.2)
        require(state == '3', 'REAL_REANALYSIS_WORKER_COMPLETED')
        require(self.request('mistake', 'GET', '/api/mistakes/' + item + '/process-logs')[0] == 200, 'LOG_HISTORY_READ')
        before = facts(self.args, self.mistake_db)
        for method, path, body in [('DELETE', '/api/mistakes/' + item, None), ('POST', '/api/mistakes/complete-review', {'sourceUploadId': self.mixed['id'], 'reviewerId': self.admin_actor})]:
            require(self.request('mistake', method, path, body)[0] == 409, 'MANAGED_LEGACY_WRITE_REJECTED')
        require(facts(self.args, self.mistake_db) == before, 'REJECTED_LEGACY_NO_FACT_CHANGE')

    def automatic(self):
        self.restart('automatic-start', {'Mistake__Workers__UploadPollingWorker__Enabled': 'true'})
        self.vl.groups = [{'imageIndices': [0], 'subject': 1, 'grade': 7, 'rootCause': 'Owned automatic group'}, {'imageIndices': [1, 2], 'subject': 1, 'grade': 7, 'rootCause': 'Owned automatic group'}]
        record = self.upload(3)
        for attempt in range(600):
            status, body = self.request('mistake', 'GET', self.intake_path(record))
            if status == 200 and body.get('data', body)['materialized'] and body.get('data', body)['targetReady']: break
            time.sleep(.2)
        require(status == 200 and body.get('data', body)['materialized'] and body.get('data', body)['mode'] == 'Automatic', 'ACTUAL_POLLING_AUTOMATIC_COMPLETE_PLAN')
        ids = body.get('data', body)['itemIds']; require(len(ids) == 2, 'AUTOMATIC_TWO_GROUPS')
        for item in ids: self.confirm(item)
        for attempt in range(300):
            view = self.intake(record)
            if view['handoffCompleted']: break
            time.sleep(.25)
        require(view['handoffCompleted'] and view['sourceState'] == 'SourceRetained', 'ACTUAL_AUTOMATIC_HANDOFF_WORKER')
        require(self.request('student', 'GET', '/api/students/' + self.student + '/uploads/' + record['id'])[0] == 404, 'AUTOMATIC_ALL_MISTAKE_CONSUMED')
        self.vl.groups = None
        self.restart('manual-restored', {'Mistake__Workers__UploadPollingWorker__Enabled': 'false'})
        self.automatic_record = record

    def wait_lease(self, record):
        for attempt in range(350):
            active = sql(self.args, self.mistake_db, 'SELECT coalesce(lease_until>clock_timestamp(),false) FROM source_intake WHERE source_upload_id=' + quote(record['id']) + ' AND content_revision=' + quote(record['contentRevision'])).strip()
            if active != 't': return
            time.sleep(.2)
        raise Failure('REAL_DB_LEASE_EXPIRED_TIMEOUT')

    def kill_host(self, label):
        process = self.host.process
        require(process is not None and process.poll() is None, 'OWNED_HOST_PID')
        process.kill(); process.wait(timeout=5); self.host.output.close(); self.host.process = None
        (self.directory / (label + '-kill.json')).write_text(json.dumps({'owned_pid': process.pid, 'exit_code': process.returncode, 'signal': 'SIGKILL'}) + '\n')

    def fault_record(self, label, value):
        (self.args.evidence / (self.mode.lower() + '-' + label + '.json')).write_text(json.dumps(value, indent=2) + '\n')

    def async_request(self, action):
        outcome = {}
        def invoke():
            try: outcome['response'] = action()
            except Exception as error: outcome['error'] = type(error).__name__
        thread = threading.Thread(target=invoke, daemon=True); thread.start()
        return thread, outcome

    def defer_commit(self, database, table):
        sql(self.args, database, 'CREATE FUNCTION runtime_commit_pause() RETURNS trigger LANGUAGE plpgsql AS $owned$ BEGIN PERFORM pg_sleep(40); RETURN NULL; END $owned$; CREATE CONSTRAINT TRIGGER runtime_commit_pause AFTER INSERT OR UPDATE ON ' + table + ' DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION runtime_commit_pause()')

    def remove_defer(self, database, table):
        sql(self.args, database, 'DROP TRIGGER IF EXISTS runtime_commit_pause ON ' + table + '; DROP FUNCTION IF EXISTS runtime_commit_pause()')

    def interrupt_commit(self, database, table, phase, action):
        if phase == 'during': self.defer_commit(database, table)
        self.commit_transport.select(database, table, phase)
        thread, outcome = self.async_request(action)
        try:
            require(self.commit_transport.event.wait(40), 'EXACT_COMMIT_FAULT_NOT_REACHED')
            event = self.commit_transport.result.copy()
            if phase == 'during':
                pid = event['backend_pid']; require(isinstance(pid, int), 'OWNED_BACKEND_PID')
                for attempt in range(50):
                    state = sql(self.args, 'postgres', 'SELECT wait_event FROM pg_stat_activity WHERE pid=' + str(pid) + ' AND datname=' + quote(database)).strip()
                    if state == 'PgSleep': break
                    time.sleep(.05)
                require(state == 'PgSleep', 'MID_COMMIT_DEFERRED_TRIGGER_NOT_WAITING')
                require(sql(self.args, 'postgres', 'SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE pid=' + str(pid) + ' AND datname=' + quote(database)).strip() == 't', 'MID_COMMIT_BACKEND_TERMINATED')
                event['observed_wait_event'] = state
            thread.join(45); require(not thread.is_alive(), 'FAULT_REQUEST_BOUNDED')
            event['request'] = {'http': outcome.get('response', [None])[0], 'transport_error': outcome.get('error')}
            return event
        finally:
            self.commit_transport.arm = None
            if phase == 'during': self.remove_defer(database, table)

    def mistake_commit(self, phase):
        record = self.upload(); key = str(uuid.uuid4())
        body = {'studentId': self.student, 'sourceUploadId': record['id'], 'expectedContentRevision': record['contentRevision'], 'requestKey': key, 'subject': 1, 'grade': 7, 'rootCause': 'Owned commit recovery', 'imagePaths': [v['path'] for v in record['imageEntries']]}
        event = self.interrupt_commit(self.mistake_db, 'mistake_item', phase, lambda: self.request('mistake', 'POST', '/api/mistakes/upload', body))
        count = int(sql(self.args, self.mistake_db, 'SELECT count(*) FROM source_intake_group WHERE source_upload_id=' + quote(record['id'])))
        require(count == (1 if phase == 'after' else 0), 'COMMIT_MATERIALIZATION_ATOMICITY')
        self.fault_record('mistake-commit-' + phase + '-before-recovery', {'event': event, 'materialized_groups': count, 'facts': facts(self.args, self.mistake_db)})
        self.kill_host('mistake-commit-' + phase); self.host.start('mistake-commit-' + phase + '-restart'); self.wait_lease(record)
        response = self.ok('mistake', 'POST', '/api/mistakes/upload', body)
        require(response['success'] and len(response['createdItemIds']) == 1, 'SAME_FIXED_OPERATION_RECOVERED')
        again = self.ok('mistake', 'POST', '/api/mistakes/upload', body)
        require(again['createdItemIds'] == response['createdItemIds'], 'FIXED_OPERATION_ONE_RESULT')
        require(sql(self.args, self.mistake_db, 'SELECT count(*) FROM source_intake_group WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'ONE_GROUP_AFTER_RECOVERY')
        self.targets(record); self.confirm(response['createdItemIds'][0]); self.handoff(record)
        require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'ONE_RECOVERY_RECEIPT')

    def mistake_commit_before(self): self.mistake_commit('before')
    def mistake_commit_during(self): self.mistake_commit('during')
    def mistake_commit_after(self): self.mistake_commit('after')

    def student_commit(self, phase):
        record = self.upload(); item = self.create(record); self.targets(record); self.confirm(item)
        event = self.interrupt_commit(self.student_db, 'source_handoff_receipt', phase, lambda: self.request('mistake', 'POST', self.intake_path(record) + '/handoff'))
        count = int(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])))
        require(count == (1 if phase == 'after' else 0), 'STUDENT_COMMIT_RECEIPT_ATOMICITY')
        row = sql(self.args, self.mistake_db, 'SELECT operation_id,payload_digest,phase FROM source_handoff WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
        require(len(row) == 3 and row[0], 'DURABLE_SEALED_FIXED_PAYLOAD')
        self.fault_record('student-commit-' + phase + '-before-recovery', {'event': event, 'student_receipts': count, 'phase': row[2], 'payload_digest': row[1], 'student_facts': facts(self.args, self.student_db), 'mistake_facts': facts(self.args, self.mistake_db)})
        self.kill_host('student-commit-' + phase); self.student_host.stop(kill=True); self.student_host.restart(); self.host.start('student-commit-' + phase + '-restart'); self.wait_lease(record)
        self.handoff(record)
        final = sql(self.args, self.mistake_db, 'SELECT operation_id,payload_digest,phase FROM source_handoff WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
        require(final[:2] == row[:2] and final[2] == 'Completed', 'FIXED_PAYLOAD_COMPLETED_AFTER_RESTART')
        require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'EXACTLY_ONE_STUDENT_RECEIPT')
        receipt = self.service('GET', '/api/integrations/mistake/uploads/' + record['id'] + '/snapshots/' + record['contentRevision'] + '/handoff', 'uploads.handoff')[1]
        require(receipt['operationId'] == row[0] and receipt['payloadDigest'] == row[1], 'REAL_RECEIPT_FIXED_PAYLOAD')

    def student_commit_before(self): self.student_commit('before')
    def student_commit_during(self): self.student_commit('during')
    def student_commit_after(self): self.student_commit('after')

    def history_get_failure(self):
        record = self.upload(); item = self.create(record); self.targets(record); self.confirm(item)
        self.student_transport.fault = {'method': 'GET', 'suffix': '/handoff', 'phase': 'before'}
        status, _ = self.request('mistake', 'POST', self.intake_path(record) + '/handoff')
        require(status == 503 and self.student_transport.fault is None, 'TRUSTED_HISTORY_GET_FAILED')
        require(not self.intake(record)['handoffCompleted'], 'NO_COMPLETION_WITHOUT_HISTORY_PROOF')
        self.fault_record('history-get-before-recovery', {'http': status, 'events': self.student_transport.events[-1:], 'view': self.intake(record)})
        self.kill_host('history-get'); self.host.start('history-get-restart'); self.wait_lease(record); self.handoff(record)
        require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'HISTORY_RECOVERY_ONE_RECEIPT')

    def unknown_copy(self):
        record = self.upload()
        self.s3_transport.copy_put_prefixes = ['/mistakes/source-targets/' + record['id'] + '/']
        # The production target worker may copy immediately after create.
        # Arm before publishing the materialized group so that either real
        # worker or HTTP advancement meets the same controlled transport fault.
        self.s3_transport.event.clear(); self.s3_transport.release.clear(); self.s3_transport.fault = True
        item = self.create(record)
        thread, outcome = self.async_request(lambda: self.request('mistake', 'POST', self.intake_path(record) + '/targets'))
        try:
            require(self.s3_transport.event.wait(30), 'REAL_COPY_RESPONSE_NOT_REACHED')
            candidates = sql(self.args, self.mistake_db, 'SELECT target_key,phase FROM source_target_attempt WHERE source_upload_id=' + quote(record['id'])).splitlines()
            require(candidates and any(v.endswith('|Reserved') for v in candidates), 'COPY_UNKNOWN_RETAINED_RESERVED')
            self.kill_host('copy-response-unknown'); self.s3_transport.release.set(); thread.join(45)
            for row in candidates:
                path, _ = row.split('|'); data = strict.s3_request(self.oss_env, 'GET', '/' + self.oss_env['Mistake__Local__Oss__BucketName'] + '/' + path)
                require(data == self.source_bytes[record['imageEntries'][0]['path']], 'UNKNOWN_CANDIDATE_REAL_BYTES_RETAINED')
            self.fault_record('copy-before-recovery', {'actual_copy': self.s3_transport.result, 'candidates': [{'key_sha256': hashlib.sha256(v.split('|')[0].encode()).hexdigest(), 'phase': v.split('|')[1]} for v in candidates], 'request': {'http': outcome.get('response', [None])[0], 'error': outcome.get('error')}})
            self.host.start('copy-unknown-restart'); self.wait_lease(record); self.targets(record)
            selected = self.intake(record)['targets'][0]['targetKey']; self.signed(selected, self.source_bytes[record['imageEntries'][0]['path']])
            self.confirm(item); self.handoff(record)
        finally:
            self.fault_record('copy-transport-final', {'source_upload_id': record['id'], 'copy_fault': self.s3_transport.result, 'events': self.s3_transport.events[-30:]})
            self.s3_transport.fault = False; self.s3_transport.release.set()

    def reverse_copy_cancel(self):
        record = self.upload(); item = self.create(record); self.targets(record)
        self.s3_transport.copy_put_prefixes = ['/uploads/mistake-returns/' + item + '/']
        self.s3_transport.event.clear(); self.s3_transport.release.clear(); self.s3_transport.fault = True
        body = {'reviewStatus': 3, 'reviewerId': self.admin_actor, 'returnReason': 'Owned runtime return'}
        thread, outcome = self.async_request(lambda: self.request('mistake', 'POST', '/api/mistakes/' + item + '/review', body))
        try:
            require(self.s3_transport.event.wait(30), 'ACTUAL_REVERSE_COPY_IN_FLIGHT')
            row = sql(self.args, self.mistake_db, 'SELECT object_key,phase,copy_settled_at IS NULL FROM source_return_attempt WHERE item_id=' + quote(item)).strip().split('|')
            require(len(row) == 3 and row[1:] == ['Reserved', 't'], 'REVERSE_UNKNOWN_NOT_PUBLISHABLE')
            started = time.monotonic(); self.host.stop()
            require(time.monotonic() - started < 30, 'REVERSE_IO_SIGTERM_BOUNDED')
            self.s3_transport.release.set(); thread.join(45)
            require(not thread.is_alive(), 'REVERSE_CANCEL_REQUEST_BOUNDED')
            before = facts(self.args, self.mistake_db)
            require(sql(self.args, self.mistake_db, 'SELECT phase FROM source_return WHERE item_id=' + quote(item)).strip() == 'Prepared', 'CANCEL_NO_FALSE_RETURN_COMPLETION')
            require(sql(self.args, self.student_db, 'SELECT count(*) FROM returned_record_operation WHERE operation_id=' + quote('mistake-return:' + item)).strip() == '0', 'CANCEL_NO_PROVIDER_RECEIPT')
            candidate = strict.s3_request(self.oss_env, 'GET', '/' + self.oss_env['Mistake__Local__Oss__BucketName'] + '/' + row[0])
            require(candidate == self.source_bytes[record['imageEntries'][0]['path']], 'REVERSE_UNKNOWN_BYTES_RETAINED')
            self.fault_record('reverse-cancel-before-recovery', {'copy': self.s3_transport.result, 'phase': 'Prepared', 'candidate_phase': row[1], 'facts': before, 'shutdown_seconds': round(time.monotonic() - started, 3), 'provider_receipts': 0})
            self.host.start('reverse-cancel-restart'); self.wait_lease(record); self.reverse(item)
            selection = sql(self.args, self.mistake_db, 'SELECT a.object_key FROM source_return_object o JOIN source_return_attempt a ON a.attempt_id=o.selected_attempt_id WHERE o.item_id=' + quote(item)).strip()
            require(selection and selection != row[0], 'UNKNOWN_REVERSE_KEY_NEVER_PUBLISHED')
            require(sql(self.args, self.mistake_db, 'SELECT phase FROM source_return_attempt WHERE object_key=' + quote(row[0])).strip() == 'Reserved', 'UNKNOWN_REVERSE_MARKER_RETAINED')
            require(self.service('GET', '/api/integrations/mistake/returns/mistake-return:' + item + '/receipt', 'uploads.return')[0] == 200, 'REVERSE_CANCEL_ONE_REAL_RECOVERY_RECEIPT')
        finally:
            self.s3_transport.fault = False; self.s3_transport.release.set()

    def full_state_fixtures(self):
        """Produce nonterminal states through real faults, then freeze capabilities before dump."""
        self.pending_handoffs, self.pending_returns = [], []
        for phase in ('Prepared', 'Sending', 'Conflict'):
            record = self.upload(); item = self.create(record); self.targets(record); self.confirm(item); self.wait_lease(record)
            suffix = '/uploads/' + record['id'] + '/snapshots/' + record['contentRevision'] + '/handoff'
            fault = {'method': 'PUT' if phase == 'Sending' else 'GET', 'suffix': suffix, 'phase': 'before', 'persistent': True}
            self.student_transport.faults.append(fault)
            status, _ = self.request('mistake', 'POST', self.intake_path(record) + '/handoff')
            require(status in (202, 503), 'ACTUAL_HELD_HANDOFF_HTTP')
            saved = json.loads(sql(self.args, self.mistake_db, 'SELECT row_to_json(h) FROM source_handoff h WHERE source_upload_id=' + quote(record['id'])).strip())
            require(saved['phase'] == ('Prepared' if phase == 'Conflict' else phase), 'ACTUAL_HELD_HANDOFF_PHASE')
            if phase == 'Conflict':
                alternate = {'snapshotId': saved['snapshot_id'], 'groupsDigest': 'f' * 64 if saved['groups_digest'] != 'f' * 64 else 'e' * 64, 'targets': json.loads(saved['targets'])}
                require(self.service('PUT', '/api/integrations/mistake' + suffix, 'uploads.handoff', body=alternate)[0] in (200, 201), 'REAL_COMPETING_PROVIDER_COMMIT')
                self.student_transport.faults.remove(fault)
                self.wait_lease(record)
                require(self.request('mistake', 'POST', self.intake_path(record) + '/handoff')[0] == 409, 'ACTUAL_TRUSTED_RECEIPT_CONFLICT')
                require(sql(self.args, self.mistake_db, 'SELECT phase FROM source_handoff WHERE source_upload_id=' + quote(record['id'])).strip() == 'Conflict', 'DURABLE_HANDOFF_CONFLICT')
            self.pending_handoffs.append({'record': record, 'phase': phase, 'operation_id': saved['operation_id'], 'payload_digest': saved['payload_digest']})
        for phase in ('Prepared', 'Sending', 'Conflict'):
            record = self.upload(); item = self.create(record); self.targets(record); self.wait_lease(record)
            operation = 'mistake-return:' + item
            if phase == 'Prepared':
                self.s3_transport.blocked_gets.append('/uploads/mistake-returns/' + item + '/')
                fault = None
            else:
                fault = {'method': 'POST', 'suffix': '/uploads/returned', 'body_contains': operation, 'body_excludes': 'Owned competing legal provider operation', 'phase': 'before', 'persistent': True}
                self.student_transport.faults.append(fault)
            body = {'reviewStatus': 3, 'reviewerId': self.admin_actor, 'returnReason': 'Owned runtime return'}
            status, _ = self.request('mistake', 'POST', '/api/mistakes/' + item + '/review', body)
            require(status in (202, 503), 'ACTUAL_HELD_RETURN_HTTP')
            saved = json.loads(sql(self.args, self.mistake_db, 'SELECT row_to_json(r) FROM source_return r WHERE item_id=' + quote(item)).strip())
            require(saved['phase'] == ('Sending' if phase == 'Conflict' else phase), 'ACTUAL_HELD_RETURN_PHASE')
            if phase == 'Prepared':
                require(int(sql(self.args, self.mistake_db, "SELECT count(*) FROM source_return_attempt WHERE item_id=" + quote(item) + " AND phase='CopySettled' AND copy_settled_at IS NOT NULL")) > 0, 'DURABLE_UNVERIFIED_COPY_SETTLED')
            if phase == 'Conflict':
                alternate = json.loads(saved['payload']); alternate['returnReason'] = 'Owned competing legal provider operation'
                require(self.service('POST', '/api/students/' + self.student + '/uploads/returned', 'uploads.return', body=alternate)[0] in (200, 201), 'REAL_COMPETING_RETURN_PROVIDER_COMMIT')
                self.student_transport.faults.remove(fault)
                self.wait_lease(record)
                require(self.request('mistake', 'POST', '/api/mistakes/' + item + '/review', body)[0] == 409, 'ACTUAL_RETURN_RECEIPT_CONFLICT')
                require(sql(self.args, self.mistake_db, 'SELECT phase FROM source_return WHERE item_id=' + quote(item)).strip() == 'Conflict', 'DURABLE_RETURN_CONFLICT')
            self.pending_returns.append({'item': item, 'record': record, 'phase': phase, 'operation_id': operation, 'payload_digest': saved['payload_digest']})
        record = self.upload()
        self.s3_transport.blocked_gets.append('/mistakes/source-targets/' + record['id'] + '/')
        self.s3_transport.copy_put_prefixes = ['/mistakes/source-targets/' + record['id'] + '/']
        # Arm before create because the real target worker may start the same candidate PUT.
        self.s3_transport.event.clear(); self.s3_transport.release.clear(); self.s3_transport.fault = True
        item = self.create(record); self.wait_lease(record)
        thread, _ = self.async_request(lambda: self.request('mistake', 'POST', self.intake_path(record) + '/targets'))
        try:
            require(self.s3_transport.event.wait(30), 'FULL_STATE_RESERVED_COPY_IN_FLIGHT')
            self.kill_host('full-state-forward-reserved'); self.s3_transport.release.set(); thread.join(45)
            require(sql(self.args, self.mistake_db, "SELECT count(*) FROM source_target_attempt WHERE source_upload_id=" + quote(record['id']) + " AND phase='Reserved'").strip() != '0', 'REAL_RESERVED_FORWARD_STATE')
            self.host.start('full-state-forward-reserved-restart'); self.wait_lease(record)
            self.s3_transport.repeat_copy_fault = True; self.s3_transport.fault = True
            require(self.request('mistake', 'POST', self.intake_path(record) + '/targets')[0] in (409, 503), 'REAL_UNKNOWN_COPY_HTTP_FAILURE')
            require(sql(self.args, self.mistake_db, "SELECT count(*) FROM source_target_attempt WHERE source_upload_id=" + quote(record['id']) + " AND phase='Unknown'").strip() != '0', 'REAL_UNKNOWN_FORWARD_STATE')
            self.s3_transport.repeat_copy_fault = False; self.s3_transport.fault = False
            self.wait_lease(record)
            require(self.request('mistake', 'POST', self.intake_path(record) + '/targets')[0] in (409, 503), 'REAL_COPIED_UNVERIFIED_HTTP_FAILURE')
            require(sql(self.args, self.mistake_db, "SELECT count(*) FROM source_target_attempt WHERE source_upload_id=" + quote(record['id']) + " AND phase='Copied'").strip() != '0', 'REAL_COPIED_FORWARD_STATE')
            self.pending_target = {'record': record, 'item': item}
        finally:
            self.s3_transport.repeat_copy_fault = False; self.s3_transport.fault = False; self.s3_transport.release.set()
        for capability in ('SourceIntake', 'SourceTargets', 'SourceReturns', 'SourceHandoffs'): self.profile['Mistake__' + capability + '__Enabled'] = 'false'
        self.host.env = self.profile.copy(); self.restart('full-state-frozen')
        coverage = {}
        for table in ('source_handoff', 'source_return', 'source_target_attempt', 'source_return_attempt'):
            coverage[table] = sql(self.args, self.mistake_db, 'SELECT phase||\'|\'||count(*) FROM ' + table + ' GROUP BY phase ORDER BY phase').splitlines()
        for table in ('source_handoff', 'source_return'):
            require({line.split('|')[0] for line in coverage[table]} >= {'Prepared', 'Sending', 'Conflict', 'Completed'}, 'FULL_OPERATION_PHASE_FIXTURES')
        require({line.split('|')[0] for line in coverage['source_return_attempt']} >= {'Reserved', 'CopySettled', 'Verified'}, 'FULL_REVERSE_CANDIDATE_PHASE_FIXTURES')
        require({line.split('|')[0] for line in coverage['source_target_attempt']} >= {'Reserved', 'Unknown', 'Copied', 'Verified'}, 'FULL_FORWARD_CANDIDATE_PHASE_FIXTURES')
        self.fault_record('full-state-before-backup', {'coverage': coverage, 'student_facts': facts(self.args, self.student_db), 'mistake_facts': facts(self.args, self.mistake_db), 'capabilities_frozen': True})

    def new_revision(self):
        old = self.service('GET', '/api/integrations/mistake/uploads/' + self.mixed['id'] + '/snapshots/' + self.mixed['contentRevision'] + '/handoff', 'uploads.handoff')[1]
        current = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + self.mixed['id'])
        require(current['contentRevision'] != self.mixed['contentRevision'], 'ACTUAL_COW_REMAINING_REVISION')
        self.sequence += 1; data = png(self.sequence); boundary = 'owned' + secrets.token_hex(12)
        raw = ('--' + boundary + '\r\nContent-Disposition: form-data; name="file"; filename="new.png"\r\nContent-Type: image/png\r\n\r\n').encode() + data + ('\r\n--' + boundary + '--\r\n').encode()
        staged = self.ok('student', 'POST', '/api/oss/stage-image', raw=raw, content_type='multipart/form-data; boundary=' + boundary)
        # Handoff archives the acquired content; it does not change Student's
        # existing Processing edit rule. Use its public metadata transition
        # before the public append, rather than weakening that rule in a fixture.
        require(current['status'] == 2, 'REMAINING_CURRENT_PROCESSING_STATUS')
        before = facts(self.args, self.student_db)
        rejected = self.ok('student', 'POST', '/api/students/' + self.student + '/uploads/' + current['id'] + '/append', {'stagingPaths': [staged['stagingPath']]})
        require(not rejected['success'] and facts(self.args, self.student_db) == before, 'PROCESSING_APPEND_REJECTED_WITHOUT_WRITES')
        self.ok('student', 'POST', '/api/students/' + self.student + '/uploads/' + current['id'] + '/reset-status', {'targetStatus': 5})
        editable = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + current['id'])
        require(editable['status'] == 5 and editable['contentRevision'] == current['contentRevision'], 'PUBLIC_STATUS_RESET_DOES_NOT_CHANGE_CONTENT_ID')
        result = self.ok('student', 'POST', '/api/students/' + self.student + '/uploads/' + current['id'] + '/append', {'stagingPaths': [staged['stagingPath']]})
        (self.directory / 'new-revision-append-response.json').write_text(json.dumps(result, indent=2) + '\n')
        require(result['success'], 'ACTUAL_PUBLIC_NEW_REVISION_APPEND')
        for attempt in range(300):
            current = self.ok('student', 'GET', '/api/students/' + self.student + '/uploads/' + current['id'])
            # Processing is published before classification's second content
            # save. The retained homework image must actually become mistake
            # before claiming this new revision; status alone is not proof.
            if current['status'] == 2 and len(current['imageEntries']) == len(editable['imageEntries']) + 1 and all(entry['type'] == 'mistake' for entry in current['imageEntries']): break
            time.sleep(.2)
        require(current['status'] == 2 and all(entry['type'] == 'mistake' for entry in current['imageEntries']), 'NEW_REVISION_ACTUAL_CLASSIFICATION_CONTENT_COMMITTED')
        require(current['contentRevision'] != self.mixed['contentRevision'], 'NEW_REVISION_DISTINCT_FROM_ARCHIVE')
        new_path = next(v['path'] for v in current['imageEntries'] if v['path'] not in self.source_bytes)
        self.source_bytes[new_path] = data
        new_item = self.create(current, paths=[new_path]); self.targets(current)
        require(new_item not in self.mixed_items, 'NEW_REVISION_NEW_BUSINESS_ID')
        now = self.service('GET', '/api/integrations/mistake/uploads/' + self.mixed['id'] + '/snapshots/' + self.mixed['contentRevision'] + '/handoff', 'uploads.handoff')[1]
        require(now == old, 'ARCHIVED_RECEIPT_EXACT_AFTER_PUBLIC_COW')
        original = self.operations[1]; require(self.create(original['record'], original['paths'], original['regions'], original['key']) == original['ids'][0], 'OLD_CREATE_REPLAY_AFTER_NEW_REVISION')
        for target in self.intake(self.mixed)['targets']: self.signed(target['targetKey'], self.source_bytes[target['sourcePath']])
        self.new_revision_record = current

    def dependency_degradation(self):
        control = self.config['issuer_control']
        dependencies = [('db', self.args.pg_container, 'ruoyu.deployverify.owner', self.args.owner), ('oss', self.args.s3_container, 'ruoyu.deployverify.owner', self.args.owner), ('student', self.student_host.name, 'ruoyu.deployverify.owner', self.args.owner), ('issuer', control['container'], control['label'], control['owner'])]
        baseline_rows = {db: row_snapshot(self.args, db) for db in (self.student_db, self.mistake_db)}
        baseline = {db: row_facts(rows) for db, rows in baseline_rows.items()}
        (self.directory / 'dependency-before-rows.json').write_text(json.dumps(baseline_rows, indent=2))
        self.fault_record('dependency-before', {'databases': baseline})
        restart_window = None
        restart_log = ''
        for component, container, label, owner in dependencies:
            owned_container(container, label, owner)
            strict.command(['docker', 'stop', '--time', '30', container])
            try:
                status, ready = self.request('mistake', 'GET', '/health/ready', token=None)
                checks = {v['name']: v['ok'] for v in ready['checks']}
                require(status == 503 and checks.get(component) is False, 'REAL_DEPENDENCY_READY_' + component.upper())
                require(self.request('mistake', 'GET', '/health/live', token=None)[0] == 200, 'LIVE_WITH_DEPENDENCY_DOWN')
                self.fault_record('dependency-' + component, {'ready_http': status, 'checks': checks, 'live_http': 200})
            finally:
                if component == 'student': restart_window = [time.time(), None]
                owned_container(container, label, owner); strict.command(['docker', 'start', container])
                # Each readiness check performs real discovery/JWKS requests.
                # Pace recovery instead of exhausting the owned provider's metadata rate budget.
                deadline = time.monotonic() + 180
                restored = False
                last_checks = None
                while time.monotonic() < deadline:
                    try:
                        status, response = self.request('mistake', 'GET', '/health/ready', token=None)
                        last_checks = response['checks']
                        if status == 200: restored = True; break
                    except (OSError, urllib.error.URLError, http.client.HTTPException): pass
                    time.sleep(5)
                self.fault_record('dependency-' + component + '-restored', {'ready_http': 200 if restored else 503, 'checks': last_checks, 'bounded_seconds': 180, 'probe_cadence_seconds': 5})
                require(restored, 'DEPENDENCY_RESTORED_' + component.upper())
                if component == 'student':
                    # Readiness precedes classification's final save. Require the
                    # actual bounded three-save recovery, retaining every observation.
                    deadline = time.monotonic() + 15
                    attempt = 0
                    while True:
                        rows = {db: row_snapshot(self.args, db) for db in baseline}
                        restart_window[1] = time.time()
                        restart_log = subprocess.run(['docker', 'logs', '--since', str(restart_window[0]), self.student_host.name], check=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT).stdout.decode()
                        (self.directory / ('dependency-student-recovery-' + str(attempt) + '-rows.json')).write_text(json.dumps(rows, indent=2))
                        try:
                            restart_facts(baseline_rows, rows, self.student_db, restart_window, restart_log)
                            break
                        except Failure:
                            if time.monotonic() >= deadline: raise
                            attempt += 1; time.sleep(.2)
                    (self.directory / 'dependency-student-recovery.log').write_text(restart_log)
                else: rows = {db: row_snapshot(self.args, db) for db in baseline}
                metadata = restart_facts(baseline_rows, rows, self.student_db, restart_window, restart_log)
                after = {db: row_facts(value) for db, value in rows.items()}
                (self.directory / ('dependency-after-' + component + '-rows.json')).write_text(json.dumps(rows, indent=2))
                self.fault_record('dependency-after-' + component, {'databases': after, 'changed_tables': {db: [table for table in baseline[db] if baseline[db][table] != after[db].get(table)] for db in baseline}, 'proven_student_restart_metadata': metadata})
        require(restart_facts(baseline_rows, rows, self.student_db, restart_window, restart_log) == metadata, 'DEPENDENCY_RESTART_FIXED_FACTS')

    def business_auth_tls(self):
        path = '/api/integrations/mistake/uploads/' + self.single['id'] + '/snapshots/' + self.single['contentRevision'] + '/handoff'
        require(self.service('GET', path, 'uploads.handoff')[0] == 200, 'REAL_SERVICE_RS256_ACCEPTED')
        require(self.service('GET', path, 'uploads.scan')[0] == 403, 'SERVICE_WRONG_SCOPE_REJECTED')
        require(self.service('GET', path, 'uploads.handoff', token=self.admin_token)[0] == 401, 'USER_BEARER_IS_NOT_SERVICE_IDENTITY')
        require(self.request('mistake', 'GET', self.intake_path(self.single), token=None)[0] == 401, 'BUSINESS_ANONYMOUS_REJECTED')
        require(self.request('mistake', 'POST', self.intake_path(self.single) + '/handoff', token='ordinary')[0] == 403, 'ORDINARY_CANNOT_ADMIN_HANDOFF')
        wrong_audience, _ = self.tokens.token(app='PROBE_OTHER')
        require(self.request('mistake', 'GET', self.intake_path(self.single), token=wrong_audience)[0] == 401, 'REAL_PROVIDER_WRONG_AUDIENCE_REJECTED')
        try: oidc.request(oidc.client(), self.student_transport.url + '/health')
        except (ssl.SSLError, urllib.error.URLError): pass
        else: raise Failure('UNTRUSTED_TLS_ACCEPTED')
        changed = {'Mistake__Local__Student__Url': 'https://localhost:' + self.student_transport.url.rsplit(':', 1)[1], 'StudentService__Url': 'https://localhost:' + self.student_transport.url.rsplit(':', 1)[1]}
        self.restart('wrong-student-san', changed)
        try:
            record = self.upload()
            require(self.request('mistake', 'POST', '/api/mistakes/upload', {'studentId': self.student, 'sourceUploadId': record['id'], 'expectedContentRevision': record['contentRevision'], 'requestKey': str(uuid.uuid4()), 'subject': 1, 'grade': 7, 'imagePaths': [v['path'] for v in record['imageEntries']]})[0] == 503, 'NORMAL_CA_WRONG_SAN_REJECTED')
        finally: self.restart('normal-san-restored')

    def disable_replay(self):
        before = {db: facts(self.args, db) for db in (self.student_db, self.mistake_db)}
        extra = {'Mistake__' + name + '__Enabled': 'false' for name in ('SourceIntake', 'SourceTargets', 'SourceReturns', 'SourceHandoffs')}
        extra['Mistake__Student__Enabled'] = 'false'
        extra['Mistake__Student__ServiceAuthentication__Enabled'] = 'false'
        self.restart('explicit-capabilities-off', extra)
        try:
            operation = self.operations[0]
            require(self.create(operation['record'], operation['paths'], operation['regions'], operation['key']) == operation['ids'][0], 'DISABLED_COMPLETED_CREATE_REPLAY')
            require(self.request('mistake', 'POST', self.intake_path(self.single) + '/handoff')[0] == 200, 'DISABLED_COMPLETED_HANDOFF_REPLAY')
            require(self.intake(self.mixed)['handoffCompleted'], 'DISABLED_HISTORICAL_READ')
            record = self.upload()
            status, _ = self.request('mistake', 'POST', '/api/mistakes/upload', {'studentId': self.student, 'sourceUploadId': record['id'], 'expectedContentRevision': record['contentRevision'], 'requestKey': str(uuid.uuid4()), 'subject': 1, 'grade': 7, 'imagePaths': [v['path'] for v in record['imageEntries']]})
            require(status == 503, 'DISABLED_NEW_PROGRESS_REJECTED')
            require(facts(self.args, self.mistake_db) == before[self.mistake_db], 'DISABLED_MISTAKE_FACTS_UNCHANGED')
            self.guards()
        finally: self.restart('enabled-profile-restored')

    def guards(self):
        cases = [(self.student_db, "DELETE FROM source_handoff_receipt"), (self.student_db, 'TRUNCATE upload_source_snapshot'), (self.mistake_db, 'DELETE FROM source_intake'), (self.mistake_db, 'DELETE FROM source_handoff'), (self.mistake_db, 'DELETE FROM source_return'), (self.mistake_db, 'TRUNCATE source_target_attempt')]
        for database, query in cases:
            before = facts(self.args, database)
            result = subprocess.run(['docker', 'exec', '-i', self.args.pg_container, 'psql', '-X', '-At', '-v', 'ON_ERROR_STOP=1', '-U', self.args.pg_user, '-d', database], input=('BEGIN;' + query + ';ROLLBACK;').encode(), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            require(result.returncode != 0 and facts(self.args, database) == before, 'HISTORICAL_GUARD_REJECTS_MUTATION')

    def sigterm_restart(self):
        self.wait_lease(self.new_revision_record)
        before = {db: row_snapshot(self.args, db) for db in (self.student_db, self.mistake_db)}
        (self.directory / 'sigterm-before-rows.json').write_text(json.dumps(before, indent=2))
        start = time.monotonic(); pid = self.host.process.pid; self.host.stop()
        require(time.monotonic() - start < 30, 'SIGTERM_BOUNDED_30_SECONDS')
        self.student_host.stop(); window = [time.time(), None]; self.student_host.restart(); self.host.start('after-sigterm')
        deadline = time.monotonic() + 15
        attempt = 0
        while True:
            after = {db: row_snapshot(self.args, db) for db in before}; window[1] = time.time()
            log = subprocess.run(['docker', 'logs', '--since', str(window[0]), self.student_host.name], check=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT).stdout.decode()
            (self.directory / ('sigterm-after-' + str(attempt) + '-rows.json')).write_text(json.dumps(after, indent=2))
            try:
                metadata = restart_facts(before, after, self.student_db, window, log); break
            except Failure:
                if time.monotonic() >= deadline: raise
                attempt += 1; time.sleep(.2)
        (self.directory / 'sigterm-student-recovery.log').write_text(log)
        require(self.intake(self.mixed)['handoffCompleted'], 'SIGTERM_HISTORY_HTTP_READ')
        self.fault_record('sigterm', {'owned_pid': pid, 'seconds': round(time.monotonic() - start, 3), 'fixed_and_history_facts_equal': True, 'proven_student_restart_metadata': metadata})

    def issuer_token_expiry(self):
        claims = json.loads(oidc.un64(self.initial_admin_token.split('.')[1]))
        expire = claims['exp'] + int(self.profile['IdentityService__ClockSkewSeconds']) + 2
        while time.time() < expire:
            remaining = int(expire - time.time())
            print(self.mode, 'issuer_token_expiry waiting actual issued exp plus 30s skew:', remaining, 'seconds', flush=True)
            time.sleep(min(50, expire - time.time()))
        before = facts(self.args, self.mistake_db)
        require(self.request('mistake', 'GET', self.intake_path(self.single), token=self.initial_admin_token)[0] == 401, 'ACTUAL_PROVIDER_EXPIRED_TOKEN_REJECTED')
        require(self.request('mistake', 'GET', self.intake_path(self.single))[0] == 200, 'FRESH_REAL_PROVIDER_TOKEN_ACCEPTED')
        require(facts(self.args, self.mistake_db) == before, 'TOKEN_EXPIRY_NO_BUSINESS_MUTATION')
        self.fault_record('issued-token-expiry', {'provider_issued_at': claims['iat'], 'provider_exp': claims['exp'], 'validation_skew_seconds': 30, 'observed_utc': int(time.time()), 'expired_http': 401, 'fresh_http': 200, 'global_clock_changed': False, 'provider_configuration_changed': False})


    def connection(self, database):
        return 'Host=' + self.pg_endpoint[0] + ';Port=' + str(self.pg_endpoint[1]) + ';Database=' + database + ';Username=' + self.args.pg_user + ';Password=' + self.pg_password + ';SSL Mode=Disable;'

    def schema(self, database):
        query = """SELECT kind||'|'||name||'|'||definition FROM (
        SELECT 'column' kind,table_name||'.'||column_name name,data_type||'|'||is_nullable||'|'||coalesce(column_default,'') definition FROM information_schema.columns WHERE table_schema='public'
        UNION ALL SELECT 'constraint',conrelid::regclass::text||'.'||conname,pg_get_constraintdef(oid) FROM pg_constraint WHERE connamespace='public'::regnamespace
        UNION ALL SELECT 'index',indexname,indexdef FROM pg_indexes WHERE schemaname='public'
        UNION ALL SELECT 'function',p.oid::regprocedure::text,pg_get_functiondef(p.oid)||coalesce(p.proconfig::text,'') FROM pg_proc p JOIN pg_namespace n ON p.pronamespace=n.oid WHERE n.nspname='public' AND p.prokind='f'
        UNION ALL SELECT 'trigger',tgrelid::regclass::text||'.'||tgname,pg_get_triggerdef(oid) FROM pg_trigger WHERE NOT tgisinternal AND tgrelid IN(SELECT c.oid FROM pg_class c JOIN pg_namespace n ON c.relnamespace=n.oid WHERE n.nspname='public')) x ORDER BY kind,name"""
        return hashlib.sha256(sql(self.args, database, query).encode()).hexdigest()

    def upgrade_restore(self):
        fixture_dll = self.schema_fixture()
        target_count = self.migration_count()
        self.host.stop(); self.student_host.stop()
        original_profile = self.profile.copy(); original_student = self.student_host.environment.copy()
        restored, records = {}, []
        try:
            for version in range(1, target_count + 1):
                database = 'runtime_upgrade_' + self.mode.lower() + '_' + secrets.token_hex(5)
                sql(self.args, 'postgres', 'CREATE DATABASE "' + database + '"')
                environment = {**original_profile, 'ConnectionStrings__MistakeLocal': self.connection(database), 'ConnectionStrings__Default': self.connection(database), 'RuntimeSchemaFixture__Connection': self.connection(database)}
                seed = subprocess.run(['dotnet', fixture_dll, 'seed', str(version)], env=environment, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                (self.directory / ('seed-' + str(version) + '.log')).write_bytes(seed.stdout)
                require(seed.returncode == 0, 'ACTUAL_EXACT_SCHEMA_PREFIX_' + str(version))
                before = facts(self.args, database)
                # Backup is real and precedes the explicit upgrade assertion.
                dump = subprocess.run(['docker', 'exec', '-e', 'PGPASSWORD=' + self.pg_password, self.args.pg_container, 'pg_dump', '-Fc', '-U', self.args.pg_user, '-d', database], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                require(dump.returncode == 0, 'EXACT_PREFIX_BACKUP'); (self.directory / ('upgrade-' + str(version) + '.dump')).write_bytes(dump.stdout)
                upgrade = subprocess.run(['dotnet', self.args.host_dll, '--upgrade-known-db', '--database', database, '--writes-stopped', '--backup-verified'], cwd=self.directory, env=environment, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                (self.directory / ('known-upgrade-' + str(version) + '.log')).write_bytes(upgrade.stdout)
                require(upgrade.returncode == 0 and sql(self.args, database, 'SELECT count(*) FROM "__EFMigrationsHistory"').strip() == str(target_count), 'ACTUAL_HOST_KNOWN_UPGRADE_' + str(version))
                require(all(facts(self.args, database)[name] == value for name, value in before.items() if name != '__EFMigrationsHistory'), 'KNOWN_UPGRADE_EXISTING_FACTS')
                records.append({'schema_prefix': version, 'host_upgrade_exit': 0, 'history_count': target_count})
            for database in (self.student_db, self.mistake_db):
                before_facts, before_schema = facts(self.args, database), self.schema(database)
                dump = subprocess.run(['docker', 'exec', '-e', 'PGPASSWORD=' + self.pg_password, self.args.pg_container, 'pg_dump', '-Fc', '-U', self.args.pg_user, '-d', database], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                require(dump.returncode == 0, 'OWNED_BACKUP'); (self.directory / (database + '.dump')).write_bytes(dump.stdout)
                target = database + '_restore'; sql(self.args, 'postgres', 'CREATE DATABASE "' + target + '"')
                result = subprocess.run(['docker', 'exec', '-i', '-e', 'PGPASSWORD=' + self.pg_password, self.args.pg_container, 'pg_restore', '--exit-on-error', '-U', self.args.pg_user, '-d', target], input=dump.stdout, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                (self.directory / (database + '-restore.log')).write_bytes(result.stderr)
                require(result.returncode == 0 and facts(self.args, target) == before_facts and self.schema(target) == before_schema, 'FULL_DOUBLE_DB_RESTORE_EQUAL')
                restored[database] = target
            self.student_host.remove()
            student_profile = original_student.copy()
            for key in ('ConnectionStrings__StudentDb', 'ConnectionStrings__Default'): student_profile[key] = original_student[key].replace('Database=' + self.student_db + ';', 'Database=' + restored[self.student_db] + ';')
            self.student_host = StudentHost(self.args, self.config, self.args.owner + '-student-' + self.mode.lower(), student_profile)
            self.student_transport.endpoint = self.student_host.endpoint
            self.host.env = {**original_profile, 'ConnectionStrings__MistakeLocal': self.connection(restored[self.mistake_db]), 'ConnectionStrings__Default': self.connection(restored[self.mistake_db])}
            self.host.start('restored-production-host')
            require(self.intake(self.mixed)['handoffCompleted'], 'RESTORED_ACTUAL_HTTP_HISTORY')
            require(self.service('GET', '/api/integrations/mistake/uploads/' + self.mixed['id'] + '/snapshots/' + self.mixed['contentRevision'] + '/handoff', 'uploads.handoff')[1] == self.original_receipt, 'RESTORED_EXACT_HISTORICAL_RECEIPT')
            old_student, old_mistake = self.student_db, self.mistake_db
            self.student_db, self.mistake_db = restored[old_student], restored[old_mistake]
            try:
                self.guards()
                operation = self.operations[0]
                require(self.create(operation['record'], operation['paths'], operation['regions'], operation['key']) == operation['ids'][0], 'RESTORED_PERMANENT_CREATE_REPLAY')
                down = subprocess.run(['dotnet', fixture_dll, 'down', '8'], env={**self.host.env, 'RuntimeSchemaFixture__Connection': self.connection(self.mistake_db)}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                require(down.returncode != 0 and self.schema(self.mistake_db) == self.schema(old_mistake), 'NONEMPTY_TERMINAL_DOWN_REFUSED')
                unknown = self.mistake_db + '_unknown'; sql(self.args, 'postgres', 'CREATE DATABASE "' + unknown + '"')
                clone = subprocess.run(['docker', 'exec', '-i', '-e', 'PGPASSWORD=' + self.pg_password, self.args.pg_container, 'pg_restore', '--exit-on-error', '-U', self.args.pg_user, '-d', unknown], input=dump.stdout, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                require(clone.returncode == 0, 'UNKNOWN_SCHEMA_OWNED_CLONE_RESTORED')
                sql(self.args, unknown, 'ALTER TABLE source_handoff ADD COLUMN runtime_unknown text')
                corrupted = facts(self.args, unknown)
                result = subprocess.run(['dotnet', self.args.host_dll, '--upgrade-known-db', '--database', unknown, '--writes-stopped', '--backup-verified'], cwd=self.directory, env={**original_profile, 'ConnectionStrings__MistakeLocal': self.connection(unknown), 'ConnectionStrings__Default': self.connection(unknown)}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                (self.directory / 'unknown-schema.log').write_bytes(result.stdout)
                require(result.returncode != 0 and facts(self.args, unknown) == corrupted, 'UNKNOWN_SCHEMA_FAIL_CLOSED_UNCHANGED')
                require(facts(self.args, self.mistake_db) == before_facts, 'ALL_STATES_RESTORED_BEFORE_RESUME')
                self.student_transport.faults.clear(); self.s3_transport.blocked_gets.clear()
                self.host.stop()
                self.host.env.update({'Mistake__' + capability + '__Enabled': 'true' for capability in ('SourceIntake', 'SourceTargets', 'SourceReturns', 'SourceHandoffs')})
                self.host.start('restored-pending-enabled')
                self.targets(self.pending_target['record']); self.confirm(self.pending_target['item']); self.handoff(self.pending_target['record'])
                for pending in self.pending_handoffs:
                    if pending['phase'] != 'Conflict': self.handoff(pending['record'])
                    saved = sql(self.args, self.mistake_db, 'SELECT operation_id,payload_digest,phase FROM source_handoff WHERE source_upload_id=' + quote(pending['record']['id'])).strip().split('|')
                    require(saved == [pending['operation_id'], pending['payload_digest'], 'Conflict' if pending['phase'] == 'Conflict' else 'Completed'], 'RESTORED_FIXED_HANDOFF_RESUME')
                for pending in self.pending_returns:
                    if pending['phase'] != 'Conflict': self.reverse(pending['item'])
                    saved = sql(self.args, self.mistake_db, 'SELECT operation_id,phase FROM source_return WHERE item_id=' + quote(pending['item'])).strip().split('|')
                    require(saved == [pending['operation_id'], 'Conflict' if pending['phase'] == 'Conflict' else 'Completed'], 'RESTORED_FIXED_RETURN_RESUME')
                    if pending['payload_digest']:
                        require(sql(self.args, self.mistake_db, 'SELECT payload_digest FROM source_return WHERE item_id=' + quote(pending['item'])).strip() == pending['payload_digest'], 'RESTORED_SEALED_RETURN_DIGEST')
            finally: self.student_db, self.mistake_db = old_student, old_mistake
            self.fault_record('upgrade-restore', {'known_schema_prefixes': records, 'restored_database_count': 2, 'full_schema_data_equal': True, 'history_replay_and_guards': True, 'unknown_schema_rejected': True, 'nonempty_down_rejected': True})
        finally:
            self.host.stop()
            if self.student_host:
                self.student_host.stop(); self.student_host.remove()
            self.student_host = StudentHost(self.args, self.config, self.args.owner + '-student-' + self.mode.lower(), original_student)
            self.student_transport.endpoint = self.student_host.endpoint
            self.host.env = original_profile; self.host.start('original-facts-restored-profile')

    def two_instance_fence(self):
        record = self.upload(2); key = str(uuid.uuid4())
        body = {'studentId': self.student, 'sourceUploadId': record['id'], 'expectedContentRevision': record['contentRevision'], 'requestKey': key, 'subject': 1, 'grade': 7, 'rootCause': 'Owned two-instance race', 'imagePaths': [v['path'] for v in record['imageEntries']]}
        second_directory = self.directory / 'second-instance'
        second = strict.Host(self.args.host_dll, second_directory, {**self.profile, 'Mistake__Http__Port': str(strict.available_port())})
        second.start('independent-instance')
        race_pids = [self.host.process.pid, second.process.pid]
        def remote():
            request = urllib.request.Request(second.base + '/api/mistakes/upload', data=json.dumps(body).encode(), headers={'Content-Type': 'application/json', 'Authorization': 'Bearer ' + self.admin_token}, method='POST')
            try: response = oidc.client().open(request, timeout=45)
            except urllib.error.HTTPError as error: response = error
            with response: return response.status, json.loads(response.read())
        try:
            barrier = threading.Barrier(3)
            first_thread, first = self.async_request(lambda: (barrier.wait(), self.request('mistake', 'POST', '/api/mistakes/upload', body))[1])
            second_thread, other = self.async_request(lambda: (barrier.wait(), remote())[1]); barrier.wait()
            first_thread.join(45); second_thread.join(45)
            require(not first_thread.is_alive() and not second_thread.is_alive(), 'TWO_INSTANCE_RACE_BOUNDED')
            require(any(v.get('response', [None])[0] == 200 for v in (first, other)), 'TWO_INSTANCE_ONE_COMPLETES')
            one = self.ok('mistake', 'POST', '/api/mistakes/upload', body)['createdItemIds']; two = remote()
            require(two[0] == 200 and two[1]['data']['createdItemIds'] == one and len(one) == 1, 'TWO_INDEPENDENT_HOSTS_SAME_FIXED_RESULT')
            previous = sql(self.args, self.mistake_db, 'SELECT owner_id,fence FROM source_intake WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
            self.wait_lease(record)
            extra = self.create(record, regions=[{'sourceImagePath': record['imageEntries'][0]['path'], 'boundingBox': {'x1': 0, 'y1': 0, 'x2': 2, 'y2': 2}}])
            current = sql(self.args, self.mistake_db, 'SELECT owner_id,fence FROM source_intake WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
            require(int(current[1]) > int(previous[1]) and current[0] != previous[0], 'REAL_NEW_LEASE_FENCE_TAKEOVER')
            # The real race has completed. Freeze both owned writers only for the
            # SQL rollback check: a target worker may otherwise legitimately
            # acquire a newer lease and add a candidate during the snapshots.
            # The separate late-owner cell retains the live, in-flight race.
            second.stop(); self.host.stop()
            before_rows = row_snapshot(self.args, self.mistake_db)
            (self.directory / 'two-instance-late-before-rows.json').write_text(json.dumps(before_rows, indent=2))
            before_source = json.loads(sql(self.args, self.mistake_db, 'SELECT row_to_json(s) FROM source_intake s WHERE source_upload_id=' + quote(record['id'])).strip())
            before = row_facts(before_rows)
            late = subprocess.run(['docker', 'exec', '-i', self.args.pg_container, 'psql', '-X', '-At', '-v', 'ON_ERROR_STOP=1', '-v', 'VERBOSITY=verbose', '-U', self.args.pg_user, '-d', self.mistake_db], input=('BEGIN; UPDATE source_intake SET owner_id=' + quote(previous[0]) + ',fence=' + previous[1] + ' WHERE source_upload_id=' + quote(record['id']) + ';COMMIT;').encode(), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
            (self.directory / 'two-instance-late-sql.stdout').write_bytes(late.stdout)
            (self.directory / 'two-instance-late-sql.stderr').write_bytes(late.stderr)
            after_rows = row_snapshot(self.args, self.mistake_db)
            after = row_facts(after_rows)
            (self.directory / 'two-instance-late-after-rows.json').write_text(json.dumps(after_rows, indent=2))
            after_source = json.loads(sql(self.args, self.mistake_db, 'SELECT row_to_json(s) FROM source_intake s WHERE source_upload_id=' + quote(record['id'])).strip())
            (self.directory / 'two-instance-late-control-private.json').write_text(json.dumps({'previous_owner_fence': previous, 'current_owner_fence': current, 'source_before': before_source, 'source_after': after_source}, indent=2))
            self.fault_record('two-instance-late-transaction', {'sql_exit': late.returncode, 'expected_guard_p0001_source_managed': b'P0001' in late.stderr and b'source_managed' in late.stderr, 'all_live_table_digests_equal': after == before, 'changed_tables': [table for table in before if before[table] != after.get(table)], 'previous_fence': int(previous[1]), 'takeover_fence': int(current[1]), 'observed_fence_before': before_source['fence'], 'observed_fence_after': after_source['fence'], 'lease_before': before_source['lease_until'], 'lease_after': after_source['lease_until'], 'source_before_after_equal': before_source == after_source, 'before_facts': before, 'after_facts': after})
            require(late.returncode != 0 and b'P0001' in late.stderr and b'source_managed' in late.stderr and after_rows == before_rows and after == before, 'LATE_PREVIOUS_FENCE_COMMIT_REFUSED')
            self.host.start('two-instance-after-frozen-rollback')
            self.targets(record); self.confirm(one[0]); self.confirm(extra); self.handoff(record)
            require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'TWO_INSTANCE_ONE_RECEIPT')
            self.fault_record('two-instance-fence', {'independent_owned_pids': race_pids, 'resumed_owned_pid': self.host.process.pid, 'initial_http': [first.get('response', [None])[0], other.get('response', [None])[0]], 'prior_fence': int(previous[1]), 'new_fence': int(current[1]), 'old_owner_late_commit_rejected': True, 'rollback_all_fields_equal': True, 'owned_writers_stopped_for_sql_rollback_only': True, 'one_receipt': True})
        finally:
            second.stop()
            if self.host.process is None: self.host.start('two-instance-failure-recovery')

    def late_owner_worker(self):
        record = self.upload(2)
        calls = self.vl.calls
        self.vl.delay = 95
        # Isolate only this old Mistake process; Student and the takeover host retain PG access.
        old_transport = DockerCommitTransport(self.args, self.mode + '-old-owner')
        old_connection = self.profile['ConnectionStrings__MistakeLocal'].replace(';Port=' + str(self.commit_transport.port) + ';', ';Port=' + str(old_transport.port) + ';')
        self.restart('late-owner-polling', {'ConnectionStrings__MistakeLocal': old_connection, 'ConnectionStrings__Default': old_connection, 'Mistake__Workers__UploadPollingWorker__Enabled': 'true'})
        old_worker_pid = self.host.process.pid
        second = None
        stopped = False
        try:
            deadline = time.monotonic() + 100
            while self.vl.calls == calls and time.monotonic() < deadline: time.sleep(.2)
            require(self.vl.calls > calls, 'ACTUAL_OLD_OWNER_VL_IN_FLIGHT')
            prior = sql(self.args, self.mistake_db, 'SELECT owner_id,fence,snapshot_id FROM source_intake WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
            require(len(prior) == 3, 'OLD_OWNER_DURABLE_CLAIM')
            old_call = calls + 1
            self.vl.delay = 0
            owned_container(old_transport.name, 'ruoyu.deployverify.owner', self.args.owner)
            strict.command(['docker', 'stop', '--time', '30', old_transport.name]); stopped = True
            profile = {**self.profile, 'ConnectionStrings__MistakeLocal': self.connection(self.mistake_db), 'ConnectionStrings__Default': self.connection(self.mistake_db), 'Mistake__Workers__UploadPollingWorker__Enabled': 'true', 'Mistake__Http__Port': str(strict.available_port())}
            second = strict.Host(self.args.host_dll, self.directory / 'late-owner-second', profile); second.start('independent-takeover')
            deadline = time.monotonic() + 150
            while time.monotonic() < deadline:
                current = sql(self.args, self.mistake_db, 'SELECT owner_id,fence,snapshot_id,materialized FROM source_intake WHERE source_upload_id=' + quote(record['id'])).strip().split('|')
                if len(current) == 4 and current[3] == 't': break
                time.sleep(.5)
            require(len(current) == 4 and current[3] == 't' and current[0] != prior[0] and int(current[1]) > int(prior[1]) and current[2] == prior[2], 'ACTUAL_SECOND_HOST_FIXED_SNAPSHOT_TAKEOVER')
            takeover_at = time.monotonic()
            groups = sql(self.args, self.mistake_db, 'SELECT item_id FROM source_intake_group WHERE source_upload_id=' + quote(record['id'])).splitlines()
            require(len(groups) == 1, 'TAKEOVER_ONE_COMPLETE_AUTOMATIC_GROUP')
            # Restore the old process's PG before its late VL attempt; the new fence must still win.
            owned_container(old_transport.name, 'ruoyu.deployverify.owner', self.args.owner)
            strict.command(['docker', 'start', old_transport.name]); stopped = False
            old_transport.wait_ready()
            while not any(v['call'] == old_call for v in self.vl.responses) and time.monotonic() < deadline: time.sleep(.2)
            old_response = next((v for v in self.vl.responses if v['call'] == old_call), None)
            require(old_response is not None and old_response['attempted'] > takeover_at, 'ACTUAL_OLD_VL_RESPONSE_ATTEMPT_AFTER_TAKEOVER')
            self.restart('late-owner-normal-restored', {'Mistake__Workers__UploadPollingWorker__Enabled': 'false'})
            require(sql(self.args, self.mistake_db, 'SELECT item_id FROM source_intake_group WHERE source_upload_id=' + quote(record['id'])).splitlines() == groups, 'LATE_OWNER_NO_EXTRA_ITEM_OR_REPLACEMENT')
            self.targets(record); self.confirm(groups[0]); self.handoff(record)
            require(sql(self.args, self.student_db, 'SELECT count(*) FROM source_handoff_receipt WHERE source_upload_id=' + quote(record['id'])).strip() == '1', 'LATE_OWNER_ONE_PROVIDER_RECEIPT')
            self.fault_record('late-owner-worker', {'independent_owned_pids': [old_worker_pid, second.process.pid], 'restarted_owned_pid': self.host.process.pid, 'previous_fence': int(prior[1]), 'takeover_fence': int(current[1]), 'same_snapshot': True, 'old_vl_response_attempt_after_takeover': True, 'old_vl_transport_write_succeeded': old_response['write_succeeded'], 'old_client_received_response': 'not_observable_from_fixture', 'old_process_pg_restored_before_late_attempt': True, 'one_group_and_receipt': True, 'global_clock_changed': False})
        finally:
            self.vl.delay = 0
            if stopped:
                owned_container(old_transport.name, 'ruoyu.deployverify.owner', self.args.owner)
                strict.command(['docker', 'start', old_transport.name])
            if second: second.stop()
            self.restart('late-owner-final-normal', {'Mistake__Workers__UploadPollingWorker__Enabled': 'false'})
            old_transport.close()


    def object_boundaries(self):
        target = self.intake(self.single)['targets'][0]['targetKey']
        before = facts(self.args, self.mistake_db)
        signed = self.ok('mistake', 'POST', '/api/mistakes/presigned-url', {'objectPath': target, 'expirySeconds': 300, 'size': 'full'})['url']
        original = urllib.parse.urlsplit(signed)
        wrong_prefix = urllib.parse.urlunsplit(original._replace(path='/unowned-prefix' + original.path))
        require(oidc.request(oidc.client(), wrong_prefix)[0] == 404, 'WRONG_PUBLIC_PREFIX_NOT_READABLE')
        pieces = original.path.split('/'); bucket = self.oss_env['Mistake__Local__Oss__BucketName']
        wrong_bucket = urllib.parse.urlunsplit(original._replace(path=original.path.replace('/' + bucket + '/', '/unowned-bucket/', 1)))
        require(oidc.request(oidc.client(), wrong_bucket)[0] == 404, 'WRONG_PUBLIC_BUCKET_NOT_READABLE')
        changed_authority = urllib.parse.urlunsplit(original._replace(netloc='127.0.0.1:' + str(strict.available_port())))
        try: oidc.request(oidc.client(), changed_authority, timeout=2)
        except (urllib.error.URLError, OSError): pass
        else: raise Failure('WRONG_PUBLIC_AUTHORITY_READABLE')
        require(facts(self.args, self.mistake_db) == before, 'PUBLIC_REJECTIONS_NO_FACT_CHANGE')
        for path, expected in self.source_bytes.items():
            actual = strict.s3_request(self.oss_env, 'GET', '/' + bucket + '/' + path)
            require(actual == expected, 'ALL_ORIGINAL_SOURCE_BYTES_RETAINED')
        returns = sql(self.args, self.mistake_db, "SELECT a.object_key,a.phase,o.expected_length,o.expected_sha256 FROM source_return_attempt a JOIN source_return_object o USING(item_id,position) WHERE a.phase IN ('CopySettled','Verified') AND a.copy_settled_at IS NOT NULL").splitlines()
        require(returns, 'REAL_REVERSE_COPY_SETTLED_EXISTS')
        for row in returns:
            path, phase, length, digest = row.split('|')
            actual = strict.s3_request(self.oss_env, 'GET', '/' + bucket + '/' + path)
            require(len(actual) == int(length) and hashlib.sha256(actual).hexdigest() == digest, 'COPY_SETTLED_EXACT_REVERSE_BYTES')
        payload = b'R' * (32 * 1024 * 1024)
        path = 'mistakes/owned-runtime-capacity/' + str(uuid.uuid4())
        transport_env = {**self.oss_env, 'Mistake__Local__Oss__InternalEndpoint': self.s3_transport.url}
        strict.s3_request(transport_env, 'PUT', '/' + bucket + '/' + path, payload=payload)
        require(strict.s3_request(transport_env, 'GET', '/' + bucket + '/' + path) == payload, 'S3_TRANSPORT_EXACT_32_MIB_ACTUAL_ROUNDTRIP')
        attempts = len(self.s3_transport.events)
        try: strict.s3_request(transport_env, 'PUT', '/' + bucket + '/' + path + '-over', payload=payload + b'R')
        except (Failure, OSError, http.client.HTTPException): pass
        else: raise Failure('S3_TRANSPORT_OVER_32_MIB_ACCEPTED')
        require(len(self.s3_transport.events) == attempts, 'OVERSIZE_NOT_FORWARDED_TO_S3')
        self.fault_record('object-boundaries', {'original_source_count': len(self.source_bytes), 'copy_settled_reverse_count': len(returns), 'all_bytes_length_sha256_verified': True, 'wrong_bucket_prefix_authority_rejected': True, 'actual_s3_transport_bytes': len(payload), 'oversize_request_rejected_before_forward': True, 'physical_gc': False})


FULL_CELLS = ('startup', 'invalid_enabled_profiles', 'manual_lifecycle', 'replay_and_learning', 'automatic', 'new_revision',
              'student_commit_before', 'student_commit_during', 'student_commit_after',
              'mistake_commit_before', 'mistake_commit_during', 'mistake_commit_after',
              'unknown_copy', 'reverse_copy_cancel', 'object_boundaries', 'history_get_failure', 'two_instance_fence', 'late_owner_worker', 'business_auth_tls',
              'dependency_degradation', 'disable_replay', 'full_state_fixtures', 'upgrade_restore', 'sigterm_restart', 'issuer_token_expiry')


def certificates(args, config):
    strict.command(['openssl', 'req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-keyout', str(args.private / 'ca.key'), '-out', str(args.private / 'ca.crt'), '-days', '3', '-subj', '/CN=Owned Student Runtime CA', '-addext', 'basicConstraints=critical,CA:TRUE', '-addext', 'keyUsage=critical,keyCertSign,cRLSign', '-addext', 'subjectKeyIdentifier=hash'])
    strict.command(['openssl', 'req', '-newkey', 'rsa:2048', '-nodes', '-keyout', str(args.private / 'server.key'), '-out', str(args.private / 'server.csr'), '-subj', '/CN=127.0.0.1'])
    extensions = args.private / 'extensions'; extensions.write_text('subjectAltName=IP:127.0.0.1\nextendedKeyUsage=serverAuth\nbasicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nauthorityKeyIdentifier=keyid,issuer\nsubjectKeyIdentifier=hash\n')
    strict.command(['openssl', 'x509', '-req', '-in', str(args.private / 'server.csr'), '-CA', str(args.private / 'ca.crt'), '-CAkey', str(args.private / 'ca.key'), '-CAcreateserial', '-out', str(args.private / 'server.crt'), '-days', '3', '-extfile', str(extensions)])
    strict.command(['openssl', 'genpkey', '-algorithm', 'RSA', '-pkeyopt', 'rsa_keygen_bits:2048', '-out', str(args.private / 'service.key')])
    strict.command(['openssl', 'pkey', '-in', str(args.private / 'service.key'), '-pubout', '-out', str(args.private / 'service.pub')])
    bundle = pathlib.Path('/etc/ssl/certs/ca-certificates.crt').read_bytes() + pathlib.Path(config['ca']).read_bytes() + (args.private / 'ca.crt').read_bytes()
    (args.private / 'bundle.pem').write_bytes(bundle)
    for path in args.private.iterdir():
        if path.is_file(): path.chmod(0o600)


def run(args, config):
    args.evidence = pathlib.Path(args.evidence).resolve()
    args.evidence.mkdir(parents=True, exist_ok=False)
    args.private = args.evidence.parent.parent / 'private' / ('enabled-' + secrets.token_hex(6))
    args.private.mkdir(mode=0o700, parents=True)
    require(re.fullmatch(r'mistake-deployverify-[a-f0-9]+', args.owner), 'RESOURCE_OWNER_NAME')
    for name in (args.pg_container, args.s3_container): owned_container(name, 'ruoyu.deployverify.owner', args.owner)
    control = config['issuer_control']; owned_container(control['container'], control['label'], control['owner'])
    require(re.fullmatch(r'[^\s]+@sha256:[a-f0-9]{64}', args.transport_image) is not None, 'TRANSPORT_IMAGE_NOT_PINNED')
    before = docker_inventory()
    (args.evidence / 'before-inventory.json').write_text(json.dumps(before, indent=2) + '\n')
    certificates(args, config)
    tokens = strict.Tokens(config); tokens.load()
    admin_token, admin_actor = tokens.token()
    ordinary_token, ordinary_actor = tokens.token(admin=False)
    cells = tuple(args.development_cells.split(',')) if args.development_cells else FULL_CELLS
    require(all(name in FULL_CELLS for name in cells), 'UNKNOWN_MATRIX_CELL')
    results, manifests = [], []
    for mode in ('Local', 'Platform'):
        runtime = Runtime(args, config, mode, tokens, (admin_token, admin_actor, ordinary_token, ordinary_actor))
        success = False
        try:
            if runtime.cell('setup', runtime.setup):
                for name in cells:
                    if not runtime.cell(name, lambda name=name: getattr(runtime, name)()): break
            success = len(runtime.results) == len(cells) + 1 and all(v['passed'] for v in runtime.results)
        finally:
            runtime.close(success)
            results.extend(runtime.results)
            manifests.append({'mode': mode, 'student_db': runtime.student_db, 'mistake_db': runtime.mistake_db,
                              'student_container': args.owner + '-student-' + mode.lower(), 'pg_transport_container': args.owner + '-pg-transport-' + mode.lower(),
                              'private_recovery_directory': str(runtime.directory), 'runtime_image': config['runtime_image']})
    after = docker_inventory()
    excluded = {control['container']}
    unrelated_before = {v['name']: v for v in before if not v['name'].startswith(args.owner + '-') and v['name'] not in excluded}
    unrelated_after = {v['name']: v for v in after if not v['name'].startswith(args.owner + '-') and v['name'] not in excluded}
    inventory_equal = unrelated_before == unrelated_after
    complete = not args.development_cells and len(results) == 2 * (len(FULL_CELLS) + 1)
    summary = {'commit': args.commit, 'runtime_image': config['runtime_image'], 'utc': time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime()),
               'complete_required_matrix': complete, 'dependency_skips': 0, 'cells': results, 'owner_manifest': manifests,
               'unrelated_before_after_equal': inventory_equal, 'passed': complete and inventory_equal and all(v['passed'] for v in results)}
    (args.evidence / 'after-inventory.json').write_text(json.dumps(after, indent=2) + '\n')
    (args.evidence / 'summary.json').write_text(json.dumps(summary, indent=2) + '\n')
    require(inventory_equal, 'UNRELATED_RESOURCE_CHANGED')
    require(all(v['passed'] for v in results), 'RUNTIME_MATRIX_FAILED')
    require(complete, 'DEVELOPMENT_SUBSET_NOT_FULL_ACCEPTANCE')
    print('PASS complete real Student-enabled Local+Platform production runtime matrix, no dependency skips', flush=True)


def main():
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=('validate', 'run'))
    parser.add_argument('--fixture', required=True)
    parser.add_argument('--host-dll'); parser.add_argument('--student-publish')
    parser.add_argument('--pg-container'); parser.add_argument('--pg-user')
    parser.add_argument('--s3-container'); parser.add_argument('--network'); parser.add_argument('--owner')
    parser.add_argument('--commit'); parser.add_argument('--evidence'); parser.add_argument('--transport-image')
    parser.add_argument('--development-cells', help=argparse.SUPPRESS)
    args = parser.parse_args()
    try:
        config = fixture(args.fixture)
        if args.action == 'validate': print('PASS restricted real-provider/runtime fixture validation'); return 0
        for name in ('host_dll', 'student_publish', 'pg_container', 'pg_user', 's3_container', 'network', 'owner', 'commit', 'evidence', 'transport_image'):
            require(getattr(args, name), 'MISSING_' + name.upper())
        signal.signal(signal.SIGTERM, lambda *_: (_ for _ in ()).throw(Failure('INTERRUPTED')))
        signal.signal(signal.SIGINT, lambda *_: (_ for _ in ()).throw(Failure('INTERRUPTED')))
        run(args, config)
        return 0
    except Exception as error:
        if args.action == 'run' and args.evidence and pathlib.Path(args.evidence).is_dir():
            reason = str(error) if isinstance(error, Failure) else type(error).__name__
            (pathlib.Path(args.evidence) / 'failure.json').write_text(json.dumps({'passed': False, 'commit': args.commit, 'error': reason, 'complete_required_matrix': False, 'dependency_skips': 0}) + '\n')
            if getattr(args, 'private', None): (args.private / 'initialization-failure.log').write_text(traceback.format_exc())
        print('FAIL enabled runtime:', str(error) if isinstance(error, Failure) else type(error).__name__, flush=True)
        return 1


if __name__ == '__main__': sys.exit(main())
