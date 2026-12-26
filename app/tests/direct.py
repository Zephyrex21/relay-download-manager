"""Drive the installed .NET Framework queue and the packaged Hyperion worker."""
import argparse, hashlib, os, shutil, subprocess, sys, tempfile, threading
from pathlib import Path
app=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(app.parent/'lab'))
from fixture import serve, block
parser=argparse.ArgumentParser()
parser.add_argument('--public',action='store_true')
parser.add_argument('--x86',action='store_true')
parser.add_argument('--worker-checks',action='store_true',
                    help='Run worker launch and missing-part recovery checks only.')
args=parser.parse_args()
arch='x86' if args.x86 else 'x64'
compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'

with tempfile.TemporaryDirectory() as tmp:
    root=Path(tmp).resolve()
    shutil.copyfile((app/'bin/x86' if args.x86 else app)/'Relay.exe',root/'Relay.exe')
    shutil.copyfile(app/'bin/sample'/arch/'Relay.Hyperion.exe',root/'Relay.Hyperion.exe')
    subprocess.run([compiler,'/nologo','/platform:'+arch,'/r:Relay.exe','/out:direct.exe',app/'tests/Direct.cs'],cwd=root,check=True)

    def run(folder,url,mode):
        print(arch,mode,flush=True)
        # Isolate the code page change from the caller's console.
        flags=subprocess.CREATE_NO_WINDOW if mode=='utf8' else 0
        subprocess.run([root/'direct.exe',folder,url,mode],cwd=root,check=True,timeout=90,creationflags=flags)

    if args.public:
        url='https://raw.githubusercontent.com/Zephyrex21/relay-download-manager/41158244ba93f63b6f51298d155776964937a0ba/README.md'
        expected=root/'reference.md'
        subprocess.run(['curl.exe','--fail','--silent','--show-error','--max-time','30',url,'-o',expected],check=True)
        run(root/'public',url,'public')
        data=(root/'public/test.bin').read_bytes()
        assert data==expected.read_bytes()
        assert hashlib.sha256(data).hexdigest()=='383d79457834de04879e2cf5aa3c2b8ae1a23785853200547889d299cf50da9b'
        print('PASS public HTTPS',arch,len(data),hashlib.sha256(data).hexdigest())
    else:
        # Hold one range until a second job can borrow a released slot.
        peer=threading.Event()
        def hold_tail(path,interval):
            if path=='/ignore':
                peer.set()
            elif path=='/range' and interval=='bytes=3145728-4194303' and not peer.is_set():
                if not peer.wait(12):
                    raise TimeoutError("Peer was blocked by a completed range")
        peer.set()
        with serve(4,before_response=hold_tail) as (base,digest,requests):
            for i,(case,mode) in enumerate([
                ('range','normal'),('ignore','normal'),('weak','normal'),('range','pause'),
                ('range','collision'),('range','limited'),('range','bad-digest'),('wrong','invalid'),
                ('changed','invalid'),('drop','invalid'),('redirect','invalid'),('redirect','redirect-fallback'),('range','reserve'),
                ('slow','cancel'),('range','staged'),('range','corrupt'),('range','resized'),
                ('retry503','retry'),('range','mixed'),('range','utf8'),('ignore','share'),
                ('broken-once','suffix'),('broken-changed','reject'),
                ('broken-twice','reject'),('broken-budget','reject'),('range','tail'),
                ('range','global-share'),('range','queue-share'),
                ('range','missing-part'),('range','worker-mismatch')]):
                if args.worker_checks and mode not in ('normal','missing-part','worker-mismatch','redirect-fallback'):
                    continue
                folder=root/str(i)
                url=base+'/'+case
                start=len(requests)
                if mode in ('staged','corrupt'):
                    folder.mkdir()
                    (folder/'fixture').write_bytes(b''.join(block(i) for i in range(64)))
                if mode=='tail':
                    peer.clear()
                if mode == 'worker-mismatch':
                    worker = root/'Relay.Hyperion.exe'
                    length = worker.stat().st_size
                    with worker.open('ab') as stream:
                        stream.write(b'\x00')
                    try:
                        run(folder,url,mode)
                    finally:
                        with worker.open('r+b') as stream:
                            stream.truncate(length)
                else:
                    run(folder,url,mode)
                if mode in ('staged','corrupt','missing-part','worker-mismatch'):
                    assert len(requests)==start
                if mode=='retry':
                    assert requests[start:start+2]==[('/retry503','bytes=0-0')]*2
                if mode in ('suffix','reject'):
                    observed=[interval for _,interval in requests[start:]]
                    last='bytes=0-1048575' if case=='broken-budget' else 'bytes=524288-1048575'
                    expected=['bytes=0-0','bytes=0-1048575',last]
                    if mode=='suffix':
                        expected.extend(f'bytes={i*1048576}-{(i+1)*1048576-1}' for i in range(1,4))
                    assert observed==expected, (case,observed)
                if mode=='share':
                    assert hashlib.sha256((folder/'peer.bin').read_bytes()).hexdigest()==digest
                if mode in ('mixed','tail','global-share','queue-share'):
                    assert hashlib.sha256((folder/'standard.bin').read_bytes()).hexdigest()==digest
                if mode=='pause':
                    start=len(requests)
                    run(folder,url,'resume')
                    assert len(requests)-start<5
                if mode in ('bad-digest','invalid','reserve','cancel','corrupt','resized','reject','missing-part','worker-mismatch'):
                    assert not (folder/'test.bin').exists()
                else:
                    file=folder/('test (2).bin' if mode=='collision' else 'test.bin')
                    assert hashlib.sha256(file.read_bytes()).hexdigest()==digest
                print('PASS',case,mode,flush=True)
