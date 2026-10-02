#!/usr/bin/env python3
"""Explicit real OIDC boundary probe for the existing isolated Mistake deployment runner."""
import argparse
import hashlib
import hmac
import datetime
import http.client
import http.cookiejar
import http.server
import importlib.util
import json
import os
import pathlib
import resource
import secrets
import shutil
import signal
import socket
import ssl
import subprocess
import sys
import threading
import time
import urllib.parse
import uuid

ROOT = pathlib.Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('oidc', ROOT / 'docs/deploy-test/scripts/isolated_oidc_probe.py')
oidc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(oidc)
Failure = oidc.Failure
require = oidc.require


def fixture(path):
    path = pathlib.Path(path)
    require(path.is_file() and not path.is_symlink() and path.stat().st_mode & 0o777 == 0o600, 'FIXTURE_PERMISSION')
    config = json.loads(path.read_text())
    for key in ('issuer', 'callback', 'ca', 'apps', 'admin', 'ordinary'):
        require(config.get(key), 'FIXTURE_' + key.upper())
    for name in ('issuer', 'callback'):
        uri = urllib.parse.urlsplit(config[name])
        require(uri.scheme == 'https' and uri.hostname and not uri.username and not uri.query and not uri.fragment, 'FIXTURE_' + name.upper())
    require(config['callback'].endswith('/api/auth/oidc/callback'), 'FIXTURE_CALLBACK')
    require(pathlib.Path(config['ca']).is_file(), 'FIXTURE_CA')
    ssl.create_default_context(cafile=config['ca'])
    for app in ('ADMIN', 'PROBE_OTHER'):
        require(isinstance(config['apps'].get(app), str) and config['apps'][app], 'FIXTURE_APP_' + app)
    for account in ('admin', 'ordinary'):
        require(all(isinstance(config[account].get(k), str) and config[account][k] for k in ('username', 'password')), 'FIXTURE_' + account.upper())
    return config


class Tokens(oidc.Probe):
    """Use the existing real provider login, CSRF, Code/S256, JWK verifier in memory."""
    def exchange(self, flow, code, mode='valid'):
        form = {'grant_type': 'authorization_code', 'client_id': flow['app'], 'client_secret': self.config['apps'][flow['app']],
                'code': code, 'redirect_uri': self.callback, 'code_verifier': flow['verifier']}
        status, headers, body = oidc.request(self.http, self.issuer + '/oauth2/token', form=form)
        require(status == 200 and 'no-store' in headers.get('Cache-Control', ''), 'TOKEN_EXCHANGE')
        result = json.loads(body)
        subject_hash = self.verify(result['id_token'], flow['app'], flow['nonce'], flow['admin'], True)
        require(self.verify(result['access_token'], flow['app'], flow['nonce'], flow['admin'], False) == subject_hash, 'TOKEN_SUBJECT')
        flow['token'] = result['access_token']
        flow['subject'] = json.loads(oidc.un64(result['access_token'].split('.')[1]))['sub']
        return True

    def token(self, app='ADMIN', admin=True):
        state, nonce, verifier = (secrets.token_urlsafe(48) for _ in range(3))
        flow = {'app': app, 'admin': admin, 'mode': 'valid', 'nonce': nonce, 'verifier': verifier, 'event': threading.Event()}
        self.flows[state] = flow
        try:
            browser = oidc.client(self.config['ca'], http.cookiejar.CookieJar(), self.config.get('routes'))
            query = {'response_type': 'code', 'client_id': app, 'redirect_uri': self.callback, 'scope': 'openid profile', 'state': state,
                     'nonce': nonce, 'code_challenge': oidc.b64(hashlib.sha256(verifier.encode()).digest()), 'code_challenge_method': 'S256'}
            status, headers, _ = oidc.request(browser, self.issuer + '/oauth2/authorize?' + urllib.parse.urlencode(query))
            require(status == 302 and 'no-store' in headers.get('Cache-Control', ''), 'AUTHORIZE')
            login = urllib.parse.urljoin(self.issuer, headers['Location'])
            require(login.startswith(self.issuer + '/oauth2/login?login_handle='), 'LOGIN_DESTINATION')
            status, _, body = oidc.request(browser, login)
            require(status == 200, 'LOGIN_FORM')
            parser = oidc.Inputs(); parser.feed(body.decode())
            require(parser.values.get('__RequestVerificationToken') and parser.values.get('login_handle'), 'LOGIN_CSRF')
            account = self.config['admin' if admin else 'ordinary']
            status, headers, _ = oidc.request(browser, self.issuer + '/oauth2/login', form={**parser.values, **account, 'action': 'login'})
            require(status == 302, 'LOGIN_RESULT')
            destination = headers.get('Location', '')
            require(destination.startswith(self.callback + '?'), 'CALLBACK_DESTINATION')
            # This authorized caller receives the registered redirect in memory; it does not replace the retained remote callback server.
            self.callback_received(urllib.parse.urlsplit(destination).query)
            require(flow.get('passed') and flow.get('token'), 'CALLBACK_EXCHANGE')
            return flow['token'], flow['subject']
        finally:
            self.flows.pop(state, None)

    def load(self):
        discovery = self.json_get('/.well-known/openid-configuration')
        require(discovery['issuer'] == self.issuer and discovery['token_endpoint'] == self.issuer + '/oauth2/token'
                and 'S256' in discovery['code_challenge_methods_supported'], 'DISCOVERY_CONTRACT')
        require(discovery['jwks_uri'].startswith(self.issuer + '/'), 'JWKS_ORIGIN')
        status, _, body = oidc.request(self.http, discovery['jwks_uri'])
        require(status == 200, 'JWKS'); self.jwks = json.loads(body)['keys']
        # Normal chain/SAN verification for the existing callback's public authority, without modifying its lifecycle.
        status, _, _ = oidc.request(self.http, self.callback.rsplit('/api/', 1)[0] + '/health')
        require(status == 200, 'CALLBACK_TLS')
        try:
            oidc.request(oidc.client(), self.issuer + '/.well-known/openid-configuration')
        except Exception:
            pass
        else:
            raise Failure('UNKNOWN_CA_ACCEPTED')


def command(args, *, data=None, env=None):
    result = subprocess.run(args, input=data, env=env, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    require(result.returncode == 0, 'OWNED_COMMAND')
    return result.stdout


def available_port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0)); return sock.getsockname()[1]


class Sentinel:
    def __init__(self):
        self.count = 0
        owner = self
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_GET(self):
                owner.count += 1; self.send_response(503); self.end_headers()
            do_POST = do_GET
        self.server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True); self.thread.start()
        self.url = 'http://127.0.0.1:' + str(self.server.server_port)
    def close(self):
        self.server.shutdown(); self.server.server_close(); self.thread.join()


class ObjectProxy:
    def __init__(self, endpoint, bucket, prefix, connection_factory=None):
        owner = self
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_GET(self):
                path = self.path
                if path.startswith('/' + prefix + '/'): path = path[len(prefix) + 1:]
                if not path.startswith('/' + bucket + '/') and path.split('?')[0] != '/' + bucket:
                    self.send_response(404); self.end_headers(); return
                connection = (connection_factory or http.client.HTTPConnection)(endpoint, timeout=10)
                try:
                    connection.request('GET', path, headers={'Host': self.headers['Host']})
                    response = connection.getresponse(); body = response.read()
                    self.send_response(response.status); self.send_header('Content-Length', str(len(body))); self.end_headers(); self.wfile.write(body)
                finally: connection.close()
        self.server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True); self.thread.start()
        self.url = 'http://127.0.0.1:' + str(self.server.server_port) + '/' + prefix
    def close(self):
        self.server.shutdown(); self.server.server_close(); self.thread.join()


def s3_request(env, method, path, query='', payload=b''):
    """SigV4 for owned bucket setup and read-only inventory; secrets stay in memory."""
    endpoint = env['Mistake__Local__Oss__InternalEndpoint']
    now = datetime.datetime.now(datetime.timezone.utc)
    stamp, day = now.strftime('%Y%m%dT%H%M%SZ'), now.strftime('%Y%m%d')
    digest = hashlib.sha256(payload).hexdigest()
    canonical = method + '\n' + path + '\n' + query + '\nhost:' + endpoint + '\nx-amz-content-sha256:' + digest + '\nx-amz-date:' + stamp + '\n\nhost;x-amz-content-sha256;x-amz-date\n' + digest
    scope = day + '/us-east-1/s3/aws4_request'
    signing = 'AWS4-HMAC-SHA256\n' + stamp + '\n' + scope + '\n' + hashlib.sha256(canonical.encode()).hexdigest()
    key = ('AWS4' + env['Mistake__Local__Oss__SecretKey']).encode()
    for value in (day, 'us-east-1', 's3', 'aws4_request'): key = hmac.new(key, value.encode(), hashlib.sha256).digest()
    signature = hmac.new(key, signing.encode(), hashlib.sha256).hexdigest()
    auth = 'AWS4-HMAC-SHA256 Credential=' + env['Mistake__Local__Oss__AccessKey'] + '/' + scope + ', SignedHeaders=host;x-amz-content-sha256;x-amz-date, Signature=' + signature
    connection = http.client.HTTPConnection(endpoint, timeout=10)
    try:
        connection.request(method, path + ('?' + query if query else ''), body=payload, headers={'Authorization': auth, 'x-amz-date': stamp, 'x-amz-content-sha256': digest})
        response = connection.getresponse(); body = response.read()
        require(response.status == 200, 'S3_' + method)
        return body
    finally: connection.close()


def s3_inventory(env):
    return hashlib.sha256(s3_request(env, 'GET', '/' + env['Mistake__Local__Oss__BucketName'], 'list-type=2')).hexdigest()


class Host:
    def __init__(self, dll, directory, env):
        self.dll, self.directory, self.env, self.process = dll, directory, env, None
    def start(self, label, extra=None):
        require(self.process is None, 'HOST_ALREADY_STARTED')
        self.directory.mkdir(parents=True, exist_ok=True)
        for settings in pathlib.Path(self.dll).parent.glob('appsettings*.json'): shutil.copy2(settings, self.directory)
        self.output = open(self.directory / (label + '.log'), 'wb')
        self.process = subprocess.Popen(['dotnet', self.dll], cwd=self.directory, env={**self.env, **(extra or {})}, stdout=self.output, stderr=subprocess.STDOUT)
        self.base = 'http://127.0.0.1:' + self.env['Mistake__Http__Port']
        deadline = time.monotonic() + 45
        while time.monotonic() < deadline:
            require(self.process.poll() is None, 'HOST_START')
            try:
                if oidc.request(oidc.client(), self.base + '/health/live')[0] == 200: return
            except Exception: pass
            time.sleep(.1)
        raise Failure('HOST_READY_TIMEOUT')
    def stop(self):
        if self.process is None: return
        process = self.process
        # Popen owns this PID; an exited/recycled PID is never signaled.
        if process.poll() is None:
            process.terminate()
            try: process.wait(timeout=15)
            except subprocess.TimeoutExpired:
                process.kill(); process.wait(); raise Failure('HOST_SHUTDOWN_TIMEOUT')
        self.output.close(); self.process = None
        try:
            oidc.request(oidc.client(), self.base + '/health/live', timeout=1)
        except Exception: return
        raise Failure('HOST_LISTENER_REMAINED')


def run(args, config):
    evidence = pathlib.Path(args.evidence); evidence.mkdir(parents=True, exist_ok=True)
    env = {k: v for k, v in os.environ.items() if not k.upper().endswith('_PROXY') and not k.startswith(('IdentityService__', 'Mistake__', 'Oss__', 'StudentService__', 'ConnectionStrings__', 'CONSUL_', 'Loki__', 'VlAnalyzer__'))}
    for key in ('ConnectionStrings__MistakeLocal', 'Mistake__Local__Oss__InternalEndpoint', 'Mistake__Local__Oss__AccessKey',
                'Mistake__Local__Oss__SecretKey', 'Mistake__Local__Oss__BucketName'):
        require(os.environ.get(key), 'RUNTIME_' + key); env[key] = os.environ[key]
    require(args.pg_container.startswith('mistake-deployverify-'), 'PG_OWNER')
    require(args.minio_container.startswith('mistake-deployverify-'), 'S3_OWNER')
    sentinel = Sentinel()
    proxy = None
    bundle = evidence / 'caller-ca-bundle.pem'
    system_ca = ssl.get_default_verify_paths().cafile
    bundle.write_bytes((pathlib.Path(system_ca).read_bytes() if system_ca else b'') + pathlib.Path(config['ca']).read_bytes())
    env.update({'DOTNET_ENVIRONMENT': 'Production', 'ASPNETCORE_ENVIRONMENT': 'Production', 'SSL_CERT_FILE': str(bundle),
                'Mistake__ConfigMode': 'Local', 'Mistake__Student__Enabled': 'false', 'Mistake__Local__Student__Url': sentinel.url,
                'StudentService__Url': sentinel.url, 'CONSUL_HTTP_ADDR': sentinel.url.split('://')[1], 'Loki__Uri': sentinel.url,
                'Mistake__Workers__UploadPollingWorker__Enabled': 'false', 'Mistake__Workers__ReanalyzeJobHostedService__Enabled': 'false',
                'Mistake__Workers__ReanalyzeJobCleanupService__Enabled': 'false', 'VlAnalyzer__ApiKey': '',
                'Mistake__Local__Oss__InternalSecure': 'false',
                'IdentityService__MistakeApiStrictAuth': 'true', 'IdentityService__MistakeApiResourceAuth': 'true',
                'IdentityService__Authority': config['issuer'], 'IdentityService__Issuer': config['issuer'],
                'IdentityService__Audience': 'STRICT_LOCAL_SHARED_FIXTURE', 'IdentityService__AdminAudience': 'ADMIN'})
    probe = Tokens(config); results = []; host = None
    def sql(db, statement):
        return command(['docker', 'exec', '-i', args.pg_container, 'psql', '-U', args.pg_user, '-d', db, '-At', '-v', 'ON_ERROR_STOP=1'], data=statement.encode()).decode().strip()
    try:
        probe.load()
        admin, subject = probe.token(); ordinary, other_subject = probe.token(admin=False); wrong, wrong_subject = probe.token(app='PROBE_OTHER')
        require(subject == wrong_subject and subject != other_subject, 'REAL_SUBJECTS')
        tampered = admin.split('.'); signature = bytearray(oidc.un64(tampered[2])); signature[0] ^= 1; tampered[2] = oidc.b64(signature); tampered = '.'.join(tampered)
        for iteration in (1, 2):
            db = 'mistake_strict_' + secrets.token_hex(8)
            sql('postgres', 'CREATE DATABASE "' + db + '";')
            bucket = 'strict-' + secrets.token_hex(8)
            bucket_env = {**env, 'Mistake__Local__Oss__BucketName': bucket}
            s3_request(bucket_env, 'PUT', '/' + bucket)
            s3_request(bucket_env, 'PUT', '/' + bucket + '/' + args.object, payload=b'deploy-verify\n')
            proxy = ObjectProxy(env['Mistake__Local__Oss__InternalEndpoint'], bucket, 'strict-oss')
            connection = env['ConnectionStrings__MistakeLocal']; pieces = connection.split(';')
            run_env = {**bucket_env, 'Mistake__Local__Oss__PublicBaseUrl': proxy.url, 'ConnectionStrings__MistakeLocal': ';'.join('Database=' + db if part.lower().startswith('database=') else part for part in pieces),
                       'Mistake__Http__Port': str(available_port())}
            command(['dotnet', args.host_dll, '--upgrade-empty-db'], env=run_env)
            item, practice, log = (str(uuid.uuid4()) for _ in range(3)); upload = 'strict-' + secrets.token_hex(8)
            regions = json.dumps([{'sourceImagePath': args.object}]).replace("'", "''")
            images = json.dumps([args.object]).replace("'", "''")
            sql(db, f"INSERT INTO mistake_item(id,student_id,subject,grade,source_upload_id,source_regions,review_status,root_cause,created_at) VALUES('{item}','strict-student',1,7,'{upload}','{regions}'::jsonb,1,'strict-root',now());"
                    f"INSERT INTO mistake_practice(id,mistake_item_id,student_id,practice_date,image_paths,is_correct) VALUES('{practice}','{item}','strict-student',now(),'{images}',false);"
                    f"INSERT INTO process_log(id,mistake_item_id,student_id,action,details,created_at) VALUES('{log}','{item}','strict-student',1,'strict-seed',now());")
            def state():
                value = sql(db, "SELECT jsonb_build_object('items',(SELECT jsonb_agg(to_jsonb(r) ORDER BY id) FROM mistake_item r),'practices',(SELECT jsonb_agg(to_jsonb(r) ORDER BY id) FROM mistake_practice r),'logs',(SELECT jsonb_agg(to_jsonb(r) ORDER BY id) FROM process_log r),'jobs',(SELECT jsonb_agg(to_jsonb(r) ORDER BY id) FROM reanalyze_job r))::text;")
                return hashlib.sha256(value.encode()).hexdigest()
            host = Host(args.host_dll, evidence / ('run-' + str(iteration)), run_env); host.start('strict')
            http = oidc.client()
            checks = []
            def api(name, path, token, expected, body=None, unchanged=True):
                before = state(), s3_inventory(run_env)
                status, _, payload = oidc.request(http, host.base + path, document=body, headers={'Authorization': 'Bearer ' + token} if token else {}, timeout=20)
                require(status == expected, name + '_STATUS_' + str(status))
                if unchanged: require((state(), s3_inventory(run_env)) == before, name + '_DATABASE_OR_S3_SIDE_EFFECT')
                checks.append({'name': name, 'status': status})
                return json.loads(payload) if payload else None
            listing = '/api/mistakes?subject=0&grade=0&reviewStatus=0&page=1&size=10'
            for name, token in [('ANONYMOUS', None), ('OTHER_AUDIENCE', wrong), ('BAD_SIGNATURE', tampered)]: api(name, listing, token, 401)
            for name, path in [('ADMIN_LIST', listing), ('ADMIN_ITEM', '/api/mistakes/' + item), ('ADMIN_UPLOAD', '/api/mistakes/by-upload/' + upload),
                               ('ADMIN_PRACTICES', '/api/mistakes/' + item + '/practices'), ('ADMIN_LOGS', '/api/mistakes/' + item + '/process-logs')]:
                api(name, path, admin, 200)
            api('ORDINARY_STAFF', '/api/mistakes/pending-reviews?page=1&size=10', ordinary, 403)
            api('ORDINARY_ADMIN', '/api/mistakes/upload', ordinary, 403, {'studentId': 'strict-student', 'imagePaths': []})
            for name, path, body in [('ORDINARY_LIST', listing, None), ('ORDINARY_ITEM', '/api/mistakes/' + item, None),
                                      ('ORDINARY_IMAGE', '/api/mistakes/presigned-url', {'objectPath': args.object, 'expirySeconds': 300})]:
                api(name, path, ordinary, 503, body)
            review = '/api/mistakes/' + item + '/review'
            api('FORGED_REVIEWER', review, admin, 403, {'reviewStatus': 3, 'reviewerId': other_subject})
            rejected = []
            for attempt in (1, 2): rejected.append(api('STUDENT_DISABLED_RETURN_' + str(attempt), review, admin, 503, {'reviewStatus': 3, 'reviewerId': subject, 'returnReason': 'strict-return'}))
            require(rejected[0] == rejected[1] and rejected[0].get('success') is False, 'RETURN_STABLE')
            api('ADMIN_PRACTICE_WRITE', '/api/mistakes/' + item + '/practices', admin, 403, {'studentId': 'strict-student', 'imagePaths': [args.object]})
            api('ADMIN_LOG_WRITE', '/api/mistakes/' + item + '/process-logs', admin, 403, {'studentId': 'strict-student', 'action': 1, 'details': 'denied'})
            def readable():
                response = api('ADMIN_SIGNED_IMAGE', '/api/mistakes/presigned-url', admin, 200, {'objectPath': args.object, 'expirySeconds': 300})
                signed = response['data']['url']; uri = urllib.parse.urlsplit(signed)
                require(signed.startswith(proxy.url + '/'), 'PUBLIC_AUTHORITY')
                status, _, data = oidc.request(http, signed)
                require(status == 200 and data == b'deploy-verify\n', 'PUBLIC_IMAGE_BYTES')
                return hashlib.sha256(data).hexdigest()
            image_hash = readable()
            confirmed = api('ADMIN_CONFIRM', review, admin, 200, {'reviewStatus': 2, 'reviewerId': subject, 'rootCause': 'strict-confirm'}, unchanged=False)
            require(confirmed.get('success') is True and sql(db, f"SELECT review_status FROM mistake_item WHERE id='{item}'") == '2', 'CONFIRM_PERSISTED')
            require(sql(db, 'SELECT count(*) FROM process_log') == '2' and sql(db, 'SELECT count(*) FROM mistake_practice') == '1', 'CONFIRM_ASSOCIATIONS')
            require(readable() == image_hash, 'CONFIRM_OBJECT_UNCHANGED')
            persisted = state(); host.stop(); host.start('safe-restart')
            api('RESTART_ANONYMOUS', listing, None, 401); api('RESTART_OTHER_AUDIENCE', listing, wrong, 401); api('RESTART_ORDINARY', listing, ordinary, 503)
            require(state() == persisted and readable() == image_hash, 'RESTART_STATE')
            host.stop()
            for name, overrides in [('ABSENT_CA', {'SSL_CERT_FILE': system_ca or '/dev/null'}),
                                    ('WRONG_ISSUER_ONLY', {'IdentityService__Issuer': config['issuer'] + '/wrong'}),
                                    ('WRONG_AUTHORITY_ISSUER', {'IdentityService__Authority': config['issuer'] + '/wrong', 'IdentityService__Issuer': config['issuer'] + '/wrong'}),
                                    ('WRONG_ADMIN_AUDIENCE', {'IdentityService__AdminAudience': 'UNREGISTERED_ADMIN'})]:
                host.start(name.lower(), overrides); api(name, listing, admin, 401); api(name + '_ANONYMOUS', listing, None, 401); host.stop()
            # A missing trust key must fail before binding a listener and name the key.
            missing = {**run_env, 'IdentityService__Authority': ''}
            result = subprocess.run(['dotnet', args.host_dll], cwd=host.directory, env=missing, capture_output=True, timeout=20)
            require(result.returncode != 0 and b'IdentityService:Authority' in result.stdout + result.stderr, 'MISSING_AUTHORITY')
            require(state() == persisted and sentinel.count == 0, 'FINAL_ZERO_SIDE_EFFECT')
            results.append({'run': iteration, 'database': db, 'bucket': bucket, 'checks': checks, 'object_sha256': image_hash, 'sentinel_requests': sentinel.count,
                            'strict': True, 'resource_auth': True, 'student': False, 'workers': False, 'safe_restart': True})
            proxy.close(); proxy = None
        report = {'passed': True, 'issuer': config['issuer'], 'admin_audience': 'ADMIN', 'real_rs256_code_s256': True,
                  'caller_ca_only': True, 'unknown_ca_rejected': True, 'runs': results}
        (evidence / 'strict-summary.json').write_text(json.dumps(report, indent=2))
        print('PASS: STRICT_LOCAL_REAL_OIDC (two fresh databases, normal TLS/JWKS, zero rejected side effects)')
    finally:
        if host is not None: host.stop()
        if proxy is not None: proxy.close()
        sentinel.close()


def main():
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=('validate', 'run')); parser.add_argument('--fixture', required=True)
    for name in ('host-dll', 'pg-container', 'pg-user', 'minio-container', 'object', 'evidence'):
        parser.add_argument('--' + name)
    args = parser.parse_args(); config = fixture(args.fixture)
    if args.action == 'validate': print('PASS: STRICT_FIXTURE_INPUT'); return
    for name in ('host_dll', 'pg_container', 'pg_user', 'minio_container', 'object', 'evidence'): require(getattr(args, name), 'ARGUMENT_' + name.upper())
    run(args, config)


if __name__ == '__main__':
    signal.signal(signal.SIGTERM, lambda *_: (_ for _ in ()).throw(Failure('CANCELED')))
    try: main()
    except Exception as error:
        print('FAIL: ' + (str(error) if isinstance(error, Failure) else 'STRICT_LOCAL_PROBE'), file=sys.stderr); sys.exit(1)
