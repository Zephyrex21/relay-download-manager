"""Check fresh and resumed 64 and 129 MiB jobs with two packaged Hyperion workers."""
import argparse
import base64
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
from fixture import serve


def transfer(worker, folder, url, digest, pause, *, crash_after=None, connections=1):
    fields = [url, str(folder), digest, str(connections), "0", "Relay/Lab", "", "15", "30"]
    with subprocess.Popen([worker, "--direct"], stdin=subprocess.PIPE, stdout=subprocess.PIPE) as proc:
        proc.stdin.write(base64.b64encode(json.dumps(fields).encode()) + b"\n")
        proc.stdin.flush()
        saved = 0
        for line in proc.stdout:
            if crash_after is not None and line.startswith(b"saved "):
                saved += 1
                if saved == crash_after:
                    proc.kill()
                    proc.wait(timeout=10)
                    return
            if pause and line.startswith(b"saved "):
                proc.stdin.close()
                break
            proc.stdin.write(b"ok\n")
            proc.stdin.flush()
        code = proc.wait(timeout=30)
        if crash_after is not None or code != (5 if pause else 0):
            raise RuntimeError(f"unexpected exit {code} after {saved} checkpoints")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("old", type=Path)
    parser.add_argument("current", type=Path)
    args = parser.parse_args()
    for size, old_unit in [(64, 1048576), (129, 2097152)]:
        with serve(size) as (base,digest,requests):
            for starter,unit in [(args.old,old_unit),(args.current,4194304)]:
                with tempfile.TemporaryDirectory() as tmp:
                    root=Path(tmp).resolve()
                    transfer(starter.resolve(),root,base+"/range",digest,True)
                    journal=json.loads((root/"hyperion.bin.partial.json").read_bytes())
                    assert journal["PieceSize"]==unit and list(journal["Pieces"])==["0"]
                    requests.clear()
                    transfer(args.current.resolve(),root,base+"/range",digest,False)
                    assert requests[1][1]==f"bytes={unit}-{2*unit-1}"
                    assert len(requests)==(size*1048576+unit-1)//unit
                    with (root/"hyperion.bin").open("rb") as f:
                        assert hashlib.file_digest(f,"sha256").hexdigest()==digest
                    print("PASS",starter,unit,"bytes per block",len(requests)-1,"remaining ranges")
