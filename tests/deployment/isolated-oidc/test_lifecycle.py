#!/usr/bin/env python3
"""Lifecycle-only injected Docker/installation boundaries. Real protocol has separate evidence."""
import argparse
import hashlib
import json
import os
import pathlib
import signal
import socket
import sys
import tempfile
import unittest
import urllib.error
from unittest.mock import patch

ROOT=pathlib.Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'docs/deploy-test/scripts'))
import isolated_oidc_provider as module
from oidc_tls_proxy import Failure,Cancelled


class Docker:
    def __init__(self):self.containers={};self.networks={};self.calls=[];self.fail=None
    def command(self,args,**kwargs):
        if args[0]!='docker':return 0,b''  # TLS boundary; covered by the real existing TLS suite.
        a=args[1:];self.calls.append(a)
        if self.fail and a[0]==self.fail:raise Failure('INJECTED_DOCKER')
        if a[0]=='inspect':
            value=self.containers.get(a[1]);return (0,json.dumps([value]).encode()) if value else (1,b'')
        if a[:2]==['network','inspect']:
            value=self.networks.get(a[2]);return (0,json.dumps([value]).encode()) if value else (1,b'')
        if a[:2]==['network','create']:
            self.networks[a[-1]]={'Id':'network-id','Labels':dict([a[a.index('--label')+1].split('=',1)]),
                'IPAM':{'Config':[{'Subnet':'172.29.0.0/16','Gateway':'172.29.0.1'}]},'Containers':{}}
            return 0,b'network-id'
        if a[0]=='run':
            name=a[a.index('--name')+1];image=next(x for x in a if '@sha256:' in x)
            self.containers[name]={'Id':name,'Config':{'Labels':dict([a[a.index('--label')+1].split('=',1)]),'Image':image},'State':{'Running':True}}
            return 0,name.encode()
        if a[0] in ('stop','start','restart'):
            self.containers[a[-1]]['State']['Running']=a[0]!='stop';return 0,b''
        if a[0]=='exec':return 0,b''
        raise AssertionError(a[0])


class Lifecycle(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.directory=pathlib.Path(self.temp.name)/'owner'
        ports=[]
        for _ in range(3):
            with socket.socket() as sock:sock.bind(('127.0.0.1',0));ports.append(sock.getsockname()[1])
        self.args=argparse.Namespace(deployment_dir=str(self.directory),docker_sudo=False,public_host='127.0.0.1',backend_port=ports[0],identity_port=ports[1],callback_port=ports[2])
        self.docker=Docker();self.mock=patch.object(module,'command',self.docker.command);self.mock.start()
        self.handlers={sig:signal.getsignal(sig) for sig in (signal.SIGTERM,signal.SIGINT)}
    def tearDown(self):
        self.mock.stop()
        for sig,handler in self.handlers.items():signal.signal(sig,handler)
        self.temp.cleanup()
    def owner(self):
        owner=module.Provider(self.args);owner.acquire();self.addCleanup(owner.lock.close);return owner
    def material(self):return [b'public-certificate',b'private-canary',b'public-ca']
    def test_phase_failure_and_cancellation_keep_database_config_secret_and_only_stop_owned(self):
        for phase in ('bootstrap','setup','configuration','protocol'):
            with self.subTest(phase=phase):
                owner=self.owner()
                owner.installation=lambda:None;owner.configure=lambda:None;owner.tls=lambda *args:None
                owner.probe=lambda:{'passed':True,'admin_subject_sha256':'unit','jwks_sha256':'unit'}
                def fail():raise Cancelled()
                setattr(owner,{'bootstrap':'installation','setup':'installation','configuration':'configure','protocol':'probe'}[phase],fail)
                with self.assertRaises(Cancelled):owner.start(self.material())
                secret=(self.directory/'secrets.json').read_bytes();self.assertEqual('stopped',owner.state['phase'])
                self.assertFalse(any(info['State']['Running'] for info in self.docker.containers.values()))
                self.assertFalse(any(call[0]=='rm' for call in self.docker.calls))
                self.assertTrue((self.directory/'config').is_dir());self.assertTrue((self.directory/'pgdata').is_dir())
                owner.lock.close()
                resumed=self.owner();resumed.runtime(self.material());self.assertEqual(secret,(self.directory/'secrets.json').read_bytes())
                resumed.stop();resumed.lock.close()
    def test_one_owner_lock_wins_without_any_docker_mutation_by_loser(self):
        first=self.owner();before=len(self.docker.calls)
        second=module.Provider(self.args)
        with self.assertRaisesRegex(Failure,'LOCKED'):second.acquire()
        if second.lock:second.lock.close()
        self.assertEqual(before,len(self.docker.calls));first.lock.close()
    def test_foreign_container_network_path_and_resource_id_fail_closed(self):
        owner=self.owner();owner.runtime(self.material());owner.lock.close()
        identity=self.docker.containers[owner.names['identity']]
        for target,key,value in [(identity['Config'],'Labels',{}),(identity,'Id','changed')]:
            original=target[key];target[key]=value
            other=module.Provider(self.args);before=len(self.docker.calls)
            with self.assertRaises(Failure):other.acquire()
            if other.lock:other.lock.close()
            self.assertFalse(any(call[0] in ('run','stop','start','rm') for call in self.docker.calls[before:]));target[key]=original
        self.docker.networks[owner.names['network']]['Labels']={}
        other=module.Provider(self.args)
        with self.assertRaisesRegex(Failure,'OWNERSHIP'):other.acquire()
        if other.lock:other.lock.close()
    def test_existing_completed_never_posts_real_setup_again_and_rejects_reopen(self):
        owner=self.owner();calls=[]
        def api(route,document=None,extra=None):
            calls.append((route,document))
            if route=='/management/v1/status':return 503,{}, {'errorCode':'service.phase.unavailable'}
            if route=='/management/v1/setup':return (409,{},None) if document else (200,{}, {'status':'completed'})
            if route=='/health/ready':return 200,{}, {'status':'ready'}
            raise AssertionError(route)
        owner.api=api;owner.installation()
        self.assertTrue(owner.state['completed_rejection_verified'])
        self.assertEqual(1,len([item for item in calls if item[1] is not None]))
        self.assertTrue(all(document.get('code')=='invalid-probe-code' for _,document in calls if document))
        calls.clear();owner.installation();self.assertFalse(any(document for _,document in calls))
    def test_lost_bootstrap_response_reconciles_pending_without_new_key_or_second_bootstrap(self):
        owner=self.owner();responses=iter([(200,{}, {'phase':'bootstrap_configuration'}),(201,{},None),
            (503,{}, {'errorCode':'service.phase.unavailable'}),(200,{}, {'status':'pending'}),
            (200,{}, {'status':'pending'}),(401,{},None),(204,{},None),(200,{}, {'status':'completed'}),
            (200,{}, {'status':'ready'}),(409,{},None)])
        records=[]
        def api(route,document=None,extra=None):
            records.append((route,document));value=next(responses)
            if route=='/management/v1/bootstrap' or (route=='/management/v1/setup' and document and document.get('input',{}).get('publicBaseUrl')):
                raise urllib.error.URLError('Injected lost committed response')
            return value
        owner.secrets={'database_password':'private-canary','admin':{'username':'synthetic','password':'private-canary'}}
        owner.state['issuer']='https://127.0.0.1:25443'
        owner.api=api
        with patch.object(module,'command',return_value=(0,b'one-time bootstrap credential:\nprivate-canary\nOpen /setup in a browser and enter the one-time setup code:\n\n private-canary\n')):
            owner.installation()
        creations=[document for route,document in records if route=='/management/v1/bootstrap']
        self.assertEqual(1,len(creations));self.assertNotIn('masterKey',creations[0]);self.assertEqual('completed',owner.state['phase'])
    def test_occupied_port_and_changed_registration_material_reject_before_replacement(self):
        owner=self.owner()
        with socket.socket() as sock:
            sock.bind(('0.0.0.0',self.args.backend_port));sock.listen()
            with self.assertRaisesRegex(Failure,'PORT'):owner.runtime(self.material())
        self.assertFalse(any(call[0]=='run' for call in self.docker.calls))
        owner.runtime(self.material());before=len(self.docker.calls)
        seed=self.directory/'data'/'bootstrap-apps.json';value=json.loads(seed.read_text());value['Apps'][0]['Oidc']['AudienceMode']='Shared';seed.write_text(json.dumps(value))
        with self.assertRaisesRegex(Failure,'REGISTRATION_INPUT_MISMATCH'):owner.runtime(self.material())
        self.assertFalse(any(call[0] in ('run','stop','start','rm') for call in self.docker.calls[before:]))
    def test_secret_and_all_inputs_are_private_stop_preserves_ids_and_secret(self):
        owner=self.owner();owner.runtime(self.material());ids=dict(owner.state['resources']);secret=(self.directory/'secrets.json').read_bytes()
        for target in [self.directory/'secrets.json',self.directory/'postgres.env',self.directory/'callback'/'config.json',self.directory/'inputs'/'server.key']:
            self.assertEqual(0o600,target.stat().st_mode&0o777)
        owner.stop();owner.runtime(self.material());self.assertEqual(ids,owner.state['resources']);self.assertEqual(secret,(self.directory/'secrets.json').read_bytes())
        self.assertFalse(any(call[0]=='rm' for call in self.docker.calls))


if __name__=='__main__':unittest.main()
