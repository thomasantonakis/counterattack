#!/usr/bin/env python3
"""One page for the replays of every league, for this computer only. Notes made on it are kept in marks.json in the league's folder.

Usage: serve_review.py <port> <folder with one folder per league>
Open http://127.0.0.1:<port>/ once. The page refreshes itself when viewer.html changes and stays on the same match and action.
Notes made earlier on a page that was opened as a file are only in the browser: open carry.html from the folder once to bring them over.
"""
import json, os, re, secrets, sys, threading, time
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

PORT, FOLDER = int(sys.argv[1]), Path(sys.argv[2]).resolve()
VIEWER = Path(__file__).resolve().parents[3] / 'Assets/Resources/CpuLeague/viewer.html'
PATHS = VIEWER.parents[1] / 'shootingpaths/shootingPaths.json'
LONGEST, FEWEST = 4_000_000, 5
TOKEN = secrets.token_hex(16)
lock = threading.Lock()
known = {}

CARRY = '''<!doctype html><meta charset="utf-8"><title>CPU league</title><p>Bringing your comments over…</p>
<form method="post" action="http://127.0.0.1:%d/carry"><input type="hidden" name="token" value="%s"><input type="hidden" name="notes"></form>
<script>
const notes = {};
for (let i = 0; i < localStorage.length; i++) { const k = localStorage.key(i); if (/^cpu-(league|match):/.test(k)) notes[k] = localStorage.getItem(k); }
document.forms[0].notes.value = JSON.stringify(notes); document.forms[0].submit();
</script>
''' % (PORT, TOKEN)


def leagues():
    found = []
    for path in FOLDER.glob('*/matches.js'):
        stamp = path.stat().st_mtime
        if known.get(path, (0,))[0] != stamp:
            text = path.read_text(encoding='utf-8')
            try:
                matches = [m for s in json.loads(text[text.index('{'):text.rindex('}') + 1])['seasons'] for m in s['matches']]
            except (ValueError, KeyError):
                continue  # The league is writing it right now.
            froze = sum(m['state'] == 'froze' or any(f['kind'] in ('froze', 'circles') for f in m.get('flags') or []) for m in matches)
            known[path] = stamp, sum(bool(m.get('replay')) for m in matches), froze
        stamp, count, froze = known[path]
        if count >= FEWEST:
            found.append({'name': path.parent.name, 'matches': count, 'froze': froze, 'at': stamp})
    return sorted(found, key=lambda x: -x['at'])


def keep(league, changed, replace=True):
    """Writes the notes that are new. Notes that came another way are never replaced by older ones."""
    with lock:
        path, new = league / 'marks.json', 0
        kept = json.loads(path.read_text(encoding='utf-8')) if path.exists() else {}
        for key, mark in changed.items():
            old = kept.get(key)
            if not isinstance(mark, dict) or old is not None and (not replace or {k: v for k, v in old.items() if k != 'saved'} == mark):
                continue
            kept[key] = {**mark, 'saved': time.strftime('%Y-%m-%d %H:%M:%S')}
            new += 1
            print('NOTE', league.name, key, json.dumps(mark, ensure_ascii=False), flush=True)
        if new:
            fresh = path.with_suffix('.new')
            fresh.write_text(json.dumps(kept, ensure_ascii=False, indent=1), encoding='utf-8')
            os.replace(fresh, path)
        return new


class Page(SimpleHTTPRequestHandler):
    def own(self):
        # Another web page in the same browser must not read the replays or write notes.
        return self.headers.get('Host') in (f'127.0.0.1:{PORT}', f'localhost:{PORT}')

    def reply(self, body, kind):
        self.send_response(200)
        self.send_header('Content-Type', kind + '; charset=utf-8')
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def go(self, league):
        self.send_response(303)
        self.send_header('Location', f'/{league}/index.html')
        self.end_headers()

    def do_GET(self):
        path = urlsplit(self.path).path
        if not self.own() or path.endswith('carry.html'):
            self.send_error(403)
        elif path == '/':
            noted = sorted(FOLDER.glob('*/marks.json'), key=lambda p: -p.stat().st_mtime)
            self.go(noted[0].parent.name if noted else leagues()[0]['name'])
        elif path == '/version':
            self.reply(str(VIEWER.stat().st_mtime_ns).encode(), 'text/plain')
        elif path == '/paths':
            self.reply(PATHS.read_bytes(), 'application/json')
        elif path == '/leagues.json':
            self.reply(json.dumps(leagues()).encode(), 'application/json')
        elif re.fullmatch(r'/[\w-]+/(index\.html)?', path) and (FOLDER / path.split('/')[1] / 'matches.js').exists():
            self.reply(VIEWER.read_bytes(), 'text/html')
        elif path.endswith('/marks.json') and not (FOLDER / path.lstrip('/')).exists():
            self.reply(b'{}', 'application/json')
        else:
            super().do_GET()

    def do_POST(self):
        size = int(self.headers.get('Content-Length') or 0)
        body = self.rfile.read(size) if self.own() and size <= LONGEST else None
        league = re.fullmatch(r'/([\w-]+)/marks', self.path)
        try:
            if body is None:
                self.send_error(403)
            elif league and self.headers.get('Content-Type') == 'application/json' and (FOLDER / league[1] / 'matches.js').exists():
                changed = json.loads(body)
                assert isinstance(changed, dict)
                keep(FOLDER / league[1], changed)
                self.send_response(204)
                self.end_headers()
            elif self.path == '/carry':
                form = parse_qs(body.decode('utf-8'), max_num_fields=4)
                if not secrets.compare_digest(form.get('token', [''])[0], TOKEN):
                    self.send_error(403)
                    return
                most, where = 0, None
                for store, text in json.loads(form['notes'][0]).items():
                    kind, _, place = store.partition(':')
                    folder, marks = FOLDER / Path(place).name, json.loads(text)
                    if kind == 'cpu-league' and (folder / 'matches.js').exists():
                        new = keep(folder, marks, replace=False)
                        print('CARRIED', folder.name, len(marks), 'notes,', new, 'new', flush=True)
                        if new > most:
                            most, where = new, folder.name
                    else:
                        print('ELSEWHERE', store, text, flush=True)
                if where:
                    self.go(where)
                else:
                    self.send_response(303)
                    self.send_header('Location', '/')
                    self.end_headers()
            else:
                self.send_error(403)
        except (ValueError, AssertionError, KeyError, UnicodeDecodeError):
            self.send_error(400)

    def end_headers(self):
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def log_message(self, *args):
        pass


if __name__ == '__main__':
    (FOLDER / 'carry.html').write_text(CARRY, encoding='utf-8')
    os.chmod(FOLDER / 'carry.html', 0o600)
    print(f'http://127.0.0.1:{PORT}/ shows {FOLDER}', flush=True)
    ThreadingHTTPServer(('127.0.0.1', PORT), partial(Page, directory=str(FOLDER))).serve_forever()
