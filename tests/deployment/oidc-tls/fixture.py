"""Disposable certificate generation; never print or commit generated key material."""
import pathlib, subprocess

def openssl(*arguments):
    subprocess.run(['openssl',*map(str,arguments)],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)

def certificates(directory, hostname='127.0.0.1'):
    directory=pathlib.Path(directory);directory.mkdir(mode=0o700,parents=True,exist_ok=True);directory.chmod(0o700)
    openssl('req','-x509','-newkey','rsa:2048','-nodes','-keyout',directory/'ca.key','-out',directory/'ca.crt','-days','2','-subj','/CN=Ruoyu disposable TLS CA')
    openssl('req','-newkey','rsa:2048','-nodes','-keyout',directory/'server.key','-out',directory/'server.csr','-subj','/CN='+hostname)
    (directory/'extensions').write_text('subjectAltName=IP:'+hostname+'\nextendedKeyUsage=serverAuth\nbasicConstraints=CA:FALSE\n')
    openssl('x509','-req','-in',directory/'server.csr','-CA',directory/'ca.crt','-CAkey',directory/'ca.key','-CAcreateserial','-out',directory/'server.crt','-days','2','-extfile',directory/'extensions')
    for file in directory.iterdir():
        if file.is_file(): file.chmod(0o600)
    return directory

def expired_certificate(directory):
    directory=pathlib.Path(directory)
    (directory/'index.txt').write_text('');(directory/'serial').write_text('1000\n')
    config=directory/'ca.conf'
    config.write_text(f'''[ca]
default_ca=test
[test]
database={directory}/index.txt
new_certs_dir={directory}
serial={directory}/serial
certificate={directory}/ca.crt
private_key={directory}/ca.key
default_md=sha256
policy=policy
unique_subject=no
[policy]
commonName=supplied
[server]
subjectAltName=IP:127.0.0.1
extendedKeyUsage=serverAuth
basicConstraints=CA:FALSE
''')
    openssl('ca','-batch','-config',config,'-in',directory/'server.csr','-out',directory/'expired.crt','-startdate','20000101000000Z','-enddate','20000102000000Z','-extensions','server')
    for file in directory.iterdir():
        if file.is_file():file.chmod(0o600)
    return directory/'expired.crt'
