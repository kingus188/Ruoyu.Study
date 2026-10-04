"""Transport framing tests; these do not replace the actual PG/Host runtime matrix."""
import http.client
import http.server
import pathlib
import socket
import socketserver
import struct
import subprocess
import ssl
import tempfile
import threading
import unittest
import sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from runtime_transport import CommitTransport, S3Transport, StudentTransport, exact


def packet(kind, body): return kind + struct.pack('!I', len(body) + 4) + body


class Backend:
    def __init__(self):
        self.commands = []
        owner = self
        class Handler(socketserver.BaseRequestHandler):
            def handle(self):
                stream = self.request
                try:
                    size = struct.unpack('!I', exact(stream, 4))[0]; exact(stream, size - 4)
                    stream.sendall(packet(b'R', struct.pack('!I', 0)) + packet(b'K', struct.pack('!II', 1234, 9876)) + packet(b'Z', b'I'))
                    while True:
                        head = exact(stream, 5); data = exact(stream, struct.unpack('!I', head[1:])[0] - 4)
                        sql = data.rstrip(b'\0').decode(); owner.commands.append(sql)
                        stream.sendall(packet(b'C', (('COMMIT' if sql == 'COMMIT' else 'UPDATE 1') + '\0').encode()) + packet(b'Z', b'I' if sql == 'COMMIT' else b'T'))
                except (OSError, EOFError): pass
        class Server(socketserver.ThreadingTCPServer):
            daemon_threads = True; allow_reuse_address = True
        self.server = Server(('127.0.0.1', 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True); self.thread.start()
    def close(self): self.server.shutdown(); self.server.server_close(); self.thread.join()


class TransportTests(unittest.TestCase):
    def test_student_chunked_json_is_forwarded_with_normal_tls(self):
        calls = []
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_POST(self):
                calls.append(self.rfile.read(int(self.headers['Content-Length'])))
                self.send_response(200); self.send_header('Content-Length', '2'); self.end_headers(); self.wfile.write(b'{}')
        server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
        proxy = connection = None
        with tempfile.TemporaryDirectory(prefix='owned-runtime-tls-') as folder:
            certificate, key = (str(pathlib.Path(folder) / name) for name in ('ca.crt', 'key.pem'))
            subprocess.run(['openssl', 'req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-days', '1', '-subj', '/CN=127.0.0.1', '-addext', 'subjectAltName=IP:127.0.0.1', '-addext', 'basicConstraints=critical,CA:TRUE', '-addext', 'keyUsage=critical,keyCertSign,cRLSign,digitalSignature', '-keyout', key, '-out', certificate], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            try:
                proxy = StudentTransport('127.0.0.1:' + str(server.server_port), certificate, key)
                connection = http.client.HTTPSConnection('127.0.0.1', proxy.server.server_port, context=ssl.create_default_context(cafile=certificate), timeout=3)
                connection.request('POST', '/owned', body=iter([b'{"phase":', b'"Sending"}']), headers={'Content-Type': 'application/json'}, encode_chunked=True)
                response = connection.getresponse(); self.assertEqual(200, response.status); response.read()
                self.assertEqual([b'{"phase":"Sending"}'], calls)
                proxy.faults.append({'method': 'POST', 'suffix': '/owned', 'phase': 'before', 'persistent': True, 'body_contains': 'Sending'})
                for _ in range(2):
                    connection.request('POST', '/owned', body=b'{"phase":"Sending"}')
                    response = connection.getresponse(); self.assertEqual(503, response.status); response.read()
                self.assertEqual(1, len(calls))
            finally:
                if connection: connection.close()
                if proxy: proxy.close()
                server.shutdown(); server.server_close(); thread.join()

    def commit(self, phase, database='owned', table='source_handoff'):
        backend = Backend(); transport = CommitTransport(backend.server.server_address)
        connection = socket.create_connection(('127.0.0.1', transport.port)); connection.settimeout(3)
        try:
            startup = struct.pack('!I', 196608) + b'user\0owned\0database\0' + database.encode() + b'\0\0'
            connection.sendall(struct.pack('!I', len(startup) + 4) + startup)
            def until_ready():
                values = []
                while True:
                    head = exact(connection, 5); values.append((head[:1], exact(connection, struct.unpack('!I', head[1:])[0] - 4)))
                    if head[:1] == b'Z': return values
            until_ready(); transport.select('owned', 'source_handoff', phase)
            connection.sendall(packet(b'Q', ('UPDATE ' + table + ' SET phase=1\0').encode())); until_ready()
            connection.sendall(packet(b'Q', b'COMMIT\0'))
            if database == 'owned' and table == 'source_handoff':
                if phase in ('before', 'after'):
                    with self.assertRaises(EOFError): until_ready()
                else: until_ready()
                self.assertTrue(transport.event.wait(3)); self.assertEqual(phase, transport.result['phase'])
                self.assertEqual(1234, transport.result['backend_pid'])
                self.assertEqual(phase != 'before', 'COMMIT' in backend.commands)
            else:
                self.assertTrue(any(kind == b'C' and data == b'COMMIT\0' for kind, data in until_ready()))
                self.assertFalse(transport.event.is_set())
        finally:
            connection.close(); transport.close(); backend.close()
    def test_commit_before_rolls_back_transport(self): self.commit('before')
    def test_commit_after_only_drops_confirmed_commit(self): self.commit('after')
    def test_commit_during_emits_exact_backend(self): self.commit('during')
    def test_other_database_never_selected(self): self.commit('after', database='unrelated')
    def test_other_table_never_selected(self): self.commit('before', table='other_table')
    def test_incomplete_packet_fails_closed(self):
        a, b = socket.socketpair()
        try:
            a.sendall(b'12'); a.close()
            with self.assertRaises(EOFError): exact(b, 3)
        finally: b.close()
    def test_launcher_missing_arguments_are_bounded_errors(self):
        launcher = pathlib.Path(__file__).resolve().parents[2] / 'script/build-script/07-mistake.isolated-deploy-verification.sh'
        for flag in ('--target', '--commit', '--pg-image', '--minio-image', '--mc-image', '--strict-fixture', '--student-enabled-fixture', '--seaweed-image', '--transport-image'):
            with self.subTest(flag=flag):
                result = subprocess.run(['bash', str(launcher), flag], stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=3)
                self.assertEqual(2, result.returncode); self.assertIn(b'requires a value', result.stderr)
    def test_s3_copy_is_forwarded_once_before_lost_response(self):
        calls = []
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_PUT(self):
                calls.append((self.headers['Host'], self.headers['x-amz-copy-source']))
                self.rfile.read(int(self.headers.get('Content-Length', '0')))
                self.send_response(200); self.send_header('Content-Length', '2'); self.end_headers(); self.wfile.write(b'OK')
        server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
        proxy = S3Transport('127.0.0.1:' + str(server.server_port)); proxy.fault = True
        connection = http.client.HTTPConnection(proxy.url, timeout=3)
        try:
            connection.request('PUT', '/owned/target', body=b'', headers={'Host': 'signed-original-host', 'x-amz-copy-source': '/owned/source'})
            self.assertTrue(proxy.event.wait(3)); proxy.release.set()
            with self.assertRaises(http.client.RemoteDisconnected): connection.getresponse()
            self.assertEqual([('signed-original-host', '/owned/source')], calls)
            self.assertEqual({'actual_copy_http': 200, 'response_dropped': True}, proxy.result)
        finally:
            connection.close(); proxy.close(); server.shutdown(); server.server_close(); thread.join()

    def test_actual_copy_candidate_put_response_loss_preserves_bytes(self):
        calls = []
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def do_PUT(self):
                calls.append((self.path, self.rfile.read(int(self.headers.get('Content-Length', '0')))))
                self.send_response(200); self.send_header('Content-Length', '0'); self.end_headers()
        server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        thread = threading.Thread(target=server.serve_forever, daemon=True); thread.start()
        proxy = S3Transport('127.0.0.1:' + str(server.server_port)); proxy.fault = True
        proxy.copy_put_prefixes = ['/mistakes/source-targets/owned-source/']
        connection = http.client.HTTPConnection(proxy.url, timeout=3)
        try:
            connection.request('PUT', '/owned/unrelated', body=b'ordinary')
            response = connection.getresponse(); response.read()
            self.assertEqual(200, response.status); self.assertFalse(proxy.event.is_set())
            candidate = '/owned/mistakes/source-targets/owned-source/attempt/original'
            connection.request('PUT', candidate, body=b'actual-source-bytes')
            self.assertTrue(proxy.event.wait(3)); proxy.release.set()
            with self.assertRaises(http.client.RemoteDisconnected): connection.getresponse()
            self.assertEqual([('/owned/unrelated', b'ordinary'), (candidate, b'actual-source-bytes')], calls)
            self.assertTrue(proxy.events[-1]['candidate_put']); self.assertFalse(proxy.events[-1]['copy'])
            self.assertEqual({'actual_copy_http': 200, 'response_dropped': True}, proxy.result)
        finally:
            connection.close(); proxy.close(); server.shutdown(); server.server_close(); thread.join()


if __name__ == '__main__': unittest.main()
