"""Smoke test packaged messaging with Chrome for Testing and temporary HKCU registration."""
import base64, hashlib, json, os, pathlib, shutil, subprocess, sys, tempfile, uuid, winreg
root=pathlib.Path(__file__).resolve().parents[1]
arch='x86' if '--x86' in sys.argv else 'x64'
net=pathlib.Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
    folder=pathlib.Path(tmp).resolve()
    host="com.relaytests.h"+uuid.uuid4().hex
    exe=folder/'fixture.exe'
    shutil.copyfile(root/'bin/sample'/arch/'Relay.Hyperion.exe',folder/'Relay.Hyperion.exe')
    shutil.copyfile((root/'bin/x86' if arch=='x86' else root)/'Relay.exe',folder/'Relay.exe')
    subprocess.run([net/'csc.exe','/nologo','/platform:'+arch,'/out:fixture.exe','/r:Relay.exe',root/'tests/NativeHost.cs'],cwd=folder,check=True)
    ext=folder/'Browser'
    shutil.copytree(root/'Browser',ext)
    for script in [ext/'worker.js',ext/'popup.js']:
        script.write_text(script.read_text(encoding='utf8').replace('com.relaydownloads.companiondev',host),encoding='utf8')
    manifest_file=ext/'manifest.json'
    extension=json.loads(manifest_file.read_text(encoding='utf8'))
    assert not extension.get('host_permissions')
    # Grant the disposable browser only the controlled fixture origin.
    extension['host_permissions']=['http://127.0.0.1/*']
    manifest_file.write_text(json.dumps(extension),encoding='utf8')
    key=extension['key']
    digest=hashlib.sha256(base64.b64decode(key)).hexdigest()[:32]
    origin='chrome-extension://'+''.join(chr(97+int(c,16)) for c in digest)+'/'
    manifest=folder/'host.json'
    manifest.write_text(json.dumps(dict(name=host,path=str(exe),description="Relay test",type="stdio",allowed_origins=[origin])))
    branches = ['Software\\'+browser+'\\NativeMessagingHosts\\'+host for browser in
                (r'Google\Chrome',r'Microsoft\Edge',r'BraveSoftware\Brave-Browser')]
    try:
        denied=host+'denied'
        deny_manifest=folder/'denied.json'
        deny_manifest.write_text(json.dumps(dict(name=denied,path=str(exe),description="Relay authorization test",
            type="stdio",allowed_origins=['chrome-extension://'+'a'*32+'/'])))
        for branch in branches:
            for key,config in [(branch,manifest),(branch+'denied',deny_manifest)]:
                with winreg.CreateKey(winreg.HKEY_CURRENT_USER,key) as registry:
                    winreg.SetValueEx(registry,'',0,winreg.REG_SZ,str(config))
        subprocess.run(['node',root/'tests/native.cjs',str(folder),origin,arch,denied],check=True,timeout=90)
    finally:
        for branch in branches:
            for key in [branch,branch+'denied']:
                try: winreg.DeleteKey(winreg.HKEY_CURRENT_USER,key)
                except FileNotFoundError: pass
