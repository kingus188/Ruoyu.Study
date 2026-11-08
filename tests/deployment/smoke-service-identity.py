#!/usr/bin/env python3
"""Two real processes, production endpoints and signing handler, trusted TLS and disposable PG."""
import os, pathlib, socket, subprocess, tempfile, time, uuid

root = pathlib.Path(__file__).resolve().parents[2]
project = root / 'tests/deployment/ServiceIdentitySmoke/ServiceIdentitySmoke.csproj'
dll = project.parent / 'bin/Release/net10.0/ServiceIdentitySmoke.dll'
if not os.environ.get('STUDENT_SCAN_TEST_CONNECTION'):
    raise SystemExit('STUDENT_SCAN_TEST_CONNECTION must name a dedicated disposable PostgreSQL admin server.')
subprocess.run(['dotnet', 'build', str(project), '--configuration', 'Release', '--nologo'], check=True, stdout=subprocess.DEVNULL)
with tempfile.TemporaryDirectory(prefix='ruoyu-service-identity-') as temporary:
    directory = pathlib.Path(temporary); directory.chmod(0o700)
    environment = os.environ.copy()
    environment['SMOKE_DATABASE'] = 'service_identity_smoke_' + uuid.uuid4().hex
    with socket.socket() as port_socket:
        port_socket.bind(('127.0.0.1', 0)); port = port_socket.getsockname()[1]
    environment.update(SMOKE_PORT=str(port), SMOKE_URL=f'https://127.0.0.1:{port}', SMOKE_PFX=str(directory/'tls.pfx'), SMOKE_OSS=str(directory/'oss'))
    def openssl(*arguments):
        subprocess.run(['openssl', *arguments], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    openssl('req','-x509','-newkey','rsa:2048','-nodes','-keyout',str(directory/'ca.key'),'-out',str(directory/'ca.crt'),'-days','2','-subj','/CN=Ruoyu disposable service identity CA')
    openssl('req','-newkey','rsa:2048','-nodes','-keyout',str(directory/'tls.key'),'-out',str(directory/'tls.csr'),'-subj','/CN=127.0.0.1')
    (directory/'ext').write_text('subjectAltName=IP:127.0.0.1\nextendedKeyUsage=serverAuth\n')
    openssl('x509','-req','-in',str(directory/'tls.csr'),'-CA',str(directory/'ca.crt'),'-CAkey',str(directory/'ca.key'),'-CAcreateserial','-out',str(directory/'tls.crt'),'-days','2','-extfile',str(directory/'ext'))
    openssl('pkcs12','-export','-in',str(directory/'tls.crt'),'-inkey',str(directory/'tls.key'),'-out',str(directory/'tls.pfx'),'-passout','pass:')
    roots = pathlib.Path('/etc/ssl/certs/ca-certificates.crt').read_bytes()
    (directory/'bundle.crt').write_bytes(roots+(directory/'ca.crt').read_bytes())
    environment['SSL_CERT_FILE'] = str(directory/'bundle.crt')
    for kid in ('old', 'next'):
        openssl('genpkey','-algorithm','RSA','-pkeyopt','rsa_keygen_bits:2048','-out',str(directory/f'{kid}.key'))
        openssl('pkey','-in',str(directory/f'{kid}.key'),'-pubout','-out',str(directory/f'{kid}.pub'))
    for path in directory.iterdir():
        if path.is_file(): path.chmod(0o600)
    (directory/'oss/uploads').mkdir(parents=True)
    for name in ('source','returned','other'):
        (directory/f'oss/uploads/{name}.jpg').write_bytes(b'isolated-image-'+name.encode())
    authentication = 'Mistake__Student__ServiceAuthentication__'
    environment[authentication+'Enabled'] = 'true'
    environment[authentication+'KeyId'] = 'old'
    environment[authentication+'PrivateKeyPath'] = str(directory/'old.key')
    server = None; created = False
    log_path = directory/'process.log'
    def run(mode, env=None):
        subprocess.run(['dotnet',str(dll),mode],env=env or environment,check=True,stdout=log,stderr=log)
    def stop():
        global server
        if server:
            server.terminate()
            try: server.wait(timeout=15)
            except subprocess.TimeoutExpired: server.kill(); server.wait()
            server=None
    def start(strict, ring):
        global server
        stop(); env=environment.copy(); prefix='Student__Integration__Mistake__'
        env[prefix+'RequireAuthentication']=str(strict).lower()
        for index,kid in enumerate(ring):
            env[f'{prefix}PublicKeys__{index}__KeyId']=kid
            env[f'{prefix}PublicKeys__{index}__PublicKeyPath']=str(directory/f'{kid}.pub')
        server=subprocess.Popen(['dotnet',str(dll),'serve'],env=env,stdout=log,stderr=log)
        for attempt in range(100):
            if server.poll() is not None: raise RuntimeError('Provider exited; process log retained during this run.')
            result=subprocess.run(['curl','--noproxy','*','--silent','--fail','--cacert',str(directory/'ca.crt'),environment['SMOKE_URL']+'/health'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
            if result.returncode==0: return
            time.sleep(.1)
        raise RuntimeError('Provider did not become healthy.')
    def anonymous(path, status):
        result=subprocess.check_output(['curl','--noproxy','*','--silent','--cacert',str(directory/'ca.crt'),'-o','/dev/null','-w','%{http_code}',environment['SMOKE_URL']+path],text=True)
        assert result == str(status), 'Unexpected anonymous route status.'
    try:
        with log_path.open('wb') as log:
            run('create');created=True
            start(False,['old']);anonymous('/api/uploads/processing/scan?pageSize=10',200)
            anonymous('/api/integrations/mistake/accounts/22222222-2222-2222-2222-222222222222/students',401)
            run('business');print('PASS: compatibility provider accepts actual signed business calls over trusted TLS.')
            # The same URL must fail with the system bundle alone: no trust bypass.
            untrusted=environment.copy();untrusted['SSL_CERT_FILE']='/etc/ssl/certs/ca-certificates.crt'
            assert subprocess.run(['dotnet',str(dll),'allow'],env=untrusted,stdout=log,stderr=log).returncode != 0
            start(True,['old']);run('business');anonymous('/api/uploads/processing/scan?pageSize=10',401)
            anonymous('/api/uploads/returned/mistake-return:smoke',401)
            print('PASS: strict restart retains PostgreSQL idempotency and rejects anonymous legacy calls.')
            start(True,['old','next']);run('allow')
            next_environment=environment.copy();next_environment[authentication+'KeyId']='next';next_environment[authentication+'PrivateKeyPath']=str(directory/'next.key')
            run('allow',next_environment);print('PASS: both keys accepted in overlap; caller switched to new private key.')
            start(True,['next']);run('reject');run('allow',next_environment)
            start(True,['old']);run('allow');run('reject',next_environment)
            print('PASS: withdrawal rejects old signer; rollback restores fixed old trust and rejects withdrawn new signer.')
            stop();run('drop');created=False
        output=log_path.read_text(errors='replace')
        assert 'BEGIN PRIVATE KEY' not in output and not any(len(part)>100 and part.startswith('eyJ') and part.count('.')==2 for part in output.split())
        print('PASS: no PEM or JWT in either process log; no shared data, global trust or real deployment changed.')
    finally:
        stop()
        if created:
            subprocess.run(['dotnet',str(dll),'drop'],env=environment,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
