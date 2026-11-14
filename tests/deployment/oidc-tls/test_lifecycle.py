#!/usr/bin/env python3
import hashlib, json, os, pathlib, signal, socket, subprocess, sys, tempfile, time, unittest
from fixture import certificates, expired_certificate

ROOT=pathlib.Path(__file__).resolve().parents[3]
SCRIPT=ROOT/'docs/deploy-test/scripts/start-oidc-tls-proxy.sh'
FAKE_DOCKER=r'''#!/usr/bin/env python3
import json,os,pathlib,sys,uuid
p=pathlib.Path(os.environ['FAKE_DOCKER_STATE']);s=json.loads(p.read_text()) if p.exists() else {'containers':{},'calls':[]}
a=sys.argv[1:];s['calls'].append(a)
def save():p.write_text(json.dumps(s))
def find(v):return next((x for x in s['containers'].values() if x['Id']==v or x['Name']==v),None)
if a[0]=='inspect':
 x=find(a[1]);save()
 if not x:sys.exit(1)
 print(json.dumps([x]));sys.exit(0)
if a[0]=='run':
 name=a[a.index('--name')+1]
 if name in s['containers']:save();sys.exit(1)
 if '--rm' in a:
  save();sys.exit(1 if os.environ.get('FAKE_FAIL_CONFIG') else 0)
 if os.environ.get('FAKE_FAIL_START'):save();sys.exit(1)
 labels=dict(a[i+1].split('=',1) for i,v in enumerate(a) if v=='--label')
 x={'Id':uuid.uuid4().hex*2,'Name':name,'State':{'Running':True},'Config':{'Labels':labels},'bad':bool(os.environ.get('FAKE_BAD_HEALTH')),'block':bool(os.environ.get('FAKE_BLOCK_HEALTH'))}
 s['containers'][name]=x;save();print(x['Id']);sys.exit(0)
x=find(a[-1] if a[0] in ['stop','start','rm'] else a[1])
if not x:save();sys.exit(1)
if a[0]=='stop':x['State']['Running']=False
if a[0]=='start':x['State']['Running']=True
if a[0]=='rm':del s['containers'][x['Name']]
if a[0]=='rename':
 if os.environ.get('FAKE_FAIL_RENAME') and '-previous-' in a[2]:save();sys.exit(1)
 del s['containers'][x['Name']];x['Name']=a[2];s['containers'][a[2]]=x
save()
'''
FAKE_CURL=r'''#!/usr/bin/env python3
import json,os,pathlib,sys,time
s=json.loads(pathlib.Path(os.environ['FAKE_DOCKER_STATE']).read_text())
x=next((v for v in s['containers'].values() if v['State']['Running'] and '-previous-' not in v['Name'] and '-rollback-' not in v['Name']),None)
if not x:sys.exit(1)
if x.get('block'):
 pathlib.Path(os.environ['FAKE_BLOCK_MARKER']).touch();time.sleep(60)
sys.exit(1 if x.get('bad') else 0)
'''

class Lifecycle(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.materials=tempfile.TemporaryDirectory(prefix='oidc-tls-test-keys-');cls.keys=certificates(pathlib.Path(cls.materials.name)/'valid')
        cls.other=certificates(pathlib.Path(cls.materials.name)/'other','192.0.2.1');cls.expired=expired_certificate(cls.keys)
    @classmethod
    def tearDownClass(cls):cls.materials.cleanup()
    def setUp(self):
        self.temporary=tempfile.TemporaryDirectory(prefix='oidc-tls-contract-');self.directory=pathlib.Path(self.temporary.name)
        for name,code in [('docker',FAKE_DOCKER),('curl',FAKE_CURL)]:
            p=self.directory/name;p.write_text(code);p.chmod(0o700)
        self.deploy=self.directory/'deployment';self.state=self.directory/'docker-state.json'
        self.env={**os.environ,'PATH':str(self.directory)+':'+os.environ['PATH'],'FAKE_DOCKER_STATE':str(self.state),'FAKE_BLOCK_MARKER':str(self.directory/'blocked')}
        self.ports=[]
        for _ in range(2):
            with socket.socket() as sock:sock.bind(('127.0.0.1',0));self.ports.append(sock.getsockname()[1])
    def tearDown(self):self.temporary.cleanup()
    def arguments(self, action='start', extra=None):
        values=[str(SCRIPT),action,'--deployment-dir',str(self.deploy)]
        if action=='start':values+=['--cert',str(self.keys/'server.crt'),'--key',str(self.keys/'server.key'),'--ca',str(self.keys/'ca.crt'),'--public-host','127.0.0.1','--identity-upstream','127.0.0.1:5002','--identity-port',str(self.ports[0])]
        return values+(extra or [])
    def run_launcher(self,action='start',extra=None,env=None,success=True):
        result=subprocess.run(self.arguments(action,extra),env={**self.env,**(env or {})},capture_output=True,text=True)
        self.assertEqual(result.returncode==0,success,result.stderr)
        self.assertNotIn('BEGIN',result.stdout+result.stderr);self.assertNotIn('private-canary',result.stdout+result.stderr)
        return result
    def fake_state(self):return json.loads(self.state.read_text()) if self.state.exists() else {'containers':{},'calls':[]}
    def active(self):return json.loads((self.deploy/'state.json').read_text())['active']
    def test_initial_repeat_changed_rollback_and_stop_only_owned_resources(self):
        self.run_launcher();original=self.active();calls=len(self.fake_state()['calls'])
        self.run_launcher();self.assertEqual(original,self.active());self.assertFalse(any(c[0]=='run' for c in self.fake_state()['calls'][calls:]))
        self.run_launcher(extra=['--identity-upstream','127.0.0.1:5003']);changed=self.active();self.assertNotEqual(original['id'],changed['id'])
        self.run_launcher('rollback');self.assertEqual(original['id'],self.active()['id']);self.assertTrue(next(x for x in self.fake_state()['containers'].values() if x['Id']==original['id'])['State']['Running'])
        self.run_launcher('stop');self.assertEqual({},self.fake_state()['containers'])
    def test_callback_listener_requires_an_explicit_upstream_and_port(self):
        for extra in [['--callback-port',str(self.ports[1])],['--callback-upstream','callback:8080'],
                      ['--callback-upstream','callback:8080','--callback-port',str(self.ports[0])]]:
            self.run_launcher(extra=extra,success=False)
        self.assertEqual([],self.fake_state()['calls'])
        self.run_launcher()
        single=self.active()
        self.assertEqual([self.ports[0]],single['ports'])
        self.assertNotIn('listen 444', (pathlib.Path(single['generation'])/'nginx.conf').read_text())
        self.run_launcher(extra=['--callback-upstream','callback:8080','--callback-port',str(self.ports[1])])
        dual=self.active()
        self.assertEqual(self.ports,dual['ports'])
        self.assertIn('proxy_pass http://callback:8080', (pathlib.Path(dual['generation'])/'nginx.conf').read_text())
        runs=[call for call in self.fake_state()['calls'] if call[0]=='run' and '-d' in call]
        self.assertNotIn(f'{self.ports[1]}:444',runs[0])
        self.assertIn(f'{self.ports[1]}:444',runs[1])
        self.run_launcher('rollback')
        self.assertEqual(single,self.active())
    def test_invalid_material_input_ca_san_keypair_permissions_no_container_mutation(self):
        self.run_launcher();original=self.active()
        for arguments in [['--cert',str(self.directory/'missing')],['--cert',str(self.expired)],['--ca',str(self.other/'ca.crt')],['--public-host','192.0.2.2'],['--key',str(self.other/'server.key')],['--identity-upstream','127.0.0.1:5002/private-canary'],['--identity-upstream','127.0.0.1:5002;echo private-canary'],['--identity-port','443'],['--identity-port','private-canary'],['--image','nginx:latest']]:
            with self.subTest(arguments=arguments):
                before=len(self.fake_state()['calls']);self.run_launcher(extra=arguments,success=False);self.assertEqual(original,self.active())
                self.assertFalse(any(c[0] in ['run','rm','stop','rename','start'] for c in self.fake_state()['calls'][before:]))
        (self.keys/'server.key').chmod(0o644)
        try:self.run_launcher(success=False);self.assertEqual(original,self.active())
        finally:(self.keys/'server.key').chmod(0o600)
    def test_non_owned_container_is_never_taken_over_or_removed(self):
        owner=hashlib.sha256(str(self.deploy.resolve()).encode()).hexdigest()[:24];name='ruoyu-oidc-tls-'+owner[:12]
        self.state.write_text(json.dumps({'containers':{name:{'Id':'a'*64,'Name':name,'Config':{'Labels':{}},'State':{'Running':True}}},'calls':[]}))
        self.run_launcher(success=False);self.assertEqual(1,len(self.fake_state()['containers']));self.assertTrue(all(c[0]=='inspect' for c in self.fake_state()['calls']))
    def test_occupied_port_preserves_old_container(self):
        self.run_launcher();original=self.active()
        with socket.socket() as sock:
            sock.bind(('0.0.0.0',0));port=sock.getsockname()[1];sock.listen()
            self.run_launcher(extra=['--identity-port',str(port)],success=False)
        self.assertEqual(original,self.active())
    def test_optional_private_network_ip_is_pinned_only_on_runtime(self):
        self.run_launcher(extra=['--network','owned-oidc','--ip','172.31.0.100'])
        runs=[call for call in self.fake_state()['calls'] if call[0]=='run']
        self.assertTrue(all(call[call.index('--network')+1]=='owned-oidc' for call in runs))
        validation=next(call for call in runs if '--rm' in call)
        runtime=next(call for call in runs if '-d' in call)
        self.assertNotIn('--ip',validation)
        self.assertEqual('172.31.0.100',runtime[runtime.index('--ip')+1])
        original=self.active()
        for extra in [['--network','bad network'],['--ip','172.31.0.100'],['--network','owned','--ip','::1']]:
            self.run_launcher(extra=extra,success=False);self.assertEqual(original,self.active())
    def test_config_start_health_and_rename_failures_restore_old_instance(self):
        self.run_launcher();original=self.active()
        for fault in ['FAKE_FAIL_CONFIG','FAKE_FAIL_START','FAKE_BAD_HEALTH','FAKE_FAIL_RENAME']:
            with self.subTest(fault=fault):
                self.run_launcher(extra=['--identity-upstream','127.0.0.1:5003'],env={fault:'1'},success=False)
                self.assertEqual(original,self.active());self.assertEqual(1,len(self.fake_state()['containers']))
                self.assertTrue(next(iter(self.fake_state()['containers'].values()))['State']['Running'])
    def test_sigterm_during_candidate_health_restores_old_instance(self):
        self.run_launcher();original=self.active()
        process=subprocess.Popen(self.arguments(extra=['--identity-upstream','127.0.0.1:5003']),env={**self.env,'FAKE_BLOCK_HEALTH':'1'},stdout=subprocess.PIPE,stderr=subprocess.PIPE)
        for _ in range(100):
            if (self.directory/'blocked').exists():break
            if process.poll() is not None:self.fail('Candidate exited before cancellation phase.')
            time.sleep(.05)
        else:process.kill();self.fail('Cancellation phase not reached.')
        process.send_signal(signal.SIGTERM);output,error=process.communicate(timeout=15)
        self.assertEqual(130,process.returncode,error);self.assertEqual(original,self.active());self.assertEqual(1,len(self.fake_state()['containers']))
        self.assertTrue(next(iter(self.fake_state()['containers'].values()))['State']['Running'])
    def test_first_start_failure_removes_only_candidate_and_recovery_is_repeatable(self):
        self.run_launcher(env={'FAKE_BAD_HEALTH':'1'},success=False)
        self.assertEqual({},self.fake_state()['containers']);self.assertIsNone(self.active())
        self.run_launcher();self.run_launcher('stop')

if __name__=='__main__':unittest.main()
