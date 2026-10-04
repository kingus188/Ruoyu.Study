#!/usr/bin/env python3
"""Owned network PG fault transport control; no SQL, credentials or headers logged."""
import http.server
import json
import os
import secrets
import signal
from runtime_transport import CommitTransport

proxy = CommitTransport((os.environ['OWNED_PG_HOST'], 5432), bind='0.0.0.0', port=5433)
control = os.environ['OWNED_CONTROL']


class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self, *args): pass
    def dispatch(self):
        if not secrets.compare_digest(self.headers.get('Authorization', ''), 'Bearer ' + control):
            self.send_response(401); self.send_header('Content-Length', '0'); self.end_headers(); return
        if self.command == 'GET' and self.path == '/event':
            value = {'event': proxy.event.is_set(), 'result': proxy.result}
        elif self.command == 'POST' and self.path in ('/select', '/cancel'):
            length = int(self.headers.get('Content-Length', '0'))
            if not 0 <= length <= 4096: self.send_error(413); return
            body = json.loads(self.rfile.read(length) or b'{}')
            if self.path == '/select':
                database, table, phase = (body[k] for k in ('database', 'table', 'phase'))
                if not database.startswith('runtime_') or table not in ('mistake_item', 'source_handoff_receipt') or phase not in ('before', 'during', 'after'):
                    self.send_error(400); return
                proxy.select(database, table, phase)
            else: proxy.arm = None
            value = {'ok': True}
        else: self.send_error(404); return
        data = json.dumps(value).encode()
        self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(data))); self.end_headers(); self.wfile.write(data)
    do_GET = do_POST = dispatch


server = http.server.ThreadingHTTPServer(('0.0.0.0', 8089), Handler)
# SIGTERM exits the owned process; Docker retains no durable product facts here.
signal.signal(signal.SIGTERM, lambda *_: (_ for _ in ()).throw(SystemExit(0)))
try: server.serve_forever()
finally: server.server_close(); proxy.close()
