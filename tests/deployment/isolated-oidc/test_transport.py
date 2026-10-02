#!/usr/bin/env python3
"""Verify the caller's TCP mapping preserves public TLS identity and callback checks."""
import http.server
import json
import pathlib
import ssl
import sys
import tempfile
import threading
import unittest
import urllib.error

ROOT=pathlib.Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'docs/deploy-test/scripts'))
sys.path.insert(0,str(ROOT/'tests/deployment/oidc-tls'))
from fixture import certificates
from isolated_oidc_probe import Probe,Failure,client,request


class Transport(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.temp=tempfile.TemporaryDirectory();cls.keys=certificates(pathlib.Path(cls.temp.name)/'keys','192.168.55.10')
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self,*args):pass
            def do_GET(self):
                body=json.dumps({'host':self.headers['Host'],'path':self.path}).encode()
                self.send_response(200);self.send_header('Content-Length',str(len(body)));self.end_headers();self.wfile.write(body)
        cls.server=http.server.ThreadingHTTPServer(('127.0.0.1',0),Handler)
        context=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);context.load_cert_chain(cls.keys/'server.crt',cls.keys/'server.key')
        cls.server.socket=context.wrap_socket(cls.server.socket,server_side=True)
        cls.thread=threading.Thread(target=cls.server.serve_forever,daemon=True);cls.thread.start()
        cls.routes={'192.168.55.10:25443':['127.0.0.1',cls.server.server_port]}
    @classmethod
    def tearDownClass(cls):cls.server.shutdown();cls.server.server_close();cls.thread.join();cls.temp.cleanup()
    def test_route_keeps_public_host_port_uri_and_validates_private_ca(self):
        status,_,body=request(client(str(self.keys/'ca.crt'),routes=self.routes),'https://192.168.55.10:25443/probe?encoded=%2F')
        self.assertEqual(200,status);self.assertEqual({'host':'192.168.55.10:25443','path':'/probe?encoded=%2F'},json.loads(body))
    def test_unknown_ca_and_wrong_public_san_rejected_even_for_owned_tcp_destination(self):
        with self.assertRaises(urllib.error.URLError):request(client(routes=self.routes),'https://192.168.55.10:25443/probe')
        routes={'192.0.2.1:25443':['127.0.0.1',self.server.server_port]}
        with self.assertRaises(urllib.error.URLError):request(client(str(self.keys/'ca.crt'),routes=routes),'https://192.0.2.1:25443/probe')
    def test_state_issuer_duplicate_and_reused_callback_rejected_before_exchange(self):
        probe=Probe({'ca':str(self.keys/'ca.crt'),'issuer':'https://192.168.55.10:25443','callback':'https://192.168.55.10:25444/api/auth/oidc/callback'})
        for query in ('state=unknown&iss=https%3A%2F%2F192.168.55.10%3A25443','state=a&state=a&iss=bad'):
            with self.assertRaises(Failure):probe.callback_received(query)
        probe.flows['valid']={'event':threading.Event()}
        with self.assertRaisesRegex(Failure,'CALLBACK_STATE_ISSUER'):probe.callback_received('state=valid&iss=https%3A%2F%2Funtrusted.invalid')
        self.assertNotIn('valid',probe.flows)


if __name__=='__main__':unittest.main()
