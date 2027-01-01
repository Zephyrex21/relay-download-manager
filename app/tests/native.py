"""Smoke test packaged messaging with Chrome for Testing and temporary HKCU registration."""
import base64, hashlib, json, os, pathlib, shutil, subprocess, sys, tempfile, uuid, winreg
from windows_compiler import compiler
root=pathlib.Path(__file__).resolve().parents[1]
arch='arm64' if '--arm64' in sys.argv else 'x86' if '--x86' in sys.argv else 'x64'
binary=root if arch=='x64' else root/'bin'/arch
dev='--dev' in sys.argv
rc='--rc' in sys.argv
rc94='--rc94' in sys.argv
stable='--stable93' in sys.argv
stable94='--stable94' in sys.argv
with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
    folder=pathlib.Path(tmp).resolve()
    host="com.relaytests.h"+uuid.uuid4().hex
    exe=folder/'fixture.exe'
    shutil.copyfile(root/'bin/sample'/arch/'Relay.Hyperion.exe',folder/'Relay.Hyperion.exe')
    shutil.copyfile(binary/'Relay.exe',folder/'Relay.exe')
    subprocess.run([*compiler(root,arch=='arm64'),'/nologo','/platform:'+arch,'/out:fixture.exe','/r:Relay.exe',root/'tests/NativeHost.cs'],cwd=folder,check=True)
    startup=stable or stable94 or rc or rc94 or '--startup' in sys.argv
    if startup or (arch=='arm64' and not dev):
        mode='--desktop-startup' if startup else '--arm64-registration'
        subprocess.run([exe,mode],cwd=folder,check=True,timeout=55)
    ext=folder/'Browser'
    source=binary if arch=='arm64' else root/'bin/stable94' if stable94 else root/'bin/rc94' if rc94 else root/'bin/stable93' if stable else root/'bin/rc' if rc else root/'bin/dev' if dev else root
    shutil.copytree(source/'Browser',ext)
    host_suffix=('companion94' if stable94 else 'companion94rc' if rc94 else 'companion93' if stable else 'companion93rc' if rc else 'companion94dev6' if dev else 'companion92')+('arm' if arch=='arm64' else '')
    for script in [ext/'worker.js',ext/'popup.js']:
        content=script.read_text(encoding='utf-8-sig')
        assert 'com.relaydownloads.'+host_suffix in content
        script.write_text(content.replace('com.relaydownloads.'+host_suffix,host),encoding='utf8')
    manifest_file=ext/'manifest.json'
    extension=json.loads(manifest_file.read_text(encoding='utf-8-sig'))
    assert not extension.get('host_permissions')
    # Grant the disposable browser only the controlled fixture origin.
    extension['host_permissions']=['http://127.0.0.1/*','http://localhost/*']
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
