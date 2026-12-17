"""Serve only the draft review assets and shared web assets on loopback; no app writes."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit, unquote
import argparse, mimetypes

review = Path(__file__).resolve().parent
web = review.parents[2] / 'src' / 'Hosts' / 'GameKnights.Web' / 'wwwroot'

class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        path = unquote(urlsplit(self.path).path)
        if path == '/':
            self.send_response(302)
            self.send_header('Location', '/review/index.html')
            self.end_headers()
            return
        if path.startswith('/review/'):
            allowed, relative = review, path[len('/review/'):]
        elif path.startswith('/app/'):
            allowed, relative = web, path[len('/app/'):]
        else:
            self.send_error(404)
            return
        target = (allowed / relative).resolve()
        if not target.is_relative_to(allowed) or not target.is_file() or target.suffix == '.py':
            self.send_error(404)
            return
        body = target.read_bytes()
        self.send_response(200)
        self.send_header('Content-Type', mimetypes.guess_type(target.name)[0] or 'application/octet-stream')
        self.send_header('Content-Length', str(len(body)))
        self.send_header('Cache-Control', 'no-store')
        self.send_header('X-Content-Type-Options', 'nosniff')
        self.end_headers()
        self.wfile.write(body)

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--port', type=int, default=5193)
    args = parser.parse_args()
    print(f'DRAFT review: http://127.0.0.1:{args.port}/review/index.html', flush=True)
    ThreadingHTTPServer(('127.0.0.1', args.port), Handler).serve_forever()
