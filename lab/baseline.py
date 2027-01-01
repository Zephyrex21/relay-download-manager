"""Measure the legacy engine, including assembly, in disposable libraries."""
from pathlib import Path
import argparse, csv, hashlib, os, random, shutil, statistics, subprocess, tempfile
from fixture import serve

here = Path(__file__).resolve().parent
cli = argparse.ArgumentParser()
cli.add_argument('--app',type=Path,required=True,help='Windows x64 Relay.exe')
cli.add_argument('--out',type=Path,required=True)
cli.add_argument('--seed',type=int,default=903)
cli.add_argument('--mib',type=int,choices=range(4,129),default=32)
cli.add_argument('--reps',type=int,default=5)
cli.add_argument('--adaptive',action='store_true',help='Enable standard-engine adaptive ranges')
cli.add_argument('--latency-ms',type=int,default=0,help='Added delay per fixture response')
cli.add_argument('--limit-kb',type=int,default=0,help='Relay download limit in KiB/s')
cli.add_argument('--server-kib-per-second',type=int,default=0,help='Fixture throughput per HTTP connection')
cli.add_argument('--case',choices=['range','ignore','uneven'],help='Run the selected fixture with four configured connections')
cli.add_argument('--queue-admission',action='store_true',help='Time 20 scheduler passes with 1,500 entries blocked by the per-host limit')
cli.add_argument('--queue-saturated',action='store_true',help='Time 800 passes with 20,000 waiting jobs and no free slot')
cli.add_argument('--driver',type=Path,help='Add the experimental .NET x64 driver to the same run')
cli.add_argument('--host',type=Path,help='Path to the matching x64 .NET host')
cli.add_argument('--split',action='store_true',help='Run two four-worker prototype policies on normal and uneven inputs')
opts = cli.parse_args()
if opts.split and not opts.driver:
    cli.error('--split requires --driver and --host')
if bool(opts.driver)!=bool(opts.host):
    cli.error('Supply both --driver and --host to compare engines')
if opts.driver and opts.limit_kb:
    cli.error('A configured desktop cap is supported for standard-engine measurements only')
if not 1 <= opts.reps <= 50:
    cli.error('1 to 50 repetitions')
opts.out.parent.mkdir(parents=True,exist_ok=True)
compiler = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
cases = [('ignore',1), ('range',1), ('range',4)]
if opts.case:
    cases = [(opts.case,4)]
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
    if opts.queue_admission or opts.queue_saturated:
        scenario='--queue-saturated' if opts.queue_saturated else '--queue-admission'
        elapsed=[]
        for i in range(opts.reps+1):
            value=subprocess.run([root/'measure.exe',root/str(i),scenario],
                                 cwd=root,check=True,capture_output=True,text=True,timeout=60)
            elapsed.append(float(value.stdout.strip()))
        opts.out.write_text('wall_ms\n'+'\n'.join(map(str,elapsed[1:]))+'\n')
        print('queue admission median ms',round(statistics.median(elapsed[1:]),2))
        raise SystemExit(0)
    with serve(opts.mib,latency_ms=opts.latency_ms,kib_per_second=opts.server_kib_per_second) as (base,digest,requests), opts.out.open('w',newline='') as out:
        print('fixture_sha256',digest)
        writer = csv.writer(out,lineterminator='\n')
        writer.writerow(['run','warmup','case','connections','MiB','status','wall_ms','cpu_ms',
                         'sampled_peak_bytes','sampled_peak_handles','parts']
                         + (['sampled_peak_workers'] if opts.limit_kb else [])
                         + ['requests','sha256_ok']
                         + (['engine'] if opts.driver else []))
        for i,(engine,case,count) in enumerate(cases+order):
            folder = root/str(i)
            warmup = int(i<len(cases))
            start = len(requests)
            metrics = 7 if opts.limit_kb else 6
            result = ['error']+['']*(metrics-1)
            try:
                if engine=='legacy':
                    command=[root/'measure.exe',folder,base+'/'+case,str(count),digest]
                else:
                    folder.mkdir()
                    command=[opts.host.resolve(),opts.driver.resolve(),'--measure-split' if engine=='split' else '--measure',base+'/'+case,
                             folder/'fixture.bin',digest,str(count)]
                env = dict(os.environ, RELAY_BENCH_ADAPTIVE=str(int(opts.adaptive)), RELAY_BENCH_LIMIT_KB=str(opts.limit_kb))
                proc = subprocess.run(command,cwd=root,capture_output=True,text=True,timeout=100,env=env)
                values = proc.stdout.strip().split(',')
                if len(values)==metrics:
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
