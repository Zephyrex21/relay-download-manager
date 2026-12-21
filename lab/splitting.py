"""Check every issued byte range and observe redistribution before a slow lease finishes."""
import argparse, hashlib, os, subprocess, tempfile
from pathlib import Path
from fixture import serve, block

parser=argparse.ArgumentParser()
parser.add_argument('--host',required=True)
parser.add_argument('--driver',required=True)
args=parser.parse_args()

events=[]
size=16*1048576
with serve(16,timeline=events) as (base,digest,requests), tempfile.TemporaryDirectory() as tmp:
    out=Path(tmp)/'transfer.bin'
    odd=hashlib.sha256(b''.join(block(i) for i in range(256))[:-13]).hexdigest()
    for case,workers,status in [('range',2,0),('range',4,0),('odd',8,0),('uneven',4,0),
                                ('changed',4,4),('slow',4,5),('drop',8,4)]:
        start=len(requests)
        expected=odd if case=='odd' else digest
        r=subprocess.run([args.host,args.driver,'--split',base+'/'+case,out,expected,str(workers)],
                         env=dict(os.environ,RELAY_LAB_CANCEL='1' if status==5 else '0'),timeout=35)
        assert r.returncode==status,(case,r.returncode)
        if status==0:
            assert hashlib.sha256(out.read_bytes()).hexdigest()==expected
            assert requests[start]==('/'+case,'bytes=0-0')
            ranges=sorted(tuple(map(int,h[6:].split('-'))) for _,h in requests[start+1:])
            assert ranges[0][0]==0 and ranges[-1][1]+1==size-(13 if case=='odd' else 0)
            assert all(b-a+1>=524288 for a,b in ranges)
            assert all(a[1]+1==b[0] for a,b in zip(ranges,ranges[1:]))
            if case=='uneven':
                done=next(t for p,h,t in events if p=='/uneven' and h=='finished-first')
                assert any(1048576<=int(h[6:].split('-')[0])<size//workers
                           for p,h,t in events if p=='/uneven' and t<done and h.startswith('bytes='))
            out.unlink()
        assert not list(out.parent.iterdir())
        print('PASS',case,workers,status)
