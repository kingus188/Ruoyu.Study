#!/usr/bin/env python3
"""Standalone owned TLS ingress. No business container, issuer or trust-store mutation."""
import argparse
import fcntl
import hashlib
import ipaddress
import json
import os
import pathlib
import re
import signal
import socket
import subprocess
import sys
import time
import uuid

IMAGE = 'nginx@sha256:df221db836e1754089190208cee7eeda94f233197056426eda74a43ab1abeac2'
LABEL = 'ruoyu.oidc-tls.owner'

class Failure(Exception):
    pass

class Cancelled(BaseException):
    pass

class Parser(argparse.ArgumentParser):
    def error(self, message): raise Failure('INPUT')

def command(arguments, *, data=None, phase='COMMAND', optional=False):
    # Child output may contain upstream responses or configuration paths: never relay it.
    process = subprocess.Popen(arguments, stdin=subprocess.PIPE if data is not None else subprocess.DEVNULL,
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    try:
        output, _ = process.communicate(data, timeout=40)
    except BaseException:
        process.terminate()
        try: process.wait(timeout=5)
        except subprocess.TimeoutExpired: process.kill(); process.wait()
        raise
    if process.returncode and not optional: raise Failure(phase)
    return process.returncode, output

def host(value):
    if re.fullmatch(r'[0-9.]+', value):
        try: return str(ipaddress.IPv4Address(value))
        except ValueError: raise Failure('INPUT') from None
    if not re.fullmatch(r'(?=.{1,253}$)[A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?', value): raise Failure('INPUT')
    if any(not re.fullmatch(r'[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?', label) for label in value.split('.')): raise Failure('INPUT')
    return value.lower()

def endpoint(value):
    if value.count(':') != 1: raise Failure('INPUT')
    hostname, number = value.split(':')
    if not number.isdecimal() or not 1 <= int(number) <= 65535: raise Failure('INPUT')
    return host(hostname) + ':' + str(int(number))

def path(value, file=False):
    if any(character in value for character in ',\n\r\x00') or not os.path.isabs(value): raise Failure('INPUT')
    result = pathlib.Path(value)
    if result.is_symlink() or (file and not result.is_file()): raise Failure('INPUT')
    return result.resolve()

def validate_material(args):
    cert, key, ca = [path(value, True) for value in (args.cert, args.key, args.ca)]
    if key.stat().st_mode & 0o077: raise Failure('KEY_PERMISSION')
    command(['openssl','verify','-purpose','sslserver','-CAfile',str(ca),'-untrusted',str(cert),str(cert)], phase='CERT_CHAIN')
    command(['openssl','x509','-in',str(cert),'-checkend','0','-noout'], phase='CERT_VALIDITY')
    option = '-verify_ip' if re.fullmatch('[0-9.]+', args.public_host) else '-verify_hostname'
    command(['openssl','verify','-purpose','sslserver','-CAfile',str(ca),'-untrusted',str(cert),option,args.public_host,str(cert)], phase='CERT_SAN')
    _, extensions = command(['openssl','x509','-in',str(cert),'-noout','-ext','subjectAltName,extendedKeyUsage'], phase='CERT_USAGE')
    if b'TLS Web Server Authentication' not in extensions or b'Subject Alternative Name' not in extensions: raise Failure('CERT_USAGE')
    if option == '-verify_hostname' and b'DNS:' not in extensions: raise Failure('CERT_SAN')
    _, public_pem = command(['openssl','x509','-in',str(cert),'-pubkey','-noout'], phase='CERT_KEY')
    _, certificate_public = command(['openssl','pkey','-pubin','-outform','DER'], data=public_pem, phase='CERT_KEY')
    _, signing_public = command(['openssl','pkey','-in',str(key),'-pubout','-outform','DER'], phase='CERT_KEY')
    if certificate_public != signing_public: raise Failure('CERT_KEY')
    return cert.read_bytes(), key.read_bytes(), ca.read_bytes()

class Deployment:
    def __init__(self, args):
        self.args = args
        self.directory = path(args.deployment_dir)
        if self.directory.exists() and (not self.directory.is_dir() or self.directory.stat().st_mode & 0o777 != 0o700): raise Failure('DIRECTORY_PERMISSION')
        self.owner = hashlib.sha256(str(self.directory).encode()).hexdigest()[:24]
        self.name = 'ruoyu-oidc-tls-' + self.owner[:12]
        self.docker = ['sudo','-n','docker'] if args.docker_sudo else ['docker']
        self.state = {'active':None,'previous':None}
        self.lock = None

    def inspect(self, identifier):
        if not re.fullmatch(r'[A-Za-z0-9_.-]+', identifier): raise Failure('OWNERSHIP')
        result, output = command(self.docker + ['inspect',identifier], optional=True, phase='INSPECT')
        if result: return None
        try: return json.loads(output)[0]
        except (ValueError, IndexError, TypeError): raise Failure('INSPECT') from None

    def owned(self, identifier):
        info = self.inspect(identifier)
        if info and info['Config'].get('Labels',{}).get(LABEL) != self.owner: raise Failure('OWNERSHIP')
        return info

    def acquire(self):
        if not self.directory.exists(): self.directory.mkdir(mode=0o700, parents=True)
        marker = self.directory/'owner'
        if marker.exists():
            if marker.is_symlink() or marker.read_text() != self.owner: raise Failure('OWNERSHIP')
        else:
            if any(self.directory.iterdir()): raise Failure('OWNERSHIP')
            marker.write_text(self.owner); marker.chmod(0o600)
        lock = self.directory/'lock'
        if lock.is_symlink(): raise Failure('OWNERSHIP')
        self.lock = os.fdopen(os.open(lock, os.O_WRONLY | os.O_CREAT, 0o600),'w')
        fcntl.flock(self.lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        state_path = self.directory/'state.json'
        if state_path.exists():
            if state_path.is_symlink(): raise Failure('OWNERSHIP')
            self.state = json.loads(state_path.read_text())
        self.owned(self.name)
        for record in self.state.values():
            if record: self.owned(record['id'])

    def save(self):
        temporary=self.directory/'state.next'
        if temporary.is_symlink(): raise Failure('OWNERSHIP')
        descriptor=os.open(temporary,os.O_WRONLY | os.O_CREAT | os.O_TRUNC,0o600)
        with os.fdopen(descriptor,'w') as stream: json.dump(self.state,stream); stream.flush(); os.fsync(stream.fileno())
        os.replace(temporary,self.directory/'state.json')

    def remove(self, record):
        if record and self.owned(record['id']): command(self.docker+['rm','-f',record['id']],phase='REMOVE')

    def health(self, record):
        for attempt in range(30):
            healthy=True
            for port, route in zip(record['ports'], ['/health/live','/health']):
                result,_=command(['curl','--noproxy','*','--silent','--fail','--max-time','2','--cacert',record['generation']+'/ca.crt',
                                  '--resolve',f'{record["host"]}:{port}:127.0.0.1',f'https://{record["host"]}:{port}{route}'],optional=True,phase='HEALTH')
                healthy=healthy and result==0
            if healthy: return
            time.sleep(.1)
        raise Failure('HEALTH')

    def free_ports(self, ports, current):
        owned_ports=set(current['ports']) if current and self.owned(current['id']) and self.owned(current['id'])['State']['Running'] else set()
        for port in ports:
            if port in owned_ports: continue
            try:
                with socket.socket() as listener: listener.bind(('0.0.0.0',port))
            except OSError: raise Failure('PORT') from None

    def start(self, materials):
        template=pathlib.Path(__file__).resolve().parent.parent/'nginx/oidc-tls.conf.template'
        config=template.read_text()
        if self.args.callback_upstream is None:
            config=re.sub(r'    # BEGIN CALLBACK\n.*?    # END CALLBACK\n', '', config, flags=re.DOTALL)
        else:
            config=config.replace('@CALLBACK_UPSTREAM@',self.args.callback_upstream)
        config=config.replace('@PUBLIC_HOST@',self.args.public_host).replace('@IDENTITY_UPSTREAM@',self.args.identity_upstream)
        ports=[self.args.identity_port]
        if self.args.callback_port is not None:
            ports.append(self.args.callback_port)
        bindings=[arg for port, target in zip(ports, [443,444]) for arg in ('-p',f'{port}:{target}')]
        # No private-key-derived fingerprint is published in labels or logs.
        fingerprint=hashlib.sha256(config.encode()+materials[0]+materials[2]+self.args.image.encode()+str([ports,self.args.network,self.args.ip]).encode()).hexdigest()
        old=self.state['active'];previous=self.state['previous']
        if old and self.owned(old['id']) and self.owned(old['id'])['State']['Running'] and old['fingerprint']==fingerprint:
            self.health(old); print('PASS: UNCHANGED'); return
        if self.owned(self.name) and (not old or self.owned(self.name)['Id'] != old['id']): raise Failure('OWNERSHIP')
        self.free_ports(ports,old)
        generation=self.directory/('generation-'+uuid.uuid4().hex);generation.mkdir(mode=0o700)
        for filename,content in zip(['server.crt','server.key','ca.crt'],materials):
            descriptor=os.open(generation/filename,os.O_WRONLY | os.O_CREAT | os.O_EXCL,0o600)
            with os.fdopen(descriptor,'wb') as stream: stream.write(content)
        (generation/'nginx.conf').write_text(config);(generation/'nginx.conf').chmod(0o600)
        mounts=[]
        for filename,target in [('nginx.conf','/etc/nginx/nginx.conf'),('server.crt','/run/tls/server.crt'),('server.key','/run/tls/server.key')]:
            mounts += ['--mount',f'type=bind,source={generation/filename},target={target},readonly']
        base=['--label',LABEL+'='+self.owner,'--read-only','--tmpfs','/var/cache/nginx','--tmpfs','/var/run','--security-opt','no-new-privileges']+mounts
        if self.args.network: base += ['--network',self.args.network]
        validation=self.name+'-validate-'+uuid.uuid4().hex[:12]
        candidate=None;old_renamed=False;old_stopped=False
        try:
            command(self.docker+['run','--rm','--name',validation]+base+['--entrypoint','nginx',self.args.image,'-t'],phase='CONFIG')
            if old and self.owned(old['id']):
                old_stopped=True
                command(self.docker+['stop','--time','10',old['id']],phase='SWITCH')
                command(self.docker+['rename',old['id'],self.name+'-previous-'+uuid.uuid4().hex[:12]],phase='SWITCH');old_renamed=True
            address=['--ip',self.args.ip] if self.args.ip else []
            command(self.docker+['run','-d','--name',self.name]+base+address+['--restart','unless-stopped']+bindings+['--entrypoint','nginx',self.args.image,'-g','daemon off;'],phase='START')
            info=self.owned(self.name)
            if not info: raise Failure('START')
            candidate={'id':info['Id'],'generation':str(generation),'host':self.args.public_host,'ports':ports,'fingerprint':fingerprint}
            self.health(candidate)
            self.state={'active':candidate,'previous':old};self.save()
        except BaseException:
            # SIGTERM restores the old instance too; disable further TERM/INT while reconciling it.
            signal.signal(signal.SIGTERM,signal.SIG_IGN);signal.signal(signal.SIGINT,signal.SIG_IGN)
            created=self.owned(self.name)
            if created and (not old or created['Id'] != old['id']): self.remove({'id':created['Id']})
            if old_renamed: command(self.docker+['rename',old['id'],self.name],phase='RESTORE')
            if old_stopped:
                command(self.docker+['start',old['id']],phase='RESTORE');self.health(old)
            self.state={'active':old,'previous':previous};self.save()
            raise
        finally:
            temporary=self.owned(validation)
            if temporary: self.remove({'id':temporary['Id']})
        if previous and (not old or previous['id'] != old['id']): self.remove(previous)
        print('PASS: STARTED')

    def rollback(self):
        old=self.state['previous'];active=self.state['active']
        if not old or not self.owned(old['id']): raise Failure('NO_PREVIOUS')
        active_renamed=False;old_renamed=False;active_stopped=False
        try:
            if active and self.owned(active['id']):
                active_stopped=True
                command(self.docker+['stop','--time','10',active['id']],phase='ROLLBACK')
                command(self.docker+['rename',active['id'],self.name+'-rollback-'+uuid.uuid4().hex[:12]],phase='ROLLBACK');active_renamed=True
            command(self.docker+['rename',old['id'],self.name],phase='ROLLBACK');old_renamed=True
            command(self.docker+['start',old['id']],phase='ROLLBACK');self.health(old)
            self.state={'active':old,'previous':active};self.save()
        except BaseException:
            signal.signal(signal.SIGTERM,signal.SIG_IGN);signal.signal(signal.SIGINT,signal.SIG_IGN)
            if old_renamed:
                command(self.docker+['stop',old['id']],phase='RESTORE')
                command(self.docker+['rename',old['id'],self.name+'-previous-'+uuid.uuid4().hex[:12]],phase='RESTORE')
            if active_renamed: command(self.docker+['rename',active['id'],self.name],phase='RESTORE')
            if active_stopped:
                command(self.docker+['start',active['id']],phase='RESTORE');self.health(active)
            self.state={'active':active,'previous':old};self.save();raise
        print('PASS: ROLLED_BACK')

    def stop(self):
        for record in self.state.values(): self.remove(record)
        self.state={'active':None,'previous':None};self.save();print('PASS: STOPPED')

def main():
    parser=Parser(description=__doc__)
    parser.add_argument('action',choices=['start','rollback','stop'])
    parser.add_argument('--deployment-dir',required=True)
    parser.add_argument('--docker-sudo',action='store_true')
    parser.add_argument('--cert');parser.add_argument('--key');parser.add_argument('--ca')
    parser.add_argument('--public-host',default='192.168.55.10')
    parser.add_argument('--identity-upstream',default='192.168.55.10:5002')
    parser.add_argument('--identity-port',type=int,default=15443)
    parser.add_argument('--callback-upstream',help='Optional OIDC probe upstream, with GET /health')
    parser.add_argument('--callback-port',type=int,help='Public TLS port for the optional callback upstream')
    parser.add_argument('--image',default=IMAGE)
    parser.add_argument('--network',help='Existing task-owned Docker network; default bridge when omitted')
    parser.add_argument('--ip',help='Dedicated IPv4 address within that network')
    args=parser.parse_args()
    if not re.fullmatch(r'nginx@sha256:[a-f0-9]{64}',args.image): raise Failure('IMAGE')
    args.public_host=host(args.public_host);args.identity_upstream=endpoint(args.identity_upstream)
    if args.network and not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,62}',args.network): raise Failure('NETWORK')
    if args.ip:
        if not args.network: raise Failure('NETWORK')
        try: args.ip=str(ipaddress.IPv4Address(args.ip))
        except ValueError: raise Failure('NETWORK') from None
    if not 1024<=args.identity_port<=65535: raise Failure('PORT')
    if (args.callback_port is None) != (args.callback_upstream is None): raise Failure('INPUT')
    if args.callback_port is not None:
        if not 1024<=args.callback_port<=65535 or args.identity_port==args.callback_port: raise Failure('PORT')
        args.callback_upstream=endpoint(args.callback_upstream)
    materials=None
    if args.action=='start':
        if not all([args.cert,args.key,args.ca]): raise Failure('INPUT')
        materials=validate_material(args)
    deployment=Deployment(args);deployment.acquire()
    if args.action=='start': deployment.start(materials)
    elif args.action=='rollback': deployment.rollback()
    else: deployment.stop()

if __name__=='__main__':
    def cancel(_signal,_frame): raise Cancelled()
    signal.signal(signal.SIGTERM,cancel);signal.signal(signal.SIGINT,cancel)
    try: main()
    except Cancelled: print('FAIL: CANCELLED',file=sys.stderr);sys.exit(130)
    except (Failure,OSError,ValueError,KeyError,TypeError,subprocess.TimeoutExpired) as error: print('FAIL: '+(str(error) if isinstance(error,Failure) else 'STATE'),file=sys.stderr);sys.exit(1)
