#!/usr/bin/env python3
"""Serves a folder of league replays to this computer only, and keeps the notes made on its page in marks.json there.

Usage: serve_review.py <port> <folder>
"""
import json, os, sys, threading, time
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

PORT, FOLDER = int(sys.argv[1]), Path(sys.argv[2]).resolve()
LONGEST = 1_000_000
lock = threading.Lock()


class Page(SimpleHTTPRequestHandler):
    def own(self):
        # Another web page in the same browser must not read the replays or write notes.
        return self.headers.get('Host') in (f'127.0.0.1:{PORT}', f'localhost:{PORT}')

    def do_GET(self):
        super().do_GET() if self.own() else self.send_error(403)

    def do_POST(self):
        size = int(self.headers.get('Content-Length') or 0)
        if not self.own() or self.headers.get('Content-Type') != 'application/json' or self.path != '/marks' or size > LONGEST:
            self.send_error(403)
            return
        try:
            changed = json.loads(self.rfile.read(size))
            assert isinstance(changed, dict)
        except (ValueError, AssertionError):
            self.send_error(400)
            return
        with lock:
            path = FOLDER / 'marks.json'
            kept = json.loads(path.read_text(encoding='utf-8')) if path.exists() else {}
            for key, mark in changed.items():
                old = kept.get(key, {})
                if {k: v for k, v in old.items() if k != 'saved'} == mark:
                    continue
                kept[key] = {**mark, 'saved': time.strftime('%Y-%m-%d %H:%M:%S')}
                print('NOTE', key, json.dumps(mark, ensure_ascii=False), flush=True)
            fresh = path.with_suffix('.new')
            fresh.write_text(json.dumps(kept, ensure_ascii=False, indent=1), encoding='utf-8')
            os.replace(fresh, path)
        self.send_response(204)
        self.end_headers()

    def end_headers(self):
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def log_message(self, *args):
        pass


if __name__ == '__main__':
    print(f'http://127.0.0.1:{PORT}/index.html shows {FOLDER}', flush=True)
    ThreadingHTTPServer(('127.0.0.1', PORT), partial(Page, directory=str(FOLDER))).serve_forever()
