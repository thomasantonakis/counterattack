#!/usr/bin/env python3
"""Shows a match against The Gaffer while it is played, and keeps the comments written on the page.

Only this computer can open it. The game writes the match (LiveMatchFeed.cs), this only reads it.
Comments are kept next to the match in comments.json. Usage: serve.py [port] [folder of the matches]
"""
import json, os, sys, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

HERE = Path(__file__).resolve().parent
VIEWER = HERE.parents[2] / 'Assets/Resources/CpuLeague/viewer.html'
PATHS = HERE.parents[2] / 'Assets/Resources/shootingpaths/shootingPaths.json'
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 48800
ROOT = Path(sys.argv[2]) if len(sys.argv) > 2 else Path.home() / 'Library/Application Support/Webstar Games Ltd/Counter Attack/LiveMatch'
LONGEST = 20000
lock = threading.Lock()


def newest():
    """The match that started last. The folder names are times."""
    found = sorted(p for p in ROOT.glob('*') if (p / 'match.json').is_file()) if ROOT.is_dir() else []
    return found[-1] if found else None


def read(path, otherwise):
    try:
        return json.loads(path.read_text(encoding='utf-8'))
    except (OSError, ValueError):
        return otherwise


def steps(folder, start):
    try:
        text = (folder / 'steps.jsonl').read_text(encoding='utf-8')
    except OSError:
        return []
    lines = text.split('\n')[:-1]  # The last line may still be being written.
    return [json.loads(line) for line in lines[start:]]


def live(known, start):
    folder = newest()
    if folder is None:
        return {'match': None}
    if folder.name != known:
        start = 0
    now = folder / 'now.json'
    age = time.time() - now.stat().st_mtime if now.exists() else None
    return {'match': folder.name, 'head': read(folder / 'match.json', None), 'from': start, 'steps': steps(folder, start),
            'now': read(now, {}), 'age': age, 'comments': read(folder / 'comments.json', [])}


def comment(body):
    """A new comment, or with 'reply' an answer to the comment with that id."""
    text = str(body.get('text', '')).strip()[:LONGEST]
    folder = ROOT / Path(str(body.get('match', ''))).name
    if not text or not (folder / 'match.json').is_file():
        return None
    with lock:
        path = folder / 'comments.json'
        kept = read(path, [])
        if 'reply' in body:
            entry = next((c for c in kept if c['id'] == body['reply']), None)
            if entry is None:
                return None
            entry['answer'] = text
        else:
            entry = {'id': len(kept) + 1, 'at': time.strftime('%H:%M:%S'), 'text': text,
                     **{key: body.get(key) for key in ('step', 'half', 'clock', 'action', 'note', 'why', 'side')}}
            kept.append(entry)
            print('COMMENT', json.dumps({'match': folder.name, **entry}, ensure_ascii=False), flush=True)
        fresh = path.with_suffix('.new')
        fresh.write_text(json.dumps(kept, ensure_ascii=False, indent=1), encoding='utf-8')
        os.replace(fresh, path)
    return entry


class Page(BaseHTTPRequestHandler):
    def own(self):
        # Another web page in the same browser must not read the match or write comments.
        return self.headers.get('Host') in (f'127.0.0.1:{PORT}', f'localhost:{PORT}')

    def send(self, code, kind, body):
        self.send_response(code)
        self.send_header('Content-Type', kind)
        self.send_header('Content-Length', str(len(body)))
        self.send_header('Cache-Control', 'no-store')
        self.end_headers()
        self.wfile.write(body)

    def json(self, code, content):
        self.send(code, 'application/json', json.dumps(content, ensure_ascii=False).encode())

    def do_GET(self):
        url = urlparse(self.path)
        if not self.own():
            self.json(403, {})
        elif url.path == '/live':
            asked = parse_qs(url.query)
            self.json(200, live(asked.get('match', [''])[0], int(asked.get('from', ['0'])[0])))
        elif url.path == '/paths':
            self.send(200, 'application/json', PATHS.read_bytes())
        elif url.path == '/live.js':
            self.send(200, 'text/javascript; charset=utf-8', (HERE / 'live.js').read_bytes())
        elif url.path in ('/', '/index.html'):
            page = VIEWER.read_text(encoding='utf-8')
            tail = page.rindex("// A league folder has matches.js.")  # The viewer's own way to find matches.
            self.send(200, 'text/html; charset=utf-8', (page[:tail] + '</script>\n<script src="live.js"></script>\n</body>\n</html>\n').encode())
        else:
            self.json(404, {})

    def do_POST(self):
        size = int(self.headers.get('Content-Length') or 0)
        if not self.own() or self.headers.get('Content-Type') != 'application/json' or size > 4 * LONGEST or self.path != '/comment':
            self.json(403, {})
            return
        try:
            body = json.loads(self.rfile.read(size))
        except ValueError:
            body = {}
        saved = comment(body) if isinstance(body, dict) else None
        self.json(200 if saved else 400, saved or {})

    def log_message(self, *args):
        pass


if __name__ == '__main__':
    print(f'Live match page: http://127.0.0.1:{PORT}/  matches: {ROOT}', flush=True)
    ThreadingHTTPServer(('127.0.0.1', PORT), Page).serve_forever()
