"""Disposable Docker upstreams; no host firewall changes or shared services."""
import base64, http.server, json, threading
class Upstream(http.server.BaseHTTPRequestHandler):
    def log_message(self,*_args):pass
    def do_GET(self):self.respond()
    def do_POST(self):self.respond()
    def do_PUT(self):self.respond()
    def respond(self):
        body=self.rfile.read(int(self.headers.get('Content-Length','0')))
        if self.path.split('?')[0] in ('/health/live','/health'):
            payload=b'Healthy';status=200
        elif self.path.startswith('/spa'):
            payload=b'<html><body>ruoyu-trusted-tls-fixture</body></html>';status=200
        else:
            payload=json.dumps({'method':self.command,'path':self.path,'body':base64.b64encode(body).decode(),'headers':dict(self.headers),'origin':self.server.origin}).encode();status=201
        self.send_response(status)
        self.send_header('Set-Cookie','fixture=cookie_response_canary; Path=/; HttpOnly; Secure; SameSite=Lax')
        self.send_header('Content-Security-Policy',"default-src 'self'")
        self.send_header('Referrer-Policy','no-referrer')
        self.send_header('Content-Length',str(len(payload)))
        self.end_headers();self.wfile.write(payload)

if __name__ == "__main__":
    servers=[]
    for port, origin in ((19889, "identity"), (19890, "callback")):
        server=http.server.ThreadingHTTPServer(("0.0.0.0", port),Upstream);server.origin=origin
        threading.Thread(target=server.serve_forever,daemon=True).start();servers.append(server)
    threading.Event().wait()
