#!/usr/bin/env python3
"""Validate actual start scripts without touching a Docker daemon or existing containers."""
import json, os, pathlib, subprocess, tempfile, unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]

class ServiceIdentityMounts(unittest.TestCase):
    def test_compatibility_private_readonly_public_only_and_fail_before_container_mutation(self):
        with tempfile.TemporaryDirectory(prefix='ruoyu-auth-mounts-') as temporary:
            directory=pathlib.Path(temporary); log=directory/'calls.jsonl'
            fake=directory/'docker';fake.write_text('#!/usr/bin/env python3\nimport json,os,sys\nwith open(os.environ["DOCKER_CALL_LOG"],"a") as log: log.write(json.dumps(sys.argv[1:])+"\\n")\n');fake.chmod(0o700)
            env_file=directory/'auth.env';env_file.write_text('NonSecretPath=/run/key.pem\n');env_file.chmod(0o600)
            private=directory/'private.pem';private.write_text('private-file-canary');private.chmod(0o600)
            public=directory/'public';public.mkdir();(public/'key.pem').write_text('public-file-canary')
            def run(service, variables):
                if log.exists(): log.unlink()
                environment={'PATH':str(directory)+':'+os.environ['PATH'],'DOCKER_CALL_LOG':str(log),**variables}
                result=subprocess.run(['bash',str(ROOT/f'src/services/ruoyu.{service}/start.sh')],env=environment,capture_output=True,text=True)
                calls=[json.loads(line) for line in log.read_text().splitlines()] if log.exists() else []
                self.assertNotIn('private-file-canary',result.stdout+result.stderr+json.dumps(calls))
                return result,calls
            for service in ('student','mistake'):
                result,calls=run(service,{})
                self.assertEqual(0,result.returncode);launch=next(call for call in calls if call[0]=='run')
                self.assertNotIn('--mount',launch);self.assertNotIn('--env-file',launch)
            for service,prefix,material,target in [('student','STUDENT_SERVICE_AUTH',public,'/run/ruoyu/mistake-public-keys'),('mistake','MISTAKE_STUDENT_SERVICE_AUTH',private,'/run/ruoyu/mistake-signing-key.pem')]:
                suffix='PUBLIC_KEYS_DIR' if service=='student' else 'PRIVATE_KEY_FILE'
                values={prefix+'_ENV_FILE':str(env_file),prefix+'_'+suffix:str(material)}
                result,calls=run(service,values);self.assertEqual(0,result.returncode)
                launch=next(call for call in calls if call[0]=='run');self.assertIn('type=bind,source='+str(material)+',target='+target+',readonly',launch)
                self.assertIn(str(env_file),launch)
                # Invalid key path/env permissions must not even query, stop or remove an existing container.
                bad={**values,prefix+'_'+suffix:str(directory/'missing')}
                result,calls=run(service,bad);self.assertNotEqual(0,result.returncode);self.assertEqual([],calls)
                env_file.chmod(0o644);result,calls=run(service,values);self.assertNotEqual(0,result.returncode);self.assertEqual([],calls);env_file.chmod(0o600)
            private.chmod(0o644)
            result,calls=run('mistake',{'MISTAKE_STUDENT_SERVICE_AUTH_ENV_FILE':str(env_file),'MISTAKE_STUDENT_SERVICE_AUTH_PRIVATE_KEY_FILE':str(private)})
            self.assertNotEqual(0,result.returncode);self.assertEqual([],calls)

if __name__=='__main__': unittest.main()
