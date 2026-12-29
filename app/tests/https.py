"""Opt-in public HTTPS check against a separate local reference request."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os, shutil, subprocess, sys
root=Path(__file__).resolve().parents[1]
with TemporaryDirectory() as tmp:
    folder=Path(tmp)
    exe=folder/'check.exe'
    csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    if '--release' in sys.argv:
        library=folder/'Relay.exe'
        shutil.copyfile(root/'Relay.exe',library)
        sources=['/r:'+str(library)]
    else:
        sources=[root/'Release.cs',root/'Engine.cs',root/'MediaTransfer.cs',root/'Rules.cs',root/'Recovery.cs',root/'Features.cs']
    subprocess.run([csc,'/nologo','/out:'+str(exe),*sources,root/'tests/PublicLink.cs'],check=True)
    reference=folder/'expected.html'
    url="https://example.com/"
    subprocess.run(["curl.exe","-fsS","--max-time","25",url,"-o",reference],check=True)
    subprocess.run([exe,tmp,reference,url],check=True,timeout=70)
    print("PASS public HTTPS matches reference SHA-256")
