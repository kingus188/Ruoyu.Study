#!/usr/bin/env python3
"""Owned Production SignaCore/PG15 installation. Never changes the shared issuer."""
import argparse
import datetime
import fcntl
import hashlib
import ipaddress
import json
import os
import pathlib
import re
import secrets
import signal
import socket
import subprocess
import sys
import time
import urllib.error

from isolated_oidc_probe import client, request, require
from oidc_tls_proxy import Failure, Cancelled, command, path, host, validate_material

SIGNACORE='ghcr.io/philfanzhou/signacore@sha256:b3e9403b4c00f2379f35fd0bc182ec3001817ce326898addbe1ac3ca69631c58'
POSTGRES='postgres@sha256:b829a702021452451951dbfb2def91e920f9182cf63ba8e74642e388ad35aef2'
PYTHON='python@sha256:90744cff8f32887f075c47d747a173ff333e9e98801667af93c357fa9f5e28ff'
LABEL='ruoyu.oidc-provider.owner'
HERE=pathlib.Path(__file__).resolve().parent


def private_write(target, content):
    if target.is_symlink(): raise Failure('OWNERSHIP')
    descriptor=os.open(target,os.O_WRONLY|os.O_CREAT|os.O_TRUNC,0o600)
    with os.fdopen(descriptor,'w') as stream:
        json.dump(content,stream);stream.flush();os.fsync(stream.fileno())
    target.chmod(0o600)


class Provider:
    def __init__(self,args):
        self.args=args;self.directory=path(args.deployment_dir)
        self.owner=hashlib.sha256(str(self.directory).encode()).hexdigest()[:24]
        self.prefix='ruoyu-oidc-'+self.owner[:12]
        self.names={kind:self.prefix+'-'+kind for kind in ('pg','identity','callback','network')}
        self.docker=['sudo','-n','docker'] if args.docker_sudo else ['docker']
        self.state={'resources':{},'phase':'empty'};self.secrets=None;self.lock=None
        self.base='http://127.0.0.1:'+str(args.backend_port);self.http=client()
        self.headers={'X-ServiceMantle-Request':'1'}

    def inspect(self,name,network=False):
        code,output=command(self.docker+(['network','inspect',name] if network else ['inspect',name]),optional=True)
        if code:return None
        value=json.loads(output)[0]
        labels=value.get('Labels',{}) if network else value['Config'].get('Labels',{})
        if (labels or {}).get(LABEL)!=self.owner:raise Failure('OWNERSHIP')
        known=self.state['resources'].get('network' if network else name)
        if known and known!=value['Id']:raise Failure('RESOURCE_ID')
        return value

    def save(self):
        private_write(self.directory/'state.next',self.state)
        os.replace(self.directory/'state.next',self.directory/'state.json')

    def acquire(self):
        if not self.directory.exists():self.directory.mkdir(mode=0o700,parents=True)
        if self.directory.is_symlink() or self.directory.stat().st_mode&0o777!=0o700:raise Failure('DIRECTORY_PERMISSION')
        marker=self.directory/'owner'
        if marker.exists():
            if marker.is_symlink() or marker.stat().st_mode&0o077 or marker.read_text()!=self.owner:raise Failure('OWNERSHIP')
        else:
            if any(self.directory.iterdir()):raise Failure('OWNERSHIP')
            marker.write_text(self.owner);marker.chmod(0o600)
        lock=self.directory/'lock'
        if lock.is_symlink():raise Failure('OWNERSHIP')
        self.lock=os.fdopen(os.open(lock,os.O_CREAT|os.O_WRONLY,0o600),'w')
        try:fcntl.flock(self.lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
        except BlockingIOError:raise Failure('LOCKED') from None
        state=self.directory/'state.json'
        if state.exists():
            if state.is_symlink() or state.stat().st_mode&0o077:raise Failure('STATE_PERMISSION')
            self.state=json.loads(state.read_text())
        for kind,name in self.names.items():self.inspect(name,kind=='network')
        secret=self.directory/'secrets.json'
        if secret.exists():
            if secret.is_symlink() or secret.stat().st_mode&0o077:raise Failure('SECRET_PERMISSION')
            self.secrets=json.loads(secret.read_text())

    def free_ports(self):
        existing=self.inspect(self.names['identity'])
        own={self.args.backend_port} if existing and existing['State']['Running'] else set()
        tls=self.directory/'tls'/'state.json'
        if tls.exists():
            active=json.loads(tls.read_text()).get('active')
            if active:
                code,content=command(self.docker+['inspect',active['id']],optional=True)
                if not code and json.loads(content)[0]['State']['Running']:own.update(active['ports'])
        for port in (self.args.backend_port,self.args.identity_port,self.args.callback_port):
            if port in own:continue
            try:
                with socket.socket() as sock:
                    sock.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1)
                    sock.bind(('0.0.0.0',port))
            except OSError:raise Failure('PORT') from None

    def runtime(self,materials):
        fingerprint=hashlib.sha256(json.dumps({'host':self.args.public_host,'ports':[self.args.backend_port,self.args.identity_port,self.args.callback_port],
               'images':[SIGNACORE,POSTGRES,PYTHON],'cert':hashlib.sha256(materials[0]+materials[2]).hexdigest(),
               'probe':hashlib.sha256((HERE/'isolated_oidc_probe.py').read_bytes()).hexdigest()},sort_keys=True).encode()).hexdigest()
        if self.state.get('fingerprint') and self.state['fingerprint']!=fingerprint:raise Failure('CONFIG_MISMATCH')
        self.free_ports()
        if self.secrets is None:
            self.secrets={'database_password':secrets.token_urlsafe(36),'admin':{'username':'isolated-admin','password':'Aa9!'+secrets.token_urlsafe(32)},
                          'ordinary':{'username':'isolated-user','password':'Aa9!'+secrets.token_urlsafe(32)},
                          'apps':{app:secrets.token_urlsafe(36) for app in ('ADMIN','PROBE_OTHER')},'control':secrets.token_urlsafe(36)}
            private_write(self.directory/'secrets.json',self.secrets)
        for name in ('config','data','pgdata','inputs','callback'):
            target=self.directory/name
            if target.is_symlink():raise Failure('OWNERSHIP')
            target.mkdir(mode=0o700,exist_ok=True)
            # PostgreSQL's entrypoint owns its data dir; every other path stays operator-owned.
            if target.stat().st_mode&0o777!=0o700:raise Failure('DIRECTORY_PERMISSION')
        for filename,content in zip(('server.crt','server.key','ca.crt'),materials):
            target=self.directory/'inputs'/filename
            if target.exists() and target.read_bytes()!=content:raise Failure('CONFIG_MISMATCH')
            if not target.exists():target.write_bytes(content);target.chmod(0o600)
        network=self.inspect(self.names['network'],True)
        if not network:
            command(self.docker+['network','create','--label',LABEL+'='+self.owner,self.names['network']],phase='NETWORK')
            network=self.inspect(self.names['network'],True)
        self.state['resources']['network']=network['Id']
        subnet=ipaddress.ip_network(network['IPAM']['Config'][0]['Subnet']);gateway=ipaddress.ip_address(network['IPAM']['Config'][0]['Gateway'])
        proxy_ip=str(gateway+100)
        if ipaddress.ip_address(proxy_ip) not in subnet:raise Failure('NETWORK_SIZE')
        for entry in network.get('Containers',{}).values():
            if entry['IPv4Address'].split('/')[0]==proxy_ip and not entry['Name'].startswith('ruoyu-oidc-tls-'):raise Failure('NETWORK_ADDRESS')
        self.state.update({'fingerprint':fingerprint,'proxy_ip':proxy_ip,'issuer':f'https://{self.args.public_host}:{self.args.identity_port}',
                           'callback_origin':f'https://{self.args.public_host}:{self.args.callback_port}'})
        self.save()
        env=self.directory/'postgres.env'
        if not env.exists():
            env.write_text('POSTGRES_USER=isolated_oidc\nPOSTGRES_DB=isolated_oidc\nPOSTGRES_PASSWORD='+self.secrets['database_password']+'\n');env.chmod(0o600)
        seed={'Apps':[{'AppId':app,'AppName':app,'AppSecret':secret,'CallbackUrl':'','Oidc':{
            'ClientType':'Confidential','AudienceMode':'PerApplication','AllowAuthorizationCode':True,'AllowedScopes':['openid','profile'],
            'AllowRefreshToken':False,'RedirectUris':[self.state['callback_origin']+'/api/auth/oidc/callback'],
            'PostLogoutRedirectUris':[self.state['callback_origin']+'/api/auth/oidc/logout-callback']}} for app,secret in self.secrets['apps'].items()]}
        seed_path=self.directory/'data'/'bootstrap-apps.json'
        if seed_path.exists() and json.loads(seed_path.read_text())!=seed:raise Failure('REGISTRATION_INPUT_MISMATCH')
        if not seed_path.exists():private_write(seed_path,seed)
        callback_config={**self.secrets,'issuer':self.state['issuer'],'callback':self.state['callback_origin']+'/api/auth/oidc/callback','ca':'/private/ca.crt',
                         'routes':{f'{self.args.public_host}:{self.args.identity_port}':[proxy_ip,443],f'{self.args.public_host}:{self.args.callback_port}':[proxy_ip,444]}}
        private_write(self.directory/'callback'/'config.json',callback_config)
        ca_target=self.directory/'callback'/'ca.crt';ca_target.write_bytes(materials[2]);ca_target.chmod(0o600)
        self.container('pg',POSTGRES,['--env-file',str(env),'--mount',f'type=bind,source={self.directory/"pgdata"},target=/var/lib/postgresql/data'])
        for _ in range(90):
            code,_=command(self.docker+['exec',self.names['pg'],'pg_isready','-U','isolated_oidc','-d','isolated_oidc'],optional=True)
            if code==0:break
            time.sleep(.3)
        else:raise Failure('POSTGRES_READY')
        self.container('identity',SIGNACORE,['--user',str(os.getuid()),'-e','ASPNETCORE_ENVIRONMENT=Production','-e','ASPNETCORE_URLS=http://+:5002',
            '-p',f'127.0.0.1:{self.args.backend_port}:5002','--mount',f'type=bind,source={self.directory/"config"},target=/app/config',
            '--mount',f'type=bind,source={self.directory/"data"},target=/app/data'])
        self.container('callback',PYTHON,['--user',str(os.getuid()),'--read-only','--tmpfs','/tmp','--mount',f'type=bind,source={self.directory/"callback"},target=/private,readonly',
              '--mount',f'type=bind,source={HERE/"isolated_oidc_probe.py"},target=/probe.py,readonly'],
              ['python','-B','/probe.py','serve','--config','/private/config.json'])

    def container(self,kind,image,options,arguments=None):
        name=self.names[kind];info=self.inspect(name)
        if info:
            if info['Config']['Image']!=image:raise Failure('IMAGE_MISMATCH')
            if not info['State']['Running']:command(self.docker+['start',info['Id']],phase='START')
        else:
            command(self.docker+['run','-d','--name',name,'--label',LABEL+'='+self.owner,'--network',self.names['network'],
                '--restart','unless-stopped','--log-driver','local','--log-opt','max-size=8m','--security-opt','no-new-privileges']+options+[image]+(arguments or []),phase='START')
            info=self.inspect(name)
        self.state['resources'][name]=info['Id'];self.save()

    def api(self,route,document=None,extra=None):
        status,headers,body=request(self.http,self.base+route,document=document,headers={**self.headers,**(extra or {})})
        return status,headers,json.loads(body) if body else None

    def wait(self,predicate,phase):
        for _ in range(160):
            try:
                result=predicate()
                if result:return result
            except (urllib.error.URLError,OSError,ValueError):pass
            time.sleep(.3)
        raise Failure(phase)

    def installation(self):
        def phase():
            code,_,value=self.api('/management/v1/status')
            if code==200 and value.get('phase')=='bootstrap_configuration':return value
            code,_,value=self.api('/management/v1/setup')
            if code==200 and value.get('status') in ('pending','completed'):return {'phase':value['status']}
            return None
        def setup_status():
            code,_,value=self.api('/management/v1/setup')
            return value if code==200 and value.get('status') in ('pending','completed') else None
        status=self.wait(phase,'INSTALLATION_STATUS')
        if status['phase']=='bootstrap_configuration':
            _,logs=command(self.docker+['logs',self.names['identity']],phase='BOOTSTRAP_LOG')
            matches=re.findall(rb'one-time bootstrap credential:\s*\n([^\r\n]+)',logs)
            if not matches:raise Failure('BOOTSTRAP_CREDENTIAL')
            connection=f'Host={self.names["pg"]};Port=5432;Database=isolated_oidc;Username=isolated_oidc;Password={self.secrets["database_password"]}'
            # A lost successful response is reconciled by a fresh phase, never by rewriting config.
            try:
                code,_,_=self.api('/management/v1/bootstrap',{'database':{'provider':'PostgreSQL','serverVersion':'15','connectionString':connection}},
                                  {'X-ServiceMantle-Bootstrap-Credential':matches[-1].decode().strip()})
                if code!=201:raise Failure('BOOTSTRAP_REJECTED')
            except (urllib.error.URLError,OSError):pass
            self.state['phase']='bootstrap-submitted';self.save()
            self.wait(lambda: (value if (value:=phase()) and value['phase']!='bootstrap_configuration' else None),'BOOTSTRAP_RESTART')
        setup=self.wait(setup_status,'SETUP_STATUS')
        if setup['status']=='pending':
            # Reject wrong setup input first: pending is not readiness, and code is not consumed.
            code,_,_=self.api('/management/v1/setup',{'code':'invalid-probe-code','input':{}})
            if code not in (400,401):raise Failure('SETUP_NEGATIVE')
            _,logs=command(self.docker+['logs',self.names['identity']],phase='SETUP_LOG')
            matches=re.findall(rb'Open /setup in a browser and enter the one-time setup code:\s*\n\s*([^\s]+)',logs)
            if not matches:raise Failure('SETUP_CODE_UNAVAILABLE')
            try:
                code,_,_=self.api('/management/v1/setup',{'code':matches[-1].decode(),'input':{
                    'publicBaseUrl':self.state['issuer'],'allowNonHttpsIssuer':False,'jwtAudience':'Isolated.SignaCore.Services',**self.secrets['admin']}})
                if code!=204:raise Failure('SETUP_REJECTED')
            except (urllib.error.URLError,OSError):pass
            self.state['phase']='setup-submitted';self.save()
        self.wait(lambda:(value:=setup_status()) and value['status']=='completed','SETUP_COMPLETED')
        self.wait(lambda:self.api('/health/ready')[0]==200,'SIGNING_KEY_READY')
        # Completed cannot be reset, even with a syntactically invalid body.
        def completed_rejection():
            code,_,_=self.api('/management/v1/setup',{'code':'invalid-probe-code','input':{}})
            if code==503:return False  # Completed is visible before the setup host exits.
            if code!=409:raise Failure('SETUP_REOPENED')
            return True
        if not self.state.get('completed_rejection_verified'):
            self.wait(completed_rejection,'NORMAL_HOST_RESTART')
            self.state['completed_rejection_verified']=True
        self.state['phase']='completed';self.save()

    def configure(self):
        def management_login():
            code,_,value=self.api('/api/admin/session/bearer/login',self.secrets['admin'])
            if code==503:return None
            if code!=200 or value.get('tokenType')!='Bearer':raise Failure('MANAGEMENT_LOGIN_'+str(code))
            return value
        login=self.wait(management_login,'NORMAL_MANAGEMENT_READY')
        bearer={'Authorization':'Bearer '+login['accessToken']}
        code,headers,settings=self.api('/management/v1/settings',extra=bearer)
        if code!=200:raise Failure('SETTINGS_READ')
        values={entry['key']:entry.get('value') for entry in settings['values']}
        proxy=json.dumps([self.state['proxy_ip']],separators=(',',':'))
        if values.get('reverse_proxy.known_proxies')!=proxy:
            code,_,_=self.api('/management/v1/settings',{'expectedVersion':settings['version'],'changes':[{'key':'reverse_proxy.known_proxies','value':proxy}]},bearer)
            if code not in (200,204):raise Failure('SETTINGS_WRITE')
            command(self.docker+['restart',self.names['identity']],phase='CONFIG_RESTART')
            self.wait(lambda:self.api('/health/ready')[0]==200,'CONFIG_READY')
            code,_,login=self.api('/api/admin/session/bearer/login',self.secrets['admin'])
            if code!=200:raise Failure('MANAGEMENT_RELOGIN')
            bearer={'Authorization':'Bearer '+login['accessToken']}
        code,headers,settings=self.api('/management/v1/settings',extra=bearer)
        values={entry['key']:entry.get('value') for entry in settings['values']}
        if code!=200 or str(settings['version'])!=headers.get('X-SignaCore-Running-Configuration-Version'):raise Failure('CONFIG_VERSION')
        if values.get('reverse_proxy.known_proxies')!=proxy:raise Failure('KNOWN_PROXY')
        code,_,apps=self.api('/api/admin/apps',extra=bearer)
        if code!=200:raise Failure('APPS_READ')
        for app_id in self.secrets['apps']:
            matches=[app for app in apps if app['appId']==app_id]
            if len(matches)!=1:raise Failure('REGISTRATION_COUNT')
            app=matches[0]
            expected={'isActive':True,'callbackUrl':'','audience':app_id,'audienceMode':'PerApplication','clientType':'Confidential',
                      'allowAuthorizationCode':True,'allowRefreshToken':False,'allowedScopes':['openid','profile'],
                      'redirectUris':[self.state['callback_origin']+'/api/auth/oidc/callback'],
                      'postLogoutRedirectUris':[self.state['callback_origin']+'/api/auth/oidc/logout-callback']}
            if any(app.get(key)!=value for key,value in expected.items()):raise Failure('REGISTRATION_MISMATCH')
            code,_,policy=self.api('/api/admin/apps/'+app_id+'/oidc',extra=bearer)
            if code!=200 or any(policy.get(key)!=expected[key] for key in ('clientType','audienceMode','allowAuthorizationCode','allowRefreshToken','allowedScopes')):raise Failure('OIDC_POLICY')
            for key in ('redirectUris','postLogoutRedirectUris'):
                if [entry['uri'] for entry in policy[key]]!=expected[key]:raise Failure('OIDC_URIS')
        query='/api/admin/users?'+__import__('urllib.parse',fromlist=['urlencode']).urlencode({'username':self.secrets['ordinary']['username'],'page':1,'pageSize':100})
        code,_,users=self.api(query,extra=bearer)
        if code!=200:raise Failure('USERS_READ')
        matches=[user for user in users['items'] if user['username']==self.secrets['ordinary']['username']]
        if not matches:
            if self.api('/api/admin/users',self.secrets['ordinary'],bearer)[0] not in (200,201):raise Failure('ORDINARY_CREATE')
        elif len(matches)!=1:raise Failure('ORDINARY_COUNT')
        self.state['configuration_version']=settings['version'];self.save()

    def tls(self,action='start'):
        args=[sys.executable,str(HERE/'oidc_tls_proxy.py'),action,'--deployment-dir',str(self.directory/'tls')]
        if self.args.docker_sudo:args+=['--docker-sudo']
        if action=='start':
            args+=['--cert',str(self.directory/'inputs'/'server.crt'),'--key',str(self.directory/'inputs'/'server.key'),'--ca',str(self.directory/'inputs'/'ca.crt'),
                   '--public-host',self.args.public_host,'--identity-port',str(self.args.identity_port),'--callback-port',str(self.args.callback_port),
                   '--identity-upstream',self.names['identity']+':5002','--callback-upstream',self.names['callback']+':8080',
                   '--network',self.names['network'],'--ip',self.state['proxy_ip']]
        command(args,phase='TLS')

    def stop(self):
        if (self.directory/'tls'/'owner').exists():self.tls('stop')
        for kind in ('callback','identity','pg'):
            info=self.inspect(self.names[kind])
            if info and info['State']['Running']:command(self.docker+['stop','--time','10',info['Id']],phase='STOP')
        self.state['phase']='stopped';self.save()

    def start(self,materials):
        originally_running=[kind for kind in ('pg','identity','callback') if (info:=self.inspect(self.names[kind])) and info['State']['Running']]
        try:
            self.runtime(materials);self.installation();self.configure();self.tls()
            probe=self.probe()
            previous=self.state.get('protocol')
            if previous and any(previous[key]!=probe[key] for key in ('admin_subject_sha256','jwks_sha256')):raise Failure('PERSISTENCE')
            self.state['protocol']=probe;self.state['phase']='ready';self.state['verified_at_utc']=datetime.datetime.now(datetime.timezone.utc).isoformat();self.save()
            print('PASS: READY')
        except BaseException:
            signal.signal(signal.SIGTERM,signal.SIG_IGN);signal.signal(signal.SIGINT,signal.SIG_IGN)
            if not originally_running:self.stop()
            else:
                for kind in ('callback','identity','pg'):
                    info=self.inspect(self.names[kind])
                    if info and kind not in originally_running and info['State']['Running']:command(self.docker+['stop',info['Id']],phase='RESTORE')
                self.state['phase']='failed-retained';self.save()
            raise

    def probe(self):
        process=subprocess.Popen(self.docker+['exec',self.names['callback'],'python','-B','/probe.py','run','--config','/private/config.json'],
                                 stdout=subprocess.PIPE,stderr=subprocess.PIPE)
        try:body,error=process.communicate(timeout=130)
        except BaseException:
            process.terminate()
            try:process.wait(timeout=5)
            except subprocess.TimeoutExpired:process.kill();process.wait()
            raise
        if process.returncode:
            phases=re.findall(rb'^FAIL: ([A-Z_0-9]+)$',error,re.MULTILINE)
            raise Failure('PROTOCOL_'+(phases[-1].decode() if phases else 'RUNTIME'))
        evidence=json.loads(body)
        if not evidence.get('passed'):raise Failure('PROTOCOL')
        return evidence


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action',choices=['start','stop','probe']);parser.add_argument('--deployment-dir',required=True)
    parser.add_argument('--docker-sudo',action='store_true');parser.add_argument('--cert');parser.add_argument('--key');parser.add_argument('--ca')
    parser.add_argument('--public-host',default='192.168.55.10');parser.add_argument('--backend-port',type=int,default=25002)
    parser.add_argument('--identity-port',type=int,default=25443);parser.add_argument('--callback-port',type=int,default=25444)
    args=parser.parse_args();args.public_host=host(args.public_host)
    ports=(args.backend_port,args.identity_port,args.callback_port)
    if len(set(ports))!=3 or any(not 1024<=number<=65535 for number in ports):raise Failure('PORT')
    materials=None
    if args.action=='start':
        if not all((args.cert,args.key,args.ca)):raise Failure('INPUT')
        materials=validate_material(args)
    owner=Provider(args);owner.acquire()
    if args.action=='start':owner.start(materials)
    elif args.action=='stop':owner.stop();print('PASS: STOPPED_DATA_RETAINED')
    else:print(json.dumps(owner.probe(),sort_keys=True))


if __name__=='__main__':
    os.umask(0o077)
    def cancel(_signal,_frame):raise Cancelled()
    signal.signal(signal.SIGTERM,cancel);signal.signal(signal.SIGINT,cancel)
    try:main()
    except Cancelled:print('FAIL: CANCELLED',file=sys.stderr);sys.exit(130)
    except Exception as error:
        print('FAIL: '+(str(error) if isinstance(error,Failure) else 'STATE'),file=sys.stderr);sys.exit(1)
