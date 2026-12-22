"""Drive only the test executable, with disposable destinations."""
import argparse, os, subprocess, hashlib, tempfile, time
from pathlib import Path
from fixture import serve,block

parser=argparse.ArgumentParser()
parser.add_argument('--host',required=True)
parser.add_argument('--driver',required=True)
args=parser.parse_args()

timeline=[]
with serve(4,timeline=timeline) as (base,digest,requests), tempfile.TemporaryDirectory() as tmp:
    folder=Path(tmp)
    out=folder/'test.bin'

    def run(case,connections=1,code=0,expected=digest):
        before=len(requests)
        env=dict(os.environ,RELAY_LAB_CANCEL='1' if code==5 else '0')
        r=subprocess.run([args.host,args.driver,'--loopback',base+'/'+case,out,expected,str(connections)],
                         capture_output=True,text=True,env=env,timeout=40)
        assert r.returncode==code, (case,r.returncode,r.stderr[:300])
        if code==0:
            assert hashlib.sha256(out.read_bytes()).hexdigest()==expected
            out.unlink()
        elif case=='exists':
            assert out.read_bytes()==b'original' and len(requests)==before
            out.unlink()
        else:
            assert not out.exists()
        assert not list(folder.glob('.relay-*'))
        print('PASS',case,connections,code)
        return requests[before:]

    run('range')
    run('ignore')
    run('drop',code=4)
    run('range',expected='00'*32,code=4)
    run('slow',code=5)
    for case in ('401','429','503','redirect'):
        run(case,code=4)
    out.write_bytes(b'original')
    run('exists',code=4)

    for count in (2,4,8):
        events=run('range',count)
        assert events[0]==('/range','bytes=0-0')
        spans=sorted(tuple(map(int,h[6:].split('-'))) for _,h in events[1:])
        assert len(spans)==count and spans[0][0]==0 and spans[-1][1]==4*1048576-1
        assert all(a[1]+1==b[0] for a,b in zip(spans,spans[1:]))
    odd=hashlib.sha256(b''.join(block(i) for i in range(64))[:-13]).hexdigest()
    run('odd',4,expected=odd)
    assert len(run('ignore',4))==1
    assert run('weak',4)==[('/weak','bytes=0-0'),('/weak',None)]
    for case in ('wrong','bad-probe','full-after-probe','short-header','drop','changed'):
        run(case,4,code=4)
    run('range',4,code=4,expected='00'*32)
    run('slow',4,code=5)

    for flag,case,minimum in [('file','range',1.8),('queue','range',3.7),('global','range',3.7),
                              ('retry','retry429',1),('retry','retry503',1)]:
        initial=len(requests)
        begin=time.monotonic()
        subprocess.run([args.host,args.driver,'--'+flag,base+'/'+case,out,digest,'4'],
                       timeout=22,check=True)
        elapsed=time.monotonic()-begin
        assert elapsed>=minimum, (flag,case,elapsed)
        paths=[out]
        if flag in ('queue','global'):
            paths.append(Path(str(out)+'.second'))
        if flag=='retry':
            probes=[t for p,h,t in timeline if p=='/'+case and h=='bytes=0-0']
            assert len(requests)-initial==6 and len(probes)==2
            assert probes[1]-probes[0]>=.99, (case,probes)
        for item in paths:
            assert hashlib.sha256(item.read_bytes()).hexdigest()==digest
            item.unlink()
        print('PASS',flag,case,round(elapsed,3))
