"""Exercise synthetic legacy state. Never read an installed library."""
from pathlib import Path
import argparse, hashlib, json, os, shutil, subprocess, tempfile

here=Path(__file__).resolve().parent
parser=argparse.ArgumentParser()
parser.add_argument('--host',type=Path,required=True)
parser.add_argument('--probe',type=Path,required=True)
parser.add_argument('--legacy',type=Path,required=True)
parser.add_argument('--arch',choices=['x86','x64'],required=True)
parser.add_argument('--version',choices=['8.0','8.2','8.3'],required=True)
parser.add_argument('--generate',action='store_true')
args=parser.parse_args()
gold=here/'golden'/('v'+args.version+'.xml')
compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'

def fingerprint(folder):
    return {str(p.relative_to(folder)):hashlib.sha256(p.read_bytes()).hexdigest().upper()
            for p in folder.rglob('*') if p.is_file()}

with tempfile.TemporaryDirectory() as tmp:
    root=Path(tmp).resolve()
    library=root/'legacy'
    shutil.copyfile(args.legacy,root/'Relay.exe')
    command=[compiler,'/nologo','/platform:'+args.arch,'/r:Relay.exe','/out:legacy-test.exe']
    if args.version=='8.3':
        command.append('/define:RULES')
    subprocess.run(command+[here/'LegacyFixture.cs'],cwd=root,check=True)
    legacy=lambda mode: subprocess.run([root/'legacy-test.exe',mode,library],check=True,timeout=30)
    legacy('seed')
    xml=library/'library.xml'
    import xml.sax.saxutils as escape
    path=escape.escape(str(library)).encode()
    normalized=xml.read_bytes().replace(path,b'__ISOLATED_FOLDER__').replace(b'\r\n',b'\n')
    if args.generate:
        assert b'Users\\' not in normalized and b'__ISOLATED_FOLDER__' in normalized
        gold.parent.mkdir(exist_ok=True)
        gold.write_bytes(normalized)
    expected=gold.read_bytes().replace(b'\r\n',b'\n')
    # XmlSerializer can reorder namespace declarations between processes.
    # Compare XML semantics here, then require exact bytes for migration below.
    from xml.etree.ElementTree import canonicalize
    if canonicalize(normalized)!=canonicalize(expected):
        import difflib
        print(''.join(difflib.unified_diff(expected.decode().splitlines(True),normalized.decode().splitlines(True),n=0))[:600])
        raise AssertionError('Legacy schema differs from golden')
    xml.write_bytes(normalized.replace(b'__ISOLATED_FOLDER__',path).replace(
        b'</Library>',b'<FutureSetting>preserve</FutureSetting></Library>'))
    original=fingerprint(library)
    dest=root/'candidate'
    def stage(code):
        result=subprocess.run([args.host,args.probe,args.arch,library,dest],timeout=35)
        assert result.returncode==code, result.returncode
    stage(0)
    assert json.loads((dest/'manifest.json').read_bytes())==original
    copy=fingerprint(dest)
    del copy['manifest.json']
    assert original==copy
    stage(4)
    assert original==fingerprint(library)
    # Simulate abandoning a broken candidate and reopening the old binary.
    (dest/'library.xml').write_bytes(b'broken candidate')
    legacy('rollback')
    assert original==fingerprint(library)
    dest=root/'failed'
    piece=next(library.rglob('1.part'))
    for damaged in (b'',b'x'*2049):
        piece.write_bytes(damaged)
        stage(4)
        assert not dest.exists()
    xml.write_bytes(b'<Library>')
    stage(4)
    assert not dest.exists()
    print('PASS duplicate destination, rollback, missing bytes, oversized part and malformed XML')
