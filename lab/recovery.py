"""Kill only a disposable lab child after its first flushed checkpoint."""
import argparse, hashlib, json, os, subprocess, tempfile, time
from pathlib import Path
from fixture import serve

parser=argparse.ArgumentParser()
parser.add_argument('--host',required=True)
parser.add_argument('--driver',required=True)
args=parser.parse_args()

with serve(4) as (base,digest,requests):
    with tempfile.TemporaryDirectory() as tmp:
        target=Path(tmp)/'paused.bin'
        cmd=[args.host,args.driver,'--resume',base+'/range',target,digest,'1']
        paused=subprocess.run(cmd,timeout=35,env=dict(os.environ,RELAY_LAB_PAUSE='1'))
        assert paused.returncode==5 and not target.exists()
        meta=json.loads(Path(str(target)+'.partial.json').read_bytes())
        assert list(meta['Pieces'])==['0']
        start=len(requests)
        subprocess.run(cmd[:-1]+['4'],check=True,timeout=35)
        assert hashlib.sha256(target.read_bytes()).hexdigest()==digest
        assert ('/range','bytes=0-1048575') not in requests[start:]
        assert set(target.parent.iterdir())=={target}
        print('PASS pause and resume')

    for case in ('restart','damaged','bad-json','wrong-id','bounds','truncated','conflict'):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            target=root/'out.bin'
            data=root/'out.bin.partial'
            journal=root/'out.bin.partial.json'
            cmd=[args.host,args.driver,'--resume',base+'/range',target,digest,'1']
            with subprocess.Popen(cmd,stdout=subprocess.PIPE,text=True,
                                  env=dict(os.environ,RELAY_LAB_HOLD='1')) as proc:
                try:
                    assert proc.stdout.readline().strip()=='checkpoint'
                    assert not target.exists()
                    meta=json.loads(journal.read_bytes())
                    assert meta['Generation']==1 and list(meta['Pieces'])==['0']
                    assert base not in journal.read_text()
                    if case=='restart':
                        before=len(requests)
                        other=subprocess.run(cmd,timeout=10,capture_output=True)
                        assert other.returncode==4 and len(requests)==before
                        assert json.loads(journal.read_bytes())==meta
                        print('PASS competing writer rejected')
                finally:
                    if proc.poll() is None:
                        proc.kill()
                    proc.wait(timeout=10)
            if case=='damaged':
                with data.open('r+b') as f:
                    f.write(b'broken')
            if case=='bad-json':
                journal.write_bytes(b'{')
            if case=='wrong-id':
                cmd[3]=base+'/slow'
            if case=='bounds':
                meta['Pieces']['10']='bad'
                journal.write_text(json.dumps(meta))
            if case=='truncated':
                with data.open('r+b') as f:
                    f.truncate(500)
            if case=='conflict':
                target.write_bytes(b'existing')
            start=len(requests)
            original=journal.read_bytes()
            cmd[-1]='4'
            result=subprocess.run(cmd,timeout=35,capture_output=True,text=True)
            if case in ('restart','damaged'):
                assert result.returncode==0, (case,result.stderr)
                assert hashlib.sha256(target.read_bytes()).hexdigest()==digest
                ranges=[r for _,r in requests[start:] if r!='bytes=0-0']
                assert sorted(ranges)==sorted('bytes=%d-%d'%(i*1048576,(i+1)*1048576-1)
                                               for i in range(int(case=='restart'),4))
                assert set(root.iterdir())=={target}
            else:
                assert result.returncode==4, (case,result.stderr)
                assert journal.read_bytes()==original and data.exists()
                assert target.read_bytes()==b'existing' if case=='conflict' else not target.exists()
            print('PASS',case)
