"""Measure payload shares at first completion with asymmetric worker counts."""
import argparse, hashlib, subprocess, tempfile
from pathlib import Path
from fixture import serve

parser=argparse.ArgumentParser()
parser.add_argument('--host',required=True)
parser.add_argument('--driver',required=True)
args=parser.parse_args()

with serve(4) as (base,digest,requests), tempfile.TemporaryDirectory() as tmp:
    out=Path(tmp)/'file.bin'
    r=subprocess.run([args.host,args.driver,'--fair',base+'/range',out,digest,'7'],
                     check=True,timeout=25,text=True,capture_output=True)
    a,b=map(int,r.stdout.strip().split(','))
    print('At first completion, seven workers and one worker wrote',a,b)
    for file in (out,Path(str(out)+'.second')):
        assert hashlib.sha256(file.read_bytes()).hexdigest()==digest
    assert min(a,b)>=.75*max(a,b) and max(a,b)==4*1048576
    print('PASS asymmetric workers')
