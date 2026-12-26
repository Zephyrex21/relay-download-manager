"""Check the actual public filenames, PE headers, payload bytes and hashes."""
from pathlib import Path
import gzip, hashlib, json, struct, zipfile

root = Path(__file__).resolve().parents[1]
version = json.loads((root/'Browser/manifest.json').read_text(encoding='utf8'))['version_name']
release = root/'bin/releases'/version
with zipfile.ZipFile(release/f'Relay-Companion-{version}.zip') as extension:
    files = {file.name: file.read_bytes() for file in (root/'Browser').iterdir() if file.is_file()}
    assert set(extension.namelist()) == set(files)
    assert all(extension.read(name) == data for name, data in files.items())
    print('PASS extension archive matches unpacked files')
manifest = {name:digest for digest,name in (line.split() for line in
            (release/'SHA256SUMS.txt').read_text('ascii').splitlines())}
assert len(manifest)==6
for suffix in ('.zip','-Store.zip'):
    name=f'Relay-Companion-{version}'+suffix
    assert hashlib.sha256((release/name).read_bytes()).hexdigest().upper()==manifest[name]
with zipfile.ZipFile(release/f'Relay-Companion-{version}-Store.zip') as store:
    assert set(store.namelist()) == set(files)
    expected=json.loads(files['manifest.json'])
    del expected['key']
    assert json.loads(store.read('manifest.json')) == expected
    assert all(store.read(name)==data for name,data in files.items() if name!='manifest.json')
    assert all(icon in store.namelist() for icon in expected['icons'].values())
print('PASS store archive, development key removal, icons and ZIP digests')
for arch, machine, folder in [('x86',0x14c,root/'bin/x86'),('x64',0x8664,root)]:
    for kind, original in [('Setup','Relay-Setup.exe'),('Standalone','Relay.exe')]:
        name=f'Relay-{version}-{arch}-{kind}.exe'
        data=(release/name).read_bytes()
        assert data==(folder/original).read_bytes()
        assert hashlib.sha256(data).hexdigest().upper()==manifest[name]
        pe=struct.unpack_from('<I',data,60)[0]
        assert data[pe:pe+4]==b'PE\x00\x00'
        assert struct.unpack_from('<H',data,pe+4)[0]==machine
        if kind=='Setup':
            assert (folder/'Relay.exe').read_bytes() in data
            sample = root/'bin/sample'/arch/'Relay.Hyperion.exe'
            compressed = sample.with_suffix('.exe.gz')
            if version.startswith('9.'):
                payload = compressed.read_bytes()
                assert payload in data
                assert gzip.decompress(payload) == sample.read_bytes()
            print('SIZE', name, len(data), 'bytes')
        print('PASS',name,'architecture, payload and digest')
