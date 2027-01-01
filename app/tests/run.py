import http.server, tempfile, pathlib, threading, subprocess, time, re, os, sys
root=pathlib.Path(__file__).resolve().parents[1]
payload=bytes(range(251))*13000
big=payload*4
seen=[]
class Handler(http.server.BaseHTTPRequestHandler):
    def log_message(self,*args): pass
    def do_GET(self):
        changed=self.path=='/changed' and (folder/'switch').exists()
        if self.path in ('/limited-once','/wait','/long-wait'):
            marker=folder/self.path[1:]
            if not marker.exists() or self.path!='/limited-once':
                marker.touch()
                self.send_response(429)
                self.send_header("Retry-After",{'/limited-once':'2','/wait':'8','/long-wait':'120'}[self.path])
                self.end_headers()
                return
        if self.path=='/signin':
            self.send_response(200);self.send_header("Content-Type","text/html; charset=utf-8");self.end_headers()
            self.wfile.write(b'<html>Sign in to continue</html>');return
        if self.path=='/404':
            self.send_error(404);return
        if self.path=='/redirect':
            self.send_response(302);self.send_header('Location','/final-location');self.end_headers();return
        data=payload[::-1] if changed or self.path=='/impostor' else payload
        if self.path.startswith('/trial-'): data=payload[:262144]
        if self.path=='/tone.wav':
            import struct
            data=struct.pack('<4sI4s4sIHHIIHH4sI',b'RIFF',1636,b'WAVE',b'fmt ',16,1,1,8000,16000,2,16,b'data',1600)+bytes(1600)
        if self.path=='/empty': data=b''
        if self.path.startswith('/bench'): data=big
        if self.path=='/large': data=big+big
        r=self.headers.get("Range")
        if self.path=='/refuse-range' and r:
            self.send_error(416);return
        start,end=0,len(data)-1
        partial=r and self.path not in ('/plain','/unknown') and len(data)>0
        if partial:
            start,end=map(int,re.fullmatch(r'bytes=(\d+)-(\d+)',r).groups())
            seen.append((self.path,start,end))
            self.send_response(206)
            offset=start+int(self.path=='/bad' and end>0)
            self.send_header("Content-Range",f"bytes {offset}-{end}/{len(data)}")
        else: self.send_response(200)
        self.send_header('Last-Modified','Sun, 06 Nov 1994 08:49:37 GMT')
        self.send_header('ETag','"new"' if changed else '"test"')
        if self.path!='/unknown': self.send_header('Content-Length',str(end-start+1))
        self.end_headers()
        try:
            for i in range(start,end+1,16384):
                self.wfile.write(data[i:min(i+16384,end+1)])
                if self.path.startswith('/slow') or self.path=='/changed': time.sleep(.014)
                if self.path.startswith('/bench') and start==0 and end>0: time.sleep(.009)
                if self.path=='/drop' and start==0 and i>80000: return
        except OSError: pass
with tempfile.TemporaryDirectory() as tmp:
    # Windows runners may return a short USERPR~1 path while FileInfo
    # expands the same path during relinking. Use one canonical test root.
    folder=pathlib.Path(tmp).resolve()
    tmp=str(folder)
    (folder/'fixture').write_bytes(payload)
    (folder/'big').write_bytes(big)
    server=http.server.ThreadingHTTPServer(('127.0.0.1',0),Handler)
    threading.Thread(target=server.serve_forever,daemon=True).start()
    url='http://127.0.0.1:'+str(server.server_port)
    csc=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    arch='x86' if '--x86' in sys.argv else 'x64'
    binary=root/'bin/x86' if arch=='x86' else root
    exe=folder/'check.exe'
    bridge=[root/'Release.cs',root/'Features.cs',root/'Rules.cs',root/'Recovery.cs','/r:System.Web.Extensions.dll',root/'BrowserBridge.cs']+['/resource:'+str(x)+',Browser.'+x.name for x in (root/'Browser').iterdir() if x.is_file()]
    sources=[*bridge,root/'Engine.cs',root/'MediaTransfer.cs']
    if '--release' in sys.argv:
        import shutil
        shutil.copyfile(binary/'Relay.exe',folder/'Relay.exe')
        # Engine and transfer code come from the packaged executable. Link the
        # internal browser fixture separately to keep its interface non-public.
        sources=[root/'Release.cs','/r:'+str(folder/'Relay.exe'),'/r:System.Web.Extensions.dll',root/'BrowserBridge.cs']
        sources+=['/resource:'+str(x)+',Browser.'+x.name for x in (root/'Browser').iterdir() if x.is_file()]
    if '--visual' not in sys.argv: subprocess.run([csc,'/nologo','/platform:'+arch,'/out:'+str(exe),*sources,root/'tests/Check.cs'],check=True)
    import ftp_fixture
    ftp=ftp_fixture.start(payload)
    if '--stress' in sys.argv: os.environ['RELAY_TRIALS']='100'
    if '--visual' not in sys.argv: subprocess.run([exe,tmp,url,'ftp://127.0.0.1:'+str(ftp.server_address[1])+'/sample.dat'],check=True,timeout=300)
    ftp.shutdown()
    if '--visual' not in sys.argv: assert any(p=='/slow' and a>0 and a not in [len(payload)*n//4 for n in range(4)] for p,a,b in seen)
    if '--visual' not in sys.argv:
        print('PASS resumed from non-boundary offset')
        if '--stress' in sys.argv:
            for i in range(100):
                ranges=[(a,b) for p,a,b in seen if p=='/trial-'+str(i) and b>0]
                assert all(a>=65536 for a,b in ranges), (i,ranges)
            print('PASS 100 trials never re-requested a completed range')
        assert (folder/'Other'/'large:Zone.Identifier').read_text().strip().endswith('ZoneId=3')
        print('PASS internet zone marker')
    if '--ui' in sys.argv:
        app=folder/'desktop-check.exe'
        if '--stable94' in sys.argv:
            bridge.append('/define:RELAY_STABLE94')
        if '--hyperion-ui' in sys.argv:
            import shutil
            worker=root/'bin/sample'/arch
            bridge.extend(['/define:HYPERION',worker/'Identity.cs',root/'HyperionBridge.cs'])
            shutil.copyfile(worker/'Relay.Hyperion.exe',folder/'Relay.Hyperion.exe')
        extra=['/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',root/'Home.cs',root/'RulePanel.cs',root/'Monitor.cs',root/'Surface.cs',root/'Glyphs.cs',root/'Settings.cs',root/'Workspace.cs',root/'Personalize.cs',root/'Panels.cs',root/'Guide.cs']
        extra+=['/resource:'+str(x)+',Guide.'+x.name for x in (root/'Guide').glob('*.png')]
        refs=['/r:'+str(csc.parent/'WPF'/(name+'.dll')) for name in ('PresentationCore','PresentationFramework','WindowsBase')]
        subprocess.run([csc,'/nologo','/optimize+','/platform:'+arch,'/codepage:65001','/define:TEST_UI','/out:'+str(app),'/r:System.Xaml.dll','/r:System.Windows.Forms.dll',*extra,*refs,*bridge,root/'Engine.cs',root/'MediaTransfer.cs',root/'Desktop.cs',root/'Workbench.cs','/r:System.Drawing.dll'],check=True)
        if '--guide' in sys.argv:
            os.environ['RELAY_GUIDE_SCALE']=sys.argv[sys.argv.index('--guide')+1]
        subprocess.run([app,'--self-test',tmp,url],check=True,timeout=180)
        if '--guide' in sys.argv:
            (root/'Guide').mkdir(exist_ok=True)
            for shot in (folder/'Guide').glob('*.png'): (root/'Guide'/shot.name).write_bytes(shot.read_bytes())
        for name in ('empty.png','completed.png','active.png','dark.png','settings0.png','settings1.png','settings2.png','cards.png','narrow.png','details.png','recovery.png'):
            (root/name).write_bytes((folder/name).read_bytes())
        for shot in folder.glob('settings*.png'): (root/shot.name).write_bytes(shot.read_bytes())
        if '--guide' in sys.argv: (root/'Relay.ico').write_bytes((folder/'Relay.ico').read_bytes())
        if (folder/'help.png').exists(): (root/'help.png').write_bytes((folder/'help.png').read_bytes())
        print('PASS UI submit, pause, filter, resume, completed bytes, search and close')
    server.shutdown()
