"""Validate historical queues and a staged partial with the actual release assemblies."""
from pathlib import Path
import os,shutil,subprocess,tempfile,sys,hashlib,urllib.request
root=Path(__file__).resolve().parents[1]
net=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
with tempfile.TemporaryDirectory() as tmp:
  published='--published' in sys.argv
  if published:
    baseline=Path(tmp)/'published'
    baseline.mkdir()
    for name,digest in {
        'Relay.exe':'14F2F4E5567862C253B1D552E2B5E9813816EF8B1C72AE450207248652E9F391',
        'Relay-Setup.exe':'B9D7FE48409746E3FA75D1276960F39BDA94794DB02B5E1E11AA923CBC804349',
    }.items():
        with urllib.request.urlopen('https://github.com/Zephyrex21/relay-download-manager/releases/download/v8.0.0/'+name,timeout=60) as response:
            payload=response.read(16000000)
        if hashlib.sha256(payload).hexdigest().upper()!=digest:
            raise RuntimeError('Unexpected v8.0.0 baseline for '+name)
        (baseline/name).write_bytes(payload)
  arch='x86' if '--x86' in sys.argv else 'x64'
  if '--from-82' in sys.argv:
    baseline=Path(tmp)/'previous82'
    baseline.mkdir()
    for kind,filename in [('Setup','Relay-Setup.exe'),('Standalone','Relay.exe')]:
        shutil.copyfile(root/'bin/releases/8.2.0-beta.1'/f'Relay-8.2.0-beta.1-{arch}-{kind}.exe',baseline/filename)
  for legacy in ([82] if '--from-82' in sys.argv else [80] if published or '--from-8' in sys.argv else [4,5,51,60,70,80]):
    data=Path(tmp)/('library'+str(legacy))
    previous=baseline if published or legacy==82 else root/('v'+str(legacy if legacy>=51 else legacy*10)+'-backup')
    binary=root/'bin/x86' if arch=='x86' else root
    if legacy in (80,82):
        for args in [[],[previous]]:
            subprocess.run([binary/'Relay-Setup.exe','/test',*args],check=True,timeout=90)
        print('PASS isolated clean install, upgrade, reinstall and uninstall')
    for version,source in [(legacy,previous),(83,binary)]:
        test=Path(tmp)/(str(legacy)+'-'+str(version))
        test.mkdir()
        shutil.copyfile(source/'Relay.exe',test/'Relay.exe')
        refs=['/r:'+str(net/'WPF'/(name+'.dll')) for name in ('WindowsBase','PresentationCore','PresentationFramework')]
        subprocess.run([net/'csc.exe','/nologo','/platform:'+('x64' if version==legacy and legacy!=82 else arch),'/out:check.exe','/r:Relay.exe','/r:System.Xaml.dll',*refs,'/define:V'+str(version)+';FROM'+str(legacy),root/'tests/Upgrade.cs'],cwd=test,check=True)
        subprocess.run([test/'check.exe',data],cwd=test,check=True,timeout=30)
