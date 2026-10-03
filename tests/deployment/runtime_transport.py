"""Owned production-runtime fault transports. Never log headers, SQL, or payloads."""
import http.client
import http.server
import socket
import socketserver
import ssl
import struct
import threading


def exact(stream, size):
    result = b''
    while len(result) < size:
        more = stream.recv(size - len(result))
        if not more:
            raise EOFError()
        result += more
    return result


class StudentTransport:
    """Normal-CA HTTPS forwards to the actual owned production Student listener."""
    def __init__(self, endpoint, certificate, key):
        self.endpoint = endpoint
        self.fault = None
        self.faults = []
        self.events = []
        owner = self

        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def dispatch(self):
                if self.headers.get('Transfer-Encoding', '').lower() == 'chunked':
                    parts, size = [], 0
                    while True:
                        length = int(self.rfile.readline().split(b';', 1)[0], 16)
                        if length == 0:
                            while self.rfile.readline().strip(): pass
                            break
                        size += length
                        if size > 32 * 1024 * 1024: self.send_error(413); return
                        parts.append(self.rfile.read(length)); self.rfile.read(2)
                    body = b''.join(parts)
                else:
                    size = int(self.headers.get('Content-Length', '0'))
                    if size < 0 or size > 32 * 1024 * 1024: self.send_error(413); return
                    body = self.rfile.read(size)
                matches = lambda value: value and self.command == value['method'] and value['suffix'] in self.path and (not value.get('body_contains') or value['body_contains'].encode() in body) and (not value.get('body_excludes') or value['body_excludes'].encode() not in body)
                fault = next((value for value in owner.faults if matches(value)), owner.fault)
                applies = matches(fault)
                if applies and fault['phase'] == 'before':
                    owner.events.append({'phase': 'before', 'forwarded': False})
                    if not fault.get('persistent'): owner.fault = None
                    self.send_response(503)
                    self.send_header('Content-Length', '0')
                    self.end_headers()
                    return
                connection = http.client.HTTPConnection(owner.endpoint, timeout=45)
                try:
                    headers = {k: v for k, v in self.headers.items() if k.lower() not in ('connection', 'host', 'transfer-encoding', 'content-length')}
                    connection.request(self.command, self.path, body=body, headers=headers)
                    response = connection.getresponse()
                    content = response.read()
                    if applies and fault['phase'] == 'after':
                        owner.events.append({'phase': 'after', 'forwarded': True, 'actual_http': response.status})
                        owner.fault = None
                        self.connection.shutdown(socket.SHUT_RDWR)
                        self.connection.close()
                        return
                    self.send_response(response.status)
                    for name, value in response.getheaders():
                        if name.lower() not in ('transfer-encoding', 'connection', 'content-length'):
                            self.send_header(name, value)
                    self.send_header('Content-Length', str(len(content)))
                    self.end_headers()
                    self.wfile.write(content)
                finally:
                    connection.close()

            do_GET = do_PUT = do_POST = do_DELETE = dispatch

        self.server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        context.load_cert_chain(certificate, key)
        self.server.socket = context.wrap_socket(self.server.socket, server_side=True)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.url = 'https://127.0.0.1:' + str(self.server.server_port)

    def close(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()


class CommitTransport:
    """PostgreSQL packet forwarding with exact owned DB/write/COMMIT fault selection."""
    def __init__(self, endpoint, bind='127.0.0.1', port=0):
        self.endpoint = endpoint
        self.arm = None
        self.event = threading.Event()
        self.result = None
        self.connections = set()
        self.lock = threading.Lock()
        owner = self

        class Handler(socketserver.BaseRequestHandler):
            def handle(self):
                client = self.request
                upstream = socket.create_connection(owner.endpoint, timeout=10)
                upstream.settimeout(None)
                state = {'db': '', 'written': False, 'commit': False, 'pid': None}
                with owner.lock:
                    owner.connections.add((client, upstream))
                def close():
                    for stream in (client, upstream):
                        try: stream.shutdown(socket.SHUT_RDWR)
                        except OSError: pass
                        stream.close()
                try:
                    header = exact(client, 4)
                    startup = exact(client, struct.unpack('!I', header)[0] - 4)
                    if len(startup) == 4:
                        # Owned fixture explicitly uses SSL Mode=Disable. No credential exchange downgrade.
                        raise ValueError('Owned PostgreSQL transport requires explicit SSL Mode=Disable')
                    fields = startup[4:].split(b'\0')
                    for i in range(0, len(fields) - 1, 2):
                        if fields[i] == b'database': state['db'] = fields[i + 1].decode()
                    upstream.sendall(header + startup)
                    def responses():
                        try:
                            while True:
                                head = exact(upstream, 5)
                                payload = exact(upstream, struct.unpack('!I', head[1:])[0] - 4)
                                if head[:1] == b'K': state['pid'] = struct.unpack('!II', payload)[0]
                                fault = owner.arm
                                if fault and state['commit'] and head[:1] == b'C' and payload == b'COMMIT\0' and fault['phase'] == 'after':
                                    owner.result = {'phase': 'after', 'commit_confirmed_by_pg': True, 'backend_pid': state['pid']}
                                    owner.arm = None
                                    owner.event.set()
                                    close()
                                    return
                                client.sendall(head + payload)
                                if head[:1] == b'Z' and payload == b'I': state['written'] = state['commit'] = False
                        except (OSError, EOFError):
                            close()
                    thread = threading.Thread(target=responses, daemon=True)
                    thread.start()
                    while True:
                        head = exact(client, 5)
                        payload = exact(client, struct.unpack('!I', head[1:])[0] - 4)
                        sql = ''
                        if head[:1] == b'Q': sql = payload.rstrip(b'\0').decode(errors='ignore')
                        elif head[:1] == b'P': sql = payload.split(b'\0', 2)[1].decode(errors='ignore')
                        fault = owner.arm
                        if fault and state['db'] == fault['database']:
                            upper = sql.upper().strip()
                            if any(v in upper for v in ('INSERT ', 'UPDATE ', 'DELETE ')) and fault['table'].upper() in upper:
                                state['written'] = True
                            if state['written'] and upper.rstrip(';') == 'COMMIT':
                                state['commit'] = True
                                if fault['phase'] == 'before':
                                    owner.result = {'phase': 'before', 'commit_forwarded': False, 'backend_pid': state['pid']}
                                    owner.arm = None
                                    owner.event.set()
                                    close()
                                    return
                                if fault['phase'] == 'during':
                                    upstream.sendall(head + payload)
                                    owner.result = {'phase': 'during', 'commit_forwarded': True, 'backend_pid': state['pid']}
                                    owner.arm = None
                                    owner.event.set()
                                    continue
                        upstream.sendall(head + payload)
                except (OSError, EOFError, ValueError):
                    pass
                finally:
                    close()
                    with owner.lock: owner.connections.discard((client, upstream))

        class Server(socketserver.ThreadingTCPServer):
            allow_reuse_address = True
            daemon_threads = True
        self.server = Server((bind, port), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.port = self.server.server_address[1]

    def select(self, database, table, phase):
        assert self.arm is None and phase in ('before', 'during', 'after')
        self.result = None
        self.event.clear()
        self.arm = {'database': database, 'table': table, 'phase': phase}

    def close(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()
        with self.lock:
            for pair in tuple(self.connections):
                for stream in pair:
                    try: stream.shutdown(socket.SHUT_RDWR)
                    except OSError: pass
                    stream.close()


class S3Transport:
    """Forward signed requests unchanged; expose only method/status fault evidence."""
    def __init__(self, endpoint):
        self.endpoint = endpoint
        self.fault = False
        self.repeat_copy_fault = False
        self.event = threading.Event()
        self.release = threading.Event()
        self.result = None
        self.events = []
        self.blocked_gets = []
        self.copy_put_prefixes = []
        owner = self
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args): pass
            def dispatch(self):
                if self.command == 'GET' and any(prefix in self.path for prefix in owner.blocked_gets):
                    owner.events.append({'method': 'GET', 'status': 503, 'copy': False, 'forwarded': False})
                    self.send_response(503); self.send_header('Content-Length', '0'); self.end_headers(); return
                if self.headers.get('Transfer-Encoding', '').lower() == 'chunked':
                    chunks, size = [], 0
                    while True:
                        length = int(self.rfile.readline().split(b';', 1)[0], 16)
                        if length == 0:
                            while self.rfile.readline().strip(): pass
                            break
                        size += length
                        if size > 32 * 1024 * 1024: self.send_error(413); return
                        chunks.append(self.rfile.read(length)); self.rfile.read(2)
                    data = b''.join(chunks)
                else:
                    size = int(self.headers.get('Content-Length', '0'))
                    if size > 32 * 1024 * 1024: self.send_error(413); return
                    data = self.rfile.read(size)
                headers = {k: v for k, v in self.headers.items() if k.lower() not in ('connection', 'transfer-encoding', 'content-length')}
                connection = http.client.HTTPConnection(owner.endpoint, timeout=45)
                try:
                    connection.request(self.command, self.path, body=data, headers=headers)
                    response = connection.getresponse(); content = response.read()
                    server_copy = 'x-amz-copy-source' in self.headers
                    candidate_put = self.command == 'PUT' and any(prefix in self.path for prefix in owner.copy_put_prefixes)
                    owner.events.append({'method': self.command, 'status': response.status, 'copy': server_copy, 'candidate_put': candidate_put})
                    if owner.fault and self.command == 'PUT' and (server_copy or candidate_put) and response.status == 200:
                        owner.fault = owner.repeat_copy_fault
                        owner.result = {'actual_copy_http': response.status, 'response_dropped': True}
                        owner.event.set(); owner.release.wait(40)
                        self.connection.shutdown(socket.SHUT_RDWR); self.connection.close(); return
                    self.send_response(response.status)
                    for k, v in response.getheaders():
                        if k.lower() not in ('connection', 'transfer-encoding', 'content-length'): self.send_header(k, v)
                    self.send_header('Content-Length', response.getheader('Content-Length', '0') if self.command == 'HEAD' else str(len(content))); self.end_headers(); self.wfile.write(content)
                finally: connection.close()
            do_GET = do_PUT = do_POST = do_DELETE = do_HEAD = dispatch
        self.server = http.server.ThreadingHTTPServer(('127.0.0.1', 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True); self.thread.start()
        self.url = '127.0.0.1:' + str(self.server.server_port)
    def close(self):
        self.release.set(); self.server.shutdown(); self.server.server_close(); self.thread.join()
