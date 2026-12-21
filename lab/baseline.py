"""Measure the legacy engine, including assembly, in disposable libraries."""
from pathlib import Path
import argparse, csv, hashlib, os, random, shutil, statistics, subprocess, tempfile
from fixture import serve

here = Path(__file__).resolve().parent
cli = argparse.ArgumentParser()
cli.add_argument('--app',type=Path,required=True,help='8.x x64 Relay.exe')
cli.add_argument('--out',type=Path,required=True)
cli.add_argument('--seed',type=int,default=903)
cli.add_argument('--mib',type=int,choices=range(4,129),default=32)
cli.add_argument('--reps',type=int,default=5)
cli.add_argument('--driver',type=Path,help='Add the experimental .NET x64 driver to the same run')
cli.add_argument('--host',type=Path,help='Path to the matching x64 .NET host')
cli.add_argument('--split',action='store_true',help='Run two four-worker prototype policies on normal and uneven inputs')
opts = cli.parse_args()
if opts.split and not opts.driver:
    cli.error('--split requires --driver and --host')
if bool(opts.driver)!=bool(opts.host):
    cli.error('Supply both --driver and --host to compare engines')
if not 1 <= opts.reps <= 50:
    cli.error('1 to 50 repetitions')
opts.out.parent.mkdir(parents=True,exist_ok=True)
compiler = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
cases = [('ignore',1), ('range',1), ('range',4)]
engines = ['legacy','prototype'] if opts.driver else ['legacy']
if opts.split:
    cases = [('range',4),('uneven',4)]
    engines = ['prototype','split']
cases = [(engine,case,count) for engine in engines for case,count in cases]
order = cases * opts.reps
random.Random(opts.seed).shuffle(order)
rows = []
with tempfile.TemporaryDirectory(dir=opts.app.resolve().parent) as tmp:
    root = Path(tmp)
    binary = root/'Relay.exe'
    shutil.copyfile(opts.app, binary)
    print('app_sha256', hashlib.sha256(binary.read_bytes()).hexdigest())
    subprocess.run([compiler,'/nologo','/platform:x64','/optimize+','/r:Relay.exe',
                    '/out:measure.exe',here/'LegacyRun.cs'],cwd=root,check=True)
    with serve(opts.mib) as (base,digest,requests), opts.out.open('w',newline='') as out:
        print('fixture_sha256',digest)
        writer = csv.writer(out,lineterminator='\n')
        writer.writerow(['run','warmup','case','connections','MiB','status','wall_ms','cpu_ms',
                         'sampled_peak_bytes','sampled_peak_handles','parts','requests','sha256_ok']
                         + (['engine'] if opts.driver else []))
        for i,(engine,case,count) in enumerate(cases+order):
            folder = root/str(i)
            warmup = int(i<len(cases))
            start = len(requests)
            result = ['error','','','','','']
            try:
                if engine=='legacy':
                    command=[root/'measure.exe',folder,base+'/'+case,str(count),digest]
                else:
                    folder.mkdir()
                    command=[opts.host.resolve(),opts.driver.resolve(),'--measure-split' if engine=='split' else '--measure',base+'/'+case,
                             folder/'fixture.bin',digest,str(count)]
                proc = subprocess.run(command,
                                      cwd=root,capture_output=True,text=True,timeout=100)
                values = proc.stdout.strip().split(',')
                if len(values)==6:
                    result = values
                ok = (proc.returncode==0 and result[0]=='Completed' and
                      hashlib.sha256((folder/'fixture.bin').read_bytes()).hexdigest()==digest)
            except (OSError,subprocess.TimeoutExpired):
                ok = False
            writer.writerow([i,warmup,case,count,opts.mib,*result,len(requests)-start,int(ok)]
                            + ([engine] if opts.driver else []))
            out.flush()
            if not ok:
                raise RuntimeError(f'Run {i} failed, see CSV')
            if not warmup:
                rows.append(((engine,case,count),list(map(int,result[1:]))))
for case in cases:
    values = list(zip(*(v for k,v in rows if k==case)))
    print(case,'medians',*[statistics.median(v) for v in values],
          'wall range',min(values[0]),max(values[0]))
