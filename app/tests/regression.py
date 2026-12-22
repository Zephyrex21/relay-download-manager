from pathlib import Path
import os,sys,subprocess,tempfile,shutil
root=Path(__file__).resolve().parents[1]
net=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
with tempfile.TemporaryDirectory() as tmp:
    # Framework Path.GetFullPath expands 8.3 aliases on Windows runners.
    # Resolve the fixture root once, keeping the strict destination checks.
    tmp=str(Path(tmp).resolve())
    arch='x86' if '--x86' in sys.argv else 'x64'
    exe=root/('v50-backup' if '--baseline' in sys.argv else 'bin/x86' if arch=='x86' else '.')/'Relay.exe'
    shutil.copyfile(exe,Path(tmp)/'Relay.exe')
    subprocess.run([net/'csc.exe','/nologo','/platform:'+arch,'/out:check.exe','/r:Relay.exe',root/'tests/Regression.cs'],cwd=tmp,check=True)
    sys.exit(subprocess.run([Path(tmp)/'check.exe',tmp],cwd=tmp,timeout=30).returncode)
