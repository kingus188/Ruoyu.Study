#!/usr/bin/env python3
"""Only this disposable container's default root account has its NSS store changed."""
import pathlib, subprocess, sys, tempfile
url=sys.argv[1]
marker=sys.argv[2] if len(sys.argv)>2 else "ruoyu-trusted-tls-fixture"
with tempfile.TemporaryDirectory(prefix='chrome-untrusted-') as profile:
    before=subprocess.run(['chromium','--headless','--no-sandbox','--disable-dev-shm-usage','--no-proxy-server','--user-data-dir='+profile,'--dump-dom',url],capture_output=True,text=True,timeout=30)
    assert marker not in before.stdout and ('ERR_CERT_AUTHORITY_INVALID' in before.stdout or 'ERR_CERT_AUTHORITY_INVALID' in before.stderr),'Browser did not prove unknown CA rejection.'
store=pathlib.Path('/root/.pki/nssdb');store.mkdir(mode=0o700,parents=True)
subprocess.run(['certutil','-N','--empty-password','-d','sql:'+str(store)],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
subprocess.run(['certutil','-A','-d','sql:'+str(store),'-n','Ruoyu disposable fixture CA','-t','C,,','-i','/input/ca.crt'],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
with tempfile.TemporaryDirectory(prefix='chrome-trusted-') as profile:
    after=subprocess.run(['chromium','--headless','--no-sandbox','--disable-dev-shm-usage','--no-proxy-server','--user-data-dir='+profile,'--dump-dom',url],capture_output=True,text=True,timeout=30)
    assert marker in after.stdout,'Browser did not accept its explicit NSS trust.'
print('PASS: BROWSER_TLS')
