"""Validate historical queues and a staged partial with the actual release assemblies."""
from pathlib import Path
import os,shutil,subprocess,tempfile
root=Path(__file__).resolve().parents[1]
net=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
with tempfile.TemporaryDirectory() as tmp:
  for legacy in [4,5,51,60,70]:
    data=Path(tmp)/('library'+str(legacy))
    for version,source in [(legacy,root/('v'+str(legacy if legacy>=51 else legacy*10)+'-backup')),(80,root)]:
        test=Path(tmp)/(str(legacy)+'-'+str(version))
        test.mkdir()
        shutil.copyfile(source/'Relay.exe',test/'Relay.exe')
        refs=['/r:'+str(net/'WPF'/(name+'.dll')) for name in ('WindowsBase','PresentationCore','PresentationFramework')]
        subprocess.run([net/'csc.exe','/nologo','/platform:x64','/out:check.exe','/r:Relay.exe','/r:System.Xaml.dll',*refs,'/define:V'+str(version)+';FROM'+str(legacy),root/'tests/Upgrade.cs'],cwd=test,check=True)
        subprocess.run([test/'check.exe',data],cwd=test,check=True,timeout=30)
