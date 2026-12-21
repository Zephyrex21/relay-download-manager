"""Exercise the exact installed Settings action without touching user state."""
from pathlib import Path
import os, shutil, subprocess, tempfile

app = Path(__file__).resolve().parents[1]
framework = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
for arch,folder in [('x64',app),('x86',app/'bin/x86')]:
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        sample = app/'bin/sample'/arch/'Relay.Hyperion.exe'
        shutil.copyfile(sample,root/sample.name)
        shutil.copyfile(folder/'Relay.exe',root/'Relay.exe')
        (root/'check.cs').write_text("""
using System;
using System.Reflection;
class Check : IProgress<int> {
    int previous = -1;
    public void Report(int n) {
        if (n <= previous || n > 100) throw new Exception("Invalid progress");
        previous = n;
    }
    static int Main() {
        var tracker = new Check();
        Assembly.LoadFrom("Relay.exe").GetType("Relay.Desktop")
            .GetMethod("RunHyperion", BindingFlags.Static|BindingFlags.NonPublic)
            .Invoke(null, new object[]{tracker});
        return tracker.previous == 100 ? 0 : 1;
    }
}
""")
        subprocess.run([framework/'csc.exe','/nologo','/platform:'+arch,'check.cs'],cwd=root,check=True)
        subprocess.run([root/'check.exe'],cwd=root,check=True,timeout=60)
        subprocess.run([folder/'Relay-Setup.exe','/test'],cwd=root,check=True,timeout=100)
        print('PASS',arch,'sample, progress, verification, installation and removal')
