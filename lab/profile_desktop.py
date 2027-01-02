"""Profile both packaged engines through a Windows job object and the desktop bridge."""
import argparse
import ctypes as c
import hashlib, os, csv, random, shutil, statistics, subprocess, time, tempfile
from pathlib import Path
from fixture import serve

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--app', type=Path, required=True, help='Extracted release Relay.exe')
parser.add_argument('--worker', type=Path, required=True, help='Matching release Relay.Hyperion.exe')
parser.add_argument('--out', type=Path, required=True)
parser.add_argument('--reps', type=int, choices=range(3, 21), default=4)
args = parser.parse_args()
p=c.c_size_t
d=c.c_uint32
q=c.c_uint64
class Basic(c.Structure):
    _fields_=[('process',q),('job',q),('flags',d),('min',p),('max',p),('active',d),('affinity',p),('priority',d),('schedule',d)]
class IO(c.Structure):
    _fields_=[(name,q) for name in ('reads','writes','other','read_bytes','write_bytes','other_bytes')]
class Extended(c.Structure):
    _fields_=[('basic',Basic),('io',IO),('process_limit',p),('job_limit',p),('process_peak',p),('job_peak',p)]
class Accounting(c.Structure):
    _fields_=[('user',q),('kernel',q),('period_user',q),('period_kernel',q),('page_faults',d),('total_processes',d),('active_processes',d),('terminated_processes',d),('io',IO)]
api=c.WinDLL('kernel32',use_last_error=True)
api.CreateJobObjectW.restype=c.c_void_p
api.AssignProcessToJobObject.argtypes=[c.c_void_p,c.c_void_p]
api.QueryInformationJobObject.argtypes=[c.c_void_p,c.c_int,c.c_void_p,d,c.c_void_p]
api.CloseHandle.argtypes=[c.c_void_p]
api.TerminateJobObject.argtypes=[c.c_void_p,d]
rng=random.Random(941)
def transfer(root,engine,base,digest):
    with tempfile.TemporaryDirectory(dir=root) as dname:
        folder=Path(dname)
        handle=api.CreateJobObjectW(None,None)
        if not handle: raise c.WinError(c.get_last_error())
        try:
            with subprocess.Popen([root/'ProfileTransfer.exe',folder,base+'/range',digest,engine],cwd=root,
                                  stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True) as proc:
                if not api.AssignProcessToJobObject(handle,c.c_void_p(int(proc._handle))):
                    proc.kill()
                    raise c.WinError(c.get_last_error())
                proc.stdin.write('\n')
                proc.stdin.close()
                peak_files=0
                deadline=time.monotonic()+120
                while proc.poll() is None:
                    if time.monotonic() >= deadline:
                        api.TerminateJobObject(handle, 1)
                        proc.kill()
                        raise TimeoutError('Desktop transfer exceeded 120 seconds')
                    sizes=0
                    for foldername,_,files in os.walk(folder):
                        for file in files:
                            try:sizes+=os.stat(os.path.join(foldername,file)).st_size
                            except FileNotFoundError:pass
                    peak_files=max(peak_files,sizes)
                    time.sleep(0.02)
                if proc.returncode:raise RuntimeError(proc.stdout.read())
                state,elapsed,path=proc.stdout.read().strip().split(',',2)
            saved=Accounting()
            expanded=Extended()
            for kind,result in [(8,saved),(9,expanded)]:
                if not api.QueryInformationJobObject(handle,kind,c.byref(result),c.sizeof(result),None):
                    raise c.WinError(c.get_last_error())
            with Path(path).open('rb') as data:
                if hashlib.file_digest(data,'sha256').hexdigest()!=digest:raise ValueError('Output digest mismatch')
            return float(elapsed),(saved.user+saved.kernel)/1e7,expanded.job_peak/1048576,peak_files/1048576,saved.total_processes
        finally:
            api.CloseHandle(handle)
args.out.parent.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory() as directory, args.out.open('w',newline='') as output:
    root=Path(directory).resolve()
    shutil.copyfile(args.app,root/'Relay.exe')
    shutil.copyfile(args.worker,root/'Relay.Hyperion.exe')
    compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    subprocess.run([compiler,'/nologo','/platform:x64','/r:Relay.exe','/out:ProfileTransfer.exe',
                    Path(__file__).resolve().with_name('ProfileTransfer.cs')],cwd=root,check=True)
    csvout=csv.writer(output)
    csvout.writerow(['mib','engine','warmup','seconds','tree_cpu_seconds','tree_peak_commit_mib','peak_logical_files_mib','processes_including_driver','gets','sha256_ok'])
    for mib in (4,64):
        with serve(mib,latency_ms=30) as (base,digest,gets):
            samples={}
            for i in range(args.reps+1):
                engines=['Standard','Hyperion']
                rng.shuffle(engines)
                for engine in engines:
                    gets.clear()
                    data=(*transfer(root,engine,base,digest),len(gets))
                    csvout.writerow((mib,engine,int(i==0),*data,1))
                    output.flush()
                    if i:samples.setdefault(engine,[]).append(data)
            for engine,s in samples.items():print(mib,engine,[round(statistics.median(x),3) for x in zip(*s)],flush=True)
