#!/usr/bin/env python3
"""Real provider probe and bounded callback receiver; emits no credentials or tokens."""
import argparse
import base64
import concurrent.futures
import hashlib
import html.parser
import http.cookiejar
import http.client
import http.server
import json
import pathlib
import secrets
import signal
import socket
import ssl
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request


class Failure(Exception):
    pass


def require(value, phase):
    if not value: raise Failure(phase)


def b64(value):
    return base64.urlsafe_b64encode(value).rstrip(b'=').decode()


def un64(value):
    return base64.urlsafe_b64decode(value + '=' * (-len(value) % 4))


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args): return None


def client(ca=None, cookies=None, routes=None):
    context=ssl.create_default_context(cafile=ca)
    class Connection(http.client.HTTPSConnection):
        def connect(self):
            destination=(routes or {}).get(f'{self.host}:{self.port}')
            if destination is None:return super().connect()
            # Only the TCP destination changes. Public URL/Host/SNI and normal CA+SAN checks stay.
            sock=socket.create_connection(tuple(destination),self.timeout,self.source_address)
            try:self.sock=self._context.wrap_socket(sock,server_hostname=self.host)
            except BaseException:sock.close();raise
    class Handler(urllib.request.HTTPSHandler):
        def https_open(self, req):
            return self.do_open(Connection,req,context=self._context)
    handlers=[urllib.request.ProxyHandler({}),Handler(context=context),NoRedirect()]
    if cookies is not None: handlers.append(urllib.request.HTTPCookieProcessor(cookies))
    return urllib.request.build_opener(*handlers)


def request(opener, url, *, form=None, document=None, headers=None, timeout=15):
    headers=dict(headers or {})
    data=None
    if form is not None:
        data=urllib.parse.urlencode(form).encode();headers['Content-Type']='application/x-www-form-urlencoded'
    if document is not None:
        data=json.dumps(document).encode();headers['Content-Type']='application/json'
    try:
        response=opener.open(urllib.request.Request(url,data=data,headers=headers),timeout=timeout)
    except urllib.error.HTTPError as error: response=error
    with response:
        return response.status,response.headers,response.read()


class Inputs(html.parser.HTMLParser):
    def __init__(self): super().__init__();self.values={}
    def handle_starttag(self, tag, attributes):
        values=dict(attributes)
        if tag=='input' and values.get('type')=='hidden': self.values[values.get('name')]=values.get('value','')


class Probe:
    def __init__(self, config):
        self.config=config;self.http=client(config['ca'],routes=config.get('routes'));self.flows={};self.lock=threading.Lock()
        self.issuer=config['issuer'];self.callback=config['callback'];self.summary={}
        self.jwks=[]

    def json_get(self, path):
        status,_,body=request(self.http,self.issuer+path)
        require(status==200,'DISCOVERY');return json.loads(body)

    def verify(self, token, app, nonce, admin, identity):
        # Public-key RSASSA-PKCS1-v1_5/SHA256 verification. This is probe code, not a token issuer.
        parts=token.split('.');require(len(parts)==3,'JWT_SHAPE')
        header=json.loads(un64(parts[0]));claims=json.loads(un64(parts[1]))
        require(header.get('alg')=='RS256' and header.get('typ')==('JWT' if identity else 'at+jwt'),'JWT_TYPE')
        keys=[key for key in self.jwks if key.get('kid')==header.get('kid') and key.get('kty')=='RSA']
        require(len(keys)==1,'JWKS_KID');key=keys[0]
        n=int.from_bytes(un64(key['n']),'big');e=int.from_bytes(un64(key['e']),'big');width=(n.bit_length()+7)//8
        signature=un64(parts[2]);require(len(signature)==width,'JWT_SIGNATURE')
        s=int.from_bytes(signature,'big');require(s<n,'JWT_SIGNATURE')
        digest=bytes.fromhex('3031300d060960864801650304020105000420')+hashlib.sha256((parts[0]+'.'+parts[1]).encode()).digest()
        padding=width-len(digest)-3;require(padding>=8,'JWT_SIGNATURE')
        encoded=b'\x00\x01'+b'\xff'*padding+b'\x00'+digest
        require(pow(s,e,n).to_bytes(width,'big')==encoded,'JWT_SIGNATURE')
        require(claims.get('iss')==self.issuer and claims.get('aud')==app,'JWT_ISSUER_AUDIENCE')
        now=int(time.time());require(claims.get('iat',now+1)<=now+10 and now<claims['exp'],'JWT_TIME')
        require(claims['exp']-claims['iat']==(300 if identity else 900),'JWT_LIFETIME')
        require(bool(claims.get('sub')) and bool(claims.get('name')),'JWT_SUBJECT')
        roles=claims.get('role',[]);roles=[roles] if isinstance(roles,str) else roles
        if identity: require(claims.get('nonce')==nonce and 'role' not in claims,'ID_NONCE_ROLE')
        else: require(('admin' in roles)==admin,'ACCESS_ROLE')
        return hashlib.sha256(claims['sub'].encode()).hexdigest()

    def exchange(self, flow, code, mode='valid'):
        form={'grant_type':'authorization_code','client_id':flow['app'],'client_secret':self.config['apps'][flow['app']],
              'code':code,'redirect_uri':self.callback,'code_verifier':flow['verifier']}
        if mode=='secret': form['client_secret']=secrets.token_urlsafe(32)
        elif mode=='pkce': form['code_verifier']=secrets.token_urlsafe(48)
        elif mode=='redirect': form['redirect_uri']+='/'
        elif mode=='grant': form['grant_type']='unsupported_probe_grant'
        elif mode=='client': form['client_id']='UNREGISTERED_PROBE'
        status,headers,body=request(self.http,self.issuer+'/oauth2/token',form=form)
        require('no-store' in headers.get('Cache-Control',''),'TOKEN_CACHE')
        result=json.loads(body)
        if mode!='valid':
            require(status in (400,401) and 'access_token' not in result and bool(result.get('error')),'TOKEN_NEGATIVE_'+mode.upper())
            return False
        if status!=200:
            require(status in (400,401) and result.get('error')=='invalid_grant','TOKEN_REPLAY');return False
        require(result.get('token_type','').lower()=='bearer' and 'refresh_token' not in result,'TOKEN_RESPONSE')
        subject=self.verify(result['id_token'],flow['app'],flow['nonce'],flow['admin'],True)
        require(self.verify(result['access_token'],flow['app'],flow['nonce'],flow['admin'],False)==subject,'JWT_SUBJECT_PAIR')
        flow['subject']=subject
        return True

    def callback_received(self, query):
        parameters=urllib.parse.parse_qs(query,keep_blank_values=True)
        require(all(len(values)==1 for values in parameters.values()),'CALLBACK_DUPLICATE')
        state=parameters.get('state',[''])[0]
        with self.lock: flow=self.flows.pop(state,None)
        require(flow is not None and parameters.get('iss')==[self.issuer],'CALLBACK_STATE_ISSUER')
        try:
            if flow['mode']=='cancel':
                require(parameters.get('error')==['access_denied'] and 'code' not in parameters,'CANCEL_RESULT')
            else:
                require('error' not in parameters and bool(parameters.get('code',[''])[0]),'CALLBACK_CODE')
                code=parameters['code'][0]
                if flow['mode']=='concurrent':
                    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as executor:
                        outcomes=list(executor.map(lambda _: self.exchange(flow,code),range(2)))
                    require(sum(outcomes)==1,'CODE_CONCURRENT')
                elif flow['mode']=='replay':
                    require(self.exchange(flow,code) and not self.exchange(flow,code),'CODE_REPLAY')
                elif flow['mode']=='valid': require(self.exchange(flow,code),'CODE_SUCCESS')
                else: self.exchange(flow,code,flow['mode'])
            flow['passed']=True
        except Exception as error:
            flow['failure']=str(error) if isinstance(error,Failure) else 'CALLBACK_FAILURE'
        finally: flow['event'].set()

    def flow(self, app='ADMIN', admin=True, mode='valid'):
        state=secrets.token_urlsafe(32);nonce=secrets.token_urlsafe(32);verifier=secrets.token_urlsafe(48)
        flow={'app':app,'admin':admin,'mode':mode,'nonce':nonce,'verifier':verifier,'event':threading.Event()}
        with self.lock: self.flows[state]=flow
        try:
            jar=http.cookiejar.CookieJar();browser=client(self.config['ca'],jar,self.config.get('routes'))
            parameters={'response_type':'code','client_id':app,'redirect_uri':self.callback,'scope':'openid profile',
                        'state':state,'nonce':nonce,'code_challenge':b64(hashlib.sha256(verifier.encode()).digest()),'code_challenge_method':'S256'}
            status,headers,_=request(browser,self.issuer+'/oauth2/authorize?'+urllib.parse.urlencode(parameters))
            require(status==302 and 'no-store' in headers.get('Cache-Control',''),'AUTHORIZE_LOGIN')
            login=urllib.parse.urljoin(self.issuer,headers['Location'])
            require(login.startswith(self.issuer+'/oauth2/login?login_handle='),'LOGIN_DESTINATION')
            status,headers,body=request(browser,login)
            require(status==200 and 'no-store' in headers.get('Cache-Control',''),'LOGIN_CACHE')
            parser=Inputs();parser.feed(body.decode())
            require(bool(parser.values.get('__RequestVerificationToken')) and bool(parser.values.get('login_handle')),'LOGIN_CSRF')
            account=self.config['admin'] if admin else self.config['ordinary']
            form={**parser.values,'username':account['username'],'password':account['password'],'action':'cancel' if mode=='cancel' else 'login'}
            status,headers,_=request(browser,self.issuer+'/oauth2/login',form=form)
            require(status==302 and 'no-store' in headers.get('Cache-Control',''),'LOGIN_RESULT')
            destination=headers.get('Location','')
            require(destination.startswith(self.callback+'?'),'CALLBACK_DESTINATION')
            status,_,_=request(browser,destination)
            require(status==200 and flow['event'].wait(5) and flow.get('passed'),'FLOW_'+flow.get('failure',mode.upper()))
            return flow.get('subject')
        finally:
            with self.lock: self.flows.pop(state,None)

    def run(self):
        discovery=self.json_get('/.well-known/openid-configuration')
        require(discovery.get('issuer')==self.issuer and discovery.get('authorization_endpoint')==self.issuer+'/oauth2/authorize'
                and discovery.get('token_endpoint')==self.issuer+'/oauth2/token'
                and 'code' in discovery.get('response_types_supported',[])
                and 'S256' in discovery.get('code_challenge_methods_supported',[]),'DISCOVERY_CONTRACT')
        uri=discovery['jwks_uri'];require(uri.startswith(self.issuer+'/'),'JWKS_ORIGIN')
        status,_,body=request(self.http,uri);require(status==200,'JWKS');self.jwks=json.loads(body)['keys']
        try: request(client(routes=self.config.get('routes')),self.issuer+'/.well-known/openid-configuration')
        except urllib.error.URLError: pass
        else: raise Failure('UNKNOWN_CA_ACCEPTED')
        admin_subject=self.flow();ordinary_subject=self.flow(admin=False);other_subject=self.flow(app='PROBE_OTHER')
        require(admin_subject==other_subject and admin_subject!=ordinary_subject,'SUBJECT_STABILITY')
        for mode in ('secret','pkce','redirect','client','grant','replay','concurrent','cancel'): self.flow(mode=mode)
        # Unknown/exact-URI failures must stay local: no unregistered redirect or credential echo.
        base={'response_type':'code','client_id':'ADMIN','redirect_uri':self.callback,'scope':'openid profile',
              'state':secrets.token_urlsafe(32),'nonce':secrets.token_urlsafe(32),'code_challenge':b64(hashlib.sha256(secrets.token_bytes(48)).digest()),'code_challenge_method':'S256'}
        for change in ({'client_id':'UNKNOWN'}, {'redirect_uri':self.callback+'/'},
                       {'redirect_uri':self.callback.replace('/api/','/API/')},{'redirect_uri':'https://unregistered.invalid/callback'}):
            status,headers,_=request(self.http,self.issuer+'/oauth2/authorize?'+urllib.parse.urlencode({**base,**change}))
            require(status==400 and not headers.get('Location') and 'no-store' in headers.get('Cache-Control',''),'AUTHORIZE_LOCAL_REJECTION')
        # Receiver refuses a callback with forged state before any token request.
        try: self.callback_received('state=unknown&iss='+urllib.parse.quote(self.issuer))
        except Failure: pass
        else: raise Failure('CALLBACK_STATE_ACCEPTED')
        return {'passed':True,'issuer_exact':True,'rs256':True,'admin_access_role':True,'ordinary_no_admin':True,
                'id_no_role':True,'separate_audiences':True,'s256':True,'negative_matrix':True,'no_store':True,
                'unknown_ca_rejected':True,'admin_subject_sha256':admin_subject,
                'jwks_sha256':hashlib.sha256(json.dumps(self.jwks,sort_keys=True).encode()).hexdigest()}


def serve(config):
    probe=Probe(config);run_lock=threading.Lock()
    class Handler(http.server.BaseHTTPRequestHandler):
        def log_message(self,*args): pass
        def answer(self,status,body):
            content=json.dumps(body).encode();self.send_response(status);self.send_header('Content-Type','application/json')
            self.send_header('Cache-Control','no-store');self.send_header('Content-Length',str(len(content)));self.end_headers();self.wfile.write(content)
        def do_GET(self):
            parts=urllib.parse.urlsplit(self.path)
            if parts.path=='/health': self.answer(200,{'callback_receiver':True});return
            if parts.path=='/api/auth/oidc/callback':
                try: probe.callback_received(parts.query);self.answer(200,{'accepted':True})
                except Exception: self.answer(400,{'accepted':False})
                return
            self.answer(404,{'accepted':False})
        def do_POST(self):
            if self.path!='/_probe/run' or not secrets.compare_digest(self.headers.get('Authorization',''),'Bearer '+config['control']):
                self.answer(404,{'passed':False});return
            if not run_lock.acquire(blocking=False): self.answer(409,{'passed':False});return
            try: self.answer(200,probe.run())
            except Exception as error: self.answer(500,{'passed':False,'phase':str(error) if isinstance(error,Failure) else 'PROBE'})
            finally: run_lock.release()
    http.server.ThreadingHTTPServer(('0.0.0.0',8080),Handler).serve_forever()


def main():
    parser=argparse.ArgumentParser();parser.add_argument('action',choices=['serve','run']);parser.add_argument('--config',required=True)
    args=parser.parse_args();path=pathlib.Path(args.config)
    require(path.is_file() and not path.is_symlink() and path.stat().st_mode & 0o077==0,'CONFIG_PERMISSION')
    config=json.loads(path.read_text())
    if args.action=='serve': serve(config)
    else:
        # The callback's server thread performs the confidential exchange, not the browser driver.
        opener=client();status,_,body=request(opener,'http://127.0.0.1:8080/_probe/run',document={},headers={'Authorization':'Bearer '+config['control']},timeout=120)
        result=json.loads(body);require(status==200 and result.get('passed'),result.get('phase','PROBE'))
        print(json.dumps(result,sort_keys=True))


if __name__=='__main__':
    signal.signal(signal.SIGTERM,lambda *_:sys.exit(0))
    try: main()
    except Exception as error:
        print('FAIL: '+(str(error) if isinstance(error,Failure) else 'PROBE'),file=sys.stderr);sys.exit(1)
