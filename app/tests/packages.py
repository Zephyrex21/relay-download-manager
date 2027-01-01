"""Check the actual public filenames, PE headers, payload bytes and hashes."""
from pathlib import Path
import gzip, hashlib, json, struct, sys, zipfile

root = Path(__file__).resolve().parents[1]
arm64 = '--arm64' in sys.argv
rc = '--rc' in sys.argv
rc94 = '--rc94' in sys.argv
stable = '--stable93' in sys.argv
stable94 = '--stable94' in sys.argv
browser = root/('bin/arm64/Browser' if arm64 else 'bin/stable94/Browser' if stable94 else 'bin/rc94/Browser' if rc94 else 'bin/stable93/Browser' if stable else 'bin/rc/Browser' if rc else 'bin/dev/Browser' if '--dev' in sys.argv else 'Browser')
version = json.loads((browser/'manifest.json').read_text(encoding='utf-8-sig'))['version_name']
package = version+'-arm64' if (rc or rc94 or stable or stable94) and arm64 else version
release = root/'bin/releases'/package
if rc:
    assert version == '9.3.0-rc.1'
if rc94:
    assert version == '9.4.0-rc.1'
    assert json.loads((browser/'manifest.json').read_text(encoding='utf-8-sig'))['version'] == '9.4.0.101'
if stable:
    assert version == '9.3.0'
    assert json.loads((browser/'manifest.json').read_text(encoding='utf-8-sig'))['version'] == '9.3.0.102'
if stable94:
    assert version == '9.4.1'
    assert json.loads((browser/'manifest.json').read_text(encoding='utf-8-sig'))['version'] == '9.4.1.0'
name=f'Relay-Companion-{package}.zip'
with zipfile.ZipFile(release/name) as extension:
    files = {file.name: file.read_bytes() for file in browser.iterdir() if file.is_file()}
    assert set(extension.namelist()) == set(files)
    assert all(extension.read(name) == data for name, data in files.items())
    print('PASS extension archive matches unpacked files')
manifest = {name:digest for digest,name in (line.split() for line in
            (release/'SHA256SUMS.txt').read_text('ascii').splitlines())}
assert len(manifest)==(3 if arm64 else 5)
assert hashlib.sha256((release/name).read_bytes()).hexdigest().upper()==manifest[name]
assert json.loads(files['manifest.json'].decode('utf-8-sig'))['key'] == json.loads((root/'Browser/manifest.json').read_text(encoding='utf8'))['key']
targets = [('arm64',0xaa64,root/'bin/arm64')] if arm64 else [('x86',0x14c,root/'bin/x86'),('x64',0x8664,root)]
if stable94:
    icon=(root/'Relay.ico').read_bytes()
    assert struct.unpack_from('<3H',icon)==(0,1,10)
    entries=[struct.unpack_from('<BBBBHHII',icon,6+16*i) for i in range(10)]
    assert [(entry[0] or 256,entry[1] or 256) for entry in entries] == [(n,n) for n in (16,20,24,32,40,48,64,96,128,256)]
    icon_frames=[icon[offset:offset+length] for *_,length,offset in entries]
    assert all(frame.startswith(b'\x89PNG\r\n\x1a\n') and frame[25]==6 for frame in icon_frames)
    for filename,size in [('icon-16.png',16),('icon-32.png',32),('icon.png',48),('icon-128.png',128)]:
        assert struct.unpack_from('>2I',files[filename],16)==(size,size) and files[filename][25]==6
for arch, machine, folder in targets:
    for kind, original in [('Setup','Relay-Setup.exe'),('Standalone','Relay.exe')]:
        name=f'Relay-{version}-{arch}-{kind}.exe'
        data=(release/name).read_bytes()
        assert data==(folder/original).read_bytes()
        assert hashlib.sha256(data).hexdigest().upper()==manifest[name]
        pe=struct.unpack_from('<I',data,60)[0]
        assert data[pe:pe+4]==b'PE\x00\x00'
        assert struct.unpack_from('<H',data,pe+4)[0]==machine
        if stable94:
            assert all(frame in data for frame in icon_frames), 'Executable does not embed the Relay Flux icon frames'
        if kind=='Standalone':
            assert all(payload in data for payload in files.values()), 'Bundled Companion differs from its ZIP'
        if kind=='Setup':
            assert (folder/'Relay.exe').read_bytes() in data
            sample = root/'bin/sample'/arch/'Relay.Hyperion.exe'
            compressed = sample.with_suffix('.exe.gz')
            if version.startswith('9.'):
                payload = compressed.read_bytes()
                assert payload in data
                assert gzip.decompress(payload) == sample.read_bytes()
                worker = sample.read_bytes()
                worker_pe = struct.unpack_from('<I',worker,60)[0]
                assert worker[worker_pe:worker_pe+4]==b'PE\x00\x00'
                assert struct.unpack_from('<H',worker,worker_pe+4)[0]==machine
            print('SIZE', name, len(data), 'bytes')
        print('PASS',name,'architecture, payload and digest')
