"""Local-only callback relay for VNPAY Sandbox; no external dependencies."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from http.client import HTTPConnection
from urllib.parse import urlsplit

ALLOWED = {"/Payment/Ipn", "/Payment/Return"}

class Relay(BaseHTTPRequestHandler):
    def log_message(self, *args):
        # Avoid writing signed query strings to the terminal.
        pass

    def do_GET(self):
        try:
            target = urlsplit(self.path)
        except ValueError:
            self.send_error(400)
            return
        if target.scheme or target.netloc or target.path not in ALLOWED or len(self.path) > 8192:
            self.send_error(404)
            return
        conn = HTTPConnection("127.0.0.1", 5080, timeout=25)
        try:
            conn.request("GET", self.path, headers={"Accept": "application/json, text/html"})
            response = conn.getresponse()
            data = response.read(65537)
            if len(data) > 65536:
                self.send_error(502)
                return
            self.send_response(response.status)
            for name in ("Content-Type", "Location"):
                value = response.getheader(name)
                if value:
                    self.send_header(name, value)
            self.send_header("Cache-Control", "no-store")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
        except OSError:
            self.send_error(502, "Gifter localhost unavailable")
        finally:
            conn.close()

if __name__ == "__main__":
    print("VNPAY callback relay: http://127.0.0.1:5081 -> Gifter :5080 (only IPN/Return)")
    ThreadingHTTPServer(("127.0.0.1", 5081), Relay).serve_forever()
