"""Deterministic loopback-only object server. No access logs or external requests."""
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import hashlib
import re
import threading
import time

def block(index):
    return hashlib.shake_256(b'relay-lab-v1/' + index.to_bytes(8, 'little')).digest(65536)

@contextmanager
def serve(mib, latency_ms=0, kib_per_second=0, *, timeline=None, before_response=None, streaming=False, connections=None):
    size = mib * 1048576
    if streaming:
        checksum = hashlib.sha256()
        for i in range(16 * mib):
            checksum.update(block(i))
        digest = checksum.hexdigest()
    else:
        payload = b''.join(block(i) for i in range(16 * mib))
        digest = hashlib.sha256(payload).hexdigest()

    def chunk(pos, end):
        if not streaming:
            return memoryview(payload)[pos:end]
        index, offset = divmod(pos, 65536)
        data = block(index)
        if offset + end - pos > len(data):
            data += block(index + 1)
        return data[offset:offset + end - pos]
    requests = []
    class Handler(BaseHTTPRequestHandler):
        protocol_version = 'HTTP/1.1'
        def log_message(self, *args):
            pass

        def handle(self):
            # Short-lived benchmark clients close idle HTTP/1.1 connections.
            try:
                super().handle()
            except (ConnectionResetError, BrokenPipeError, ConnectionAbortedError):
                pass

        def do_HEAD(self):
            if self.path != '/range':
                self.send_error(404)
                return
            self.send_response(200)
            self.send_header('Content-Length', str(size))
            self.send_header('Accept-Ranges', 'bytes')
            self.send_header('ETag', '"lab-v1"')
            self.end_headers()

        def do_GET(self):
            path = self.path
            interval = self.headers.get('Range')
            if timeline is not None:
                timeline.append((path, interval, time.perf_counter()))
            requests.append((path, interval))
            if connections is not None:
                connections.add(self.client_address)
            if before_response is not None:
                before_response(path,interval)
            time.sleep(latency_ms / 1000)
            if path in ('/broken-once','/broken-changed','/broken-twice','/broken-budget'):
                if interval == 'bytes=0-1048575':
                    path = '/503' if path=='/broken-budget' and requests.count((path,interval))==1 else '/drop'
                elif interval == 'bytes=524288-1048575':
                    path = {'/broken-changed':'/changed','/broken-twice':'/drop'}.get(path,'/range')
                else:
                    path='/range'
            if path in ('/retry429','/retry503'):
                if sum(p==path for p,_ in requests)==1:
                    path='/'+path[-3:]
                else:
                    path='/range'
            if path in ('/429', '/503', '/401', '/redirect'):
                self.send_response(302 if path == '/redirect' else int(path[1:]))
                if path == '/redirect':
                    self.send_header('Location', '/range')
                elif path == '/401':
                    self.send_header('WWW-Authenticate', 'Basic realm="local fixture"')
                else:
                    self.send_header('Retry-After', '1')
                self.send_header('Content-Length', '0')
                self.end_headers()
                return
            if path not in ('/range','/ignore','/wrong','/changed','/drop','/full-after-probe','/slow','/weak','/bad-probe','/odd','/uneven','/short-header'):
                self.send_error(404)
                return
            n = size - (13 if path=='/odd' else 0)
            a, b = 0, n - 1
            partial = interval and path != '/ignore' and not (
                path == '/full-after-probe' and interval != 'bytes=0-0')
            if partial:
                if interval.endswith('-') and path == '/range':
                    interval += str(n-1)
                m = re.fullmatch(r'bytes=(\d+)-(\d+)', interval)
                if not m or not (0 <= int(m[1]) <= int(m[2]) < n):
                    self.send_error(416)
                    return
                a, b = map(int, m.groups())
            changed = path == '/changed' and interval != 'bytes=0-0'
            self.send_response(206 if partial else 200)
            self.send_header('Accept-Ranges','bytes' if partial else 'none')
            self.send_header('ETag', 'W/"weak"' if path=='/weak' else '"new"' if changed else '"lab-v1"')
            if partial:
                start = a + int((path == '/wrong' and b > 0) or path=='/bad-probe')
                self.send_header('Content-Range', f'bytes {start}-{b}/{n}')
            self.send_header('Content-Length', str(b-a+1-int(path=='/short-header' and b>a)))
            self.end_headers()
            if path == '/drop' and b > a:
                b = a + (b-a)//2
                self.close_connection = True
            try:
                for pos in range(a,b+1,65536):
                    data = chunk(pos, min(pos+65536,b+1))
                    if kib_per_second:
                        time.sleep(len(data)/(kib_per_second*1024))
                    if path=='/uneven' and a==0 and b>0:
                        time.sleep(.025)
                        if timeline is not None and pos+len(data)==b+1:
                            timeline.append((path,'finished-first',time.perf_counter()))
                    if path == '/slow':
                        time.sleep(.025)
                    self.wfile.write(bytes(reversed(data)) if changed else data)
            except OSError:
                self.close_connection = True

    with ThreadingHTTPServer(('127.0.0.1',0), Handler) as server:
        worker = threading.Thread(target=server.serve_forever,daemon=True)
        worker.start()
        try:
            yield f'http://127.0.0.1:{server.server_port}', digest, requests
        finally:
            server.shutdown()
            worker.join()
