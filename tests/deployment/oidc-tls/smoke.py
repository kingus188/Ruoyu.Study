#!/usr/bin/env python3
"""Real nginx, opaque forwarding, trusted curl/.NET, and isolated browser-container trust."""
import argparse, base64, json, os, pathlib, socket, subprocess, tempfile, time, uuid
from fixture import certificates, expired_certificate

ROOT=pathlib.Path(__file__).resolve().parents[3]
SCRIPT=ROOT/'docs/deploy-test/scripts/start-oidc-tls-proxy.sh'
IMAGE='nginx@sha256:df221db836e1754089190208cee7eeda94f233197056426eda74a43ab1abeac2'

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--browser-image',help='An isolated image built from browser.Dockerfile; required for browser verification.')
    args=parser.parse_args()
    if not args.browser_image: raise RuntimeError('--browser-image is required; browser verification was not run.')
    subprocess.run(['docker','image','inspect',IMAGE],check=True,stdout=subprocess.DEVNULL)
    project=ROOT/'tests/deployment/oidc-tls/DotNetProbe/DotNetProbe.csproj'
    subprocess.run(['dotnet','build',str(project),'--configuration','Release','--nologo'],check=True,stdout=subprocess.DEVNULL)
    dll=project.parent/'bin/Release/net10.0/DotNetProbe.dll'
    with tempfile.TemporaryDirectory(prefix='ruoyu-real-oidc-tls-') as temporary:
        directory=pathlib.Path(temporary);keys=certificates(directory/'keys');expired=expired_certificate(keys);unknown=certificates(directory/'unknown')
        deployment=directory/'deployment';log_file=directory/'launcher.log';log_file.touch(mode=0o600)
        upstream_name='ruoyu-tls-fixture-'+uuid.uuid4().hex[:12]
        subprocess.run(['docker','run','-d','--name',upstream_name,'--entrypoint','python3','--mount',f'type=bind,source={ROOT/"tests/deployment/oidc-tls/upstream_fixture.py"},target=/fixture.py,readonly',args.browser_image,'/fixture.py'],check=True,stdout=subprocess.DEVNULL)
        gateway=subprocess.check_output(['docker','inspect',upstream_name,'--format','{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}'],text=True).strip()
        upstream_ports=[19889,19890]
        time.sleep(.5)
        ports=[]
        for _ in range(2):
            with socket.socket() as sock:sock.bind(('127.0.0.1',0));ports.append(sock.getsockname()[1])
        def launch(action='start',extra=None,success=True,with_callback=True):
            command=[str(SCRIPT),action,'--deployment-dir',str(deployment)]
            if action=='start':
                command+=['--cert',str(keys/'server.crt'),'--key',str(keys/'server.key'),'--ca',str(keys/'ca.crt'),
                          '--public-host','127.0.0.1','--identity-port',str(ports[0]),'--identity-upstream',gateway+':'+str(upstream_ports[0])]
                if with_callback:
                    command+=['--callback-port',str(ports[1]),'--callback-upstream',gateway+':'+str(upstream_ports[1])]
            result=subprocess.run(command+(extra or []),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
            with log_file.open('ab') as log:log.write(result.stdout)
            assert (result.returncode==0)==success,result.stdout.decode(errors='replace').strip()
            return result
        def curl(url,ca=keys/'ca.crt',additional=None):
            return subprocess.run(['curl','--noproxy','*','--silent','--show-error','--cacert',str(ca),url]+(additional or []),capture_output=True)
        try:
            launch(with_callback=False)
            identity_only=json.loads((deployment/'state.json').read_text())['active']
            assert identity_only['ports']==ports[:1]
            assert curl(f'https://127.0.0.1:{ports[0]}/health/live').returncode==0
            with socket.socket() as unbound:
                unbound.bind(('0.0.0.0',ports[1]))
            print('PASS: the default ingress serves Identity and leaves the callback port free.')
            launch();state=json.loads((deployment/'state.json').read_text());original=state['active']['id']
            launch();assert json.loads((deployment/'state.json').read_text())['active']['id']==original
            for port,origin,upstream in zip(ports,('identity','callback'),upstream_ports):
                url=f'https://127.0.0.1:{port}'
                for route in ('/health','/spa/deep/route'):
                    assert curl(url+route).returncode==0
                canaries=['code_request_canary','token_request_canary','cookie_request_canary','referer_request_canary']
                query='/echo?code='+canaries[0]+'&a=1&a=2&encoded=a%2Fb%2B%25&literal=one+two'
                headers=directory/f'{port}-headers';payload=b'opaque body\x00with binary\xff'+b'x'*200000
                result=subprocess.run(['curl','--noproxy','*','--silent','--show-error','--cacert',str(keys/'ca.crt'),url+query,'--request','PUT','--data-binary','@-','-H','Authorization: Bearer '+canaries[1],'-H','Cookie: session='+canaries[2],'-H','Referer: https://untrusted/'+canaries[3],'-H','Forwarded: for=attacker;proto=http;host=evil','-H','X-Forwarded-Host: evil','-H','X-Forwarded-For: attacker','-H','X-Forwarded-Proto: http','-H','Host: evil.invalid','-D',str(headers)],input=payload,capture_output=True)
                assert result.returncode==0
                echo=json.loads(result.stdout);assert echo['method']=='PUT' and echo['path']==query and base64.b64decode(echo['body'])==payload and echo['origin']==origin
                forwarded={key.lower():value for key,value in echo['headers'].items()}
                assert 'forwarded' not in forwarded and 'x-forwarded-host' not in forwarded
                assert forwarded['x-forwarded-proto']=='https' and forwarded['x-forwarded-for']!='attacker'
                assert forwarded['host']==gateway+':'+str(upstream)
                assert forwarded['authorization']=='Bearer '+canaries[1] and forwarded['cookie']=='session='+canaries[2]
                response_headers=headers.read_text().lower()
                assert '201 created' in response_headers and 'set-cookie: fixture=cookie_response_canary; path=/; httponly; secure; samesite=lax' in response_headers
                assert "content-security-policy: default-src 'self'" in response_headers and 'referrer-policy: no-referrer' in response_headers
                assert curl(url+'/health',unknown/'ca.crt').returncode==60
                assert curl(f'https://wrong.invalid:{port}/health',additional=['--resolve',f'wrong.invalid:{port}:127.0.0.1']).returncode==60
                bundle=directory/'bundle.crt';bundle.write_bytes(pathlib.Path('/etc/ssl/certs/ca-certificates.crt').read_bytes()+(keys/'ca.crt').read_bytes());bundle.chmod(0o600)
                environment={key:value for key,value in os.environ.items() if key.lower() not in ('http_proxy','https_proxy','all_proxy','no_proxy')}
                environment['SSL_CERT_FILE']=str(bundle)
                assert subprocess.run(['dotnet',str(dll),url+'/health'],env=environment,capture_output=True).returncode==0
                environment['SSL_CERT_FILE']='/etc/ssl/certs/ca-certificates.crt'
                assert subprocess.run(['dotnet',str(dll),url+'/health'],env=environment,capture_output=True).returncode==1
            print('PASS: two origins, curl/.NET trusted TLS, unknown CA/wrong SAN rejected; method/body/query/status/cookie/security headers opaque; spoofed forwarding stripped.')
            launch(extra=['--cert',str(expired)],success=False)
            launch(extra=['--key',str(unknown/'server.key')],success=False)
            assert json.loads((deployment/'state.json').read_text())['active']['id']==original
            print('PASS: expired certificate and mismatched key rejected before switching healthy ingress; same-input idempotency preserves ID.')
            if args.browser_image:
                for port in ports:
                    result=subprocess.run(['docker','run','--rm','--network','host','--mount',f'type=bind,source={keys/"ca.crt"},target=/input/ca.crt,readonly',args.browser_image,f'https://127.0.0.1:{port}/spa/deep/route'],capture_output=True)
                    assert result.returncode==0,'Isolated browser trust verification failed.'
                print('PASS: isolated browser initially rejects CA, then trusts its own NSS import; both origins/deep routes render without ignore-certificate-errors.')
            else:raise RuntimeError('--browser-image is required; browser verification was not run.')
            logs=subprocess.check_output(['docker','logs',original],stderr=subprocess.STDOUT)+log_file.read_bytes()
            assert all(canary.encode() not in logs for canary in canaries+['cookie_response_canary','BEGIN PRIVATE KEY'])
            print('PASS: launcher/proxy logs contain no request code/token/cookie/referer or PEM.')
            launch('stop');assert subprocess.run(['docker','inspect',original],capture_output=True).returncode!=0
            print('PASS: stop removes only the owned ingress. Fixture CA and upstreams are disposable; no global trust or business data changed.')
        finally:
            if deployment.exists() and (deployment/'state.json').exists():launch('stop')
            subprocess.run(['docker','rm','-f',upstream_name],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)

if __name__=='__main__':main()
