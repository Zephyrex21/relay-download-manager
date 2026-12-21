"""Exercise data preservation when files change during a probe, in private temporary roots."""
import argparse, hashlib, os, subprocess, tempfile
from pathlib import Path
from fixture import serve

parser=argparse.ArgumentParser()
parser.add_argument('--host',required=True)
parser.add_argument('--driver',required=True)
args=parser.parse_args()

for case in ('lost-map','new-target','linked-part','orphan','occupied-map','late-conflict'):
    with tempfile.TemporaryDirectory() as tmp:
        root=Path(tmp)
        out=root/'output.bin'
        part=root/'output.bin.partial'
        journal=root/'output.bin.partial.json'
        other=root/'keep.bin'
        armed=False
        def mutate(path,interval):
            if not armed or interval!='bytes=0-0':
                return
            if case=='lost-map':
                journal.rename(other)
            elif case=='occupied-map':
                journal.write_bytes(b'existing')
            elif case in ('new-target','late-conflict'):
                out.write_bytes(b'existing')

        with serve(4,before_response=mutate) as (base,digest,requests):
            cmd=[args.host,args.driver,'--resume',base+'/range',out,digest,'1']
            if case in ('lost-map','linked-part','late-conflict'):
                r=subprocess.run(cmd,env=dict(os.environ,RELAY_LAB_PAUSE='1'),timeout=30)
                assert r.returncode==5
                if case=='linked-part':
                    os.link(part,other)
            if case=='orphan':
                part.write_bytes(b'keep me')
            previous=part.read_bytes() if part.exists() else None
            armed=True
            count=len(requests)
            result=subprocess.run(cmd,capture_output=True,timeout=30)
            assert result.returncode==4, (case,result.returncode,result.stderr)
            assert not Path(str(part)+'.lock').exists()
            if case in ('new-target','late-conflict'):
                assert out.read_bytes()==b'existing'
                assert journal.exists() and part.exists()
                # Simulate the user moving the conflict away, then retry.
                out.rename(other)
                armed=False
                start=len(requests)
                subprocess.run(cmd,check=True,timeout=30)
                assert hashlib.sha256(out.read_bytes()).hexdigest()==digest
                assert other.read_bytes()==b'existing' and len(requests)==start+1
                assert set(root.iterdir())=={out,other}
            else:
                assert not out.exists()
                if previous is not None:
                    assert part.read_bytes()==previous
                if case=='lost-map':
                    assert other.exists() and not journal.exists()
                if case=='occupied-map':
                    assert journal.read_bytes()==b'existing'
                    assert not list(root.glob('*.new'))
                assert len(requests)-count<=1
            print('PASS',case)
