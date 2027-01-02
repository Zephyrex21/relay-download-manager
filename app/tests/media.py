"""Exercise packaged media jobs against an isolated loopback fixture."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import os, shutil, struct, subprocess, sys, tempfile, threading, time
from windows_compiler import compiler

app = Path(__file__).resolve().parents[1]
arch = 'arm64' if '--arm64' in sys.argv else 'x86' if '--x86' in sys.argv else 'x64'
binary = app if arch == 'x64' else app / 'bin' / arch
packet = b'\x47\x1f\xff\x10' + bytes(184)
ts = packet * 32

def box(kind, body):
    return struct.pack('>I4s', 8 + len(body), kind) + body

init = box(b'ftyp', b'isom' + bytes(4)) + box(b'moov', bytes(8))
fragment = box(b'moof', bytes(8)) + box(b'mdat', bytes(128))
playlist = '#EXTM3U\n#EXT-X-PLAYLIST-TYPE:VOD\n#EXTINF:1,\ns1.ts\n#EXTINF:1,\ns2.ts\n#EXT-X-ENDLIST\n'
mpd = '''<MPD xmlns="urn:mpeg:dash:schema:mpd:2011" type="static">
<Period><AdaptationSet mimeType="video/mp4"><Representation id="fixture">
<SegmentList><Initialization sourceURL="init.mp4"/><SegmentURL media="segment.m4s"/></SegmentList>
</Representation></AdaptationSet></Period></MPD>'''
inherited = mpd.replace('<Representation id="fixture">\n', '').replace('</Representation>', '<Representation id="fixture"/>')
variants = mpd.replace('<Representation id="fixture">', '<Representation id="low" bandwidth="500000">'
    '<SegmentList><Initialization sourceURL="init.mp4"/><SegmentURL media="unused.m4s"/>'
    '</SegmentList></Representation><Representation id="high" bandwidth="2000000">')
hits = dict(revalidated=0, segment2=0)
payloads = {
    '/vod.m3u8': playlist, '/space.m3u8': playlist, '/item.mpd': mpd,
    '/path-id.m3u8': playlist.replace('s1.ts','segment-1').replace('s2.ts','segment-2'),
    '/bad-path-id.m3u8': playlist.replace('s1.ts','bad-segment').replace('s2.ts','segment-2'),
    '/segment-1': ts, '/segment-2': ts, '/bad-segment': fragment,
    '/inherited.mpd': inherited,
    '/variants.mpd': variants,
    '/unsafe-variant.mpd': variants.replace('unused.m4s', 'https://example.invalid/forbidden.m4s'),
    '/invalid-bandwidth.mpd': variants.replace('bandwidth="500000"', 'bandwidth="0"'),
    '/ambiguous-list.mpd': inherited.replace('</SegmentList>', '</SegmentList><SegmentList/>'),
    '/external-list.mpd': inherited.replace('segment.m4s', 'http://127.0.0.1:1/forbidden.m4s'),
    '/revision.m3u8': playlist.replace('s1.ts','revision.ts').replace('s2.ts','revision-tail.ts'),
    '/revision.ts': ts, '/revision-tail.ts': ts, '/encrypted.m3u8': playlist.replace('#EXTINF:1,', '#EXT-X-KEY:METHOD=AES-128,URI="key"\n#EXTINF:1,', 1),
    '/external.m3u8': playlist.replace('s1.ts','http://127.0.0.1:1/forbidden.ts'),
    '/live.m3u8': playlist.replace('#EXT-X-ENDLIST\n',''),
    '/coded.mpd': mpd.replace('<Representation','<ContentProtection/><Representation'),
    '/bad-fragment.mpd': mpd.replace('segment.m4s','bad.m4s'),
    '/s1.ts': ts, '/s2.ts': ts, '/init.mp4': init, '/segment.m4s': fragment, '/bad.m4s': fragment[:-1],
}
class Fixture(BaseHTTPRequestHandler):
    root = None
    def log_message(self,*args):
        pass
    def do_GET(self):
        if self.path == '/redirect.m3u8':
            self.send_response(302); self.send_header('Location','/vod.m3u8'); self.end_headers()
            return
        if self.path == '/expired.m3u8':
            self.send_error(403)
            return
        if self.path not in payloads:
            self.send_error(404)
            return
        if self.path == '/s1.ts' and self.headers.get('If-None-Match') == '"first-v1"':
            hits['revalidated'] += 1
            self.send_response(304); self.send_header('ETag','"first-v1"'); self.end_headers()
            return
        if self.path == '/s2.ts':
            hits['segment2'] += 1
            if hits['segment2'] <= 2:
                time.sleep(.5)
                self.send_response(503); self.end_headers()
                return
        data = payloads[self.path]
        marker = self.root/'change-segment'
        revision = marker.read_text() if self.path == '/revision.ts' and marker.exists() else ''
        if self.path == '/revision-tail.ts':
            time.sleep(1.0)
        if revision == 'new version':
            data = ts[::-1]
        if revision == 'wrong checksum':
            data = ts[:-1] + b'\x08'
        if isinstance(data,str):
            data = data.encode('utf-8')
        self.send_response(200)
        self.send_header('Content-Type','application/octet-stream')
        self.send_header('Content-Length',str(len(data)))
        if self.path == '/s1.ts':
            self.send_header('ETag','"first-v1"')
        if self.path == '/revision.ts':
            self.send_header('ETag','"revision-2"' if revision == 'new version' else '"revision-1"')
        self.end_headers()
        try:
            self.wfile.write(data)
        except OSError:
            pass

with tempfile.TemporaryDirectory() as work, ThreadingHTTPServer(('127.0.0.1',0),Fixture) as server:
    root = Path(work).resolve()
    Fixture.root = root
    shutil.copyfile(binary/'Relay.exe',root/'Relay.exe')
    (root/'expected.ts').write_bytes(ts*2)
    (root/'expected.mp4').write_bytes(init+fragment)
    subprocess.run([*compiler(app,arch=='arm64'),'/nologo','/platform:'+arch,'/out:media.exe','/r:Relay.exe',app/'tests/Media.cs'],
                   cwd=root,check=True)
    if '--ffmpeg-only' not in sys.argv:
        threading.Thread(target=server.serve_forever,daemon=True).start()
        try:
            subprocess.run([root/'media.exe',root,f'http://127.0.0.1:{server.server_port}'],cwd=root,check=True,timeout=80)
            assert hits['revalidated']==1 and hits['segment2']>=3,hits
        finally:
            server.shutdown()
    decoder = os.environ.get('RELAY_TEST_MEDIA_FFMPEG')
    if '--ffmpeg-only' in sys.argv and (not decoder or arch == 'arm64'):
        raise SystemExit('Set RELAY_TEST_MEDIA_FFMPEG on supported Windows first.')
    if decoder and arch != 'arm64':
        def ffmpeg(*args):
            subprocess.run([decoder,'-nostdin','-v','error','-xerror',*args],cwd=root,timeout=30,check=True)
        video = ('-f','lavfi','-i','color=c=blue:s=160x120:r=8:d=1')
        audio = ('-f','lavfi','-i','sine=frequency=400:sample_rate=44100:duration=1')
        ffmpeg(*video,'-c:v','libx264','video.mp4')
        ffmpeg(*audio,'-c:a','aac','audio.mp4')
        ffmpeg(*video,*audio,'-c:v','libx264','-c:a','aac','-f','mpegts','codec.ts')
        subprocess.run([root/'media.exe',root,'-',decoder],cwd=root,timeout=45,check=True)
        for name in ('merged.mp4','remux.mkv'):
            ffmpeg('-i',name,'-map','0:v:0','-map','0:a:0','-f','null','-')
        ffmpeg('-i','audio.m4a','-map','0:a:0','-f','null','-')
        print('PASS pinned FFmpeg merges video and audio, remuxes MPEG-TS, and converts AAC output')
