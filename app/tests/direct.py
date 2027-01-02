"""Drive the installed .NET Framework queue and the packaged Hyperion worker."""
import argparse, hashlib, os, shutil, subprocess, sys, tempfile, threading, urllib.request
from pathlib import Path
app=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(app.parent/'lab'))
from fixture import serve, block
from windows_compiler import compiler
parser=argparse.ArgumentParser()
parser.add_argument('--public',action='store_true')
parser.add_argument('--x86',action='store_true')
parser.add_argument('--arm64',action='store_true')
parser.add_argument('--dev',action='store_true',help='Migrate from the published 9.2 Stable profile and ARM64 Preview where supported.')
parser.add_argument('--stable93',action='store_true',help='Validate migration from the published 9.2 profiles and 9.3 RC1.')
parser.add_argument('--dev94',action='store_true',help='Validate migration from the published 9.3 Stable installers.')
parser.add_argument('--migration',action='store_true',help='Resume copies made from both published Relay 9 profiles.')
parser.add_argument('--worker-checks',action='store_true',
                    help='Run worker launch and missing-part recovery checks only.')
parser.add_argument('--mode',action='append',help='Run only the selected direct-transfer fixture(s).')
parser.add_argument('--rc1-fixture',type=Path,help='Directory containing the validated RC1 installers.')
parser.add_argument('--rc94-fixture',type=Path,help='Directory containing the exact 9.4 RC1 CI installers.')
parser.add_argument('--mounted-recovery-root',type=Path,help='Fresh disposable VHD verified by mounted-recovery.ps1.')
args=parser.parse_args()
arch='arm64' if args.arm64 else 'x86' if args.x86 else 'x64'
binary=app if arch=='x64' else app/'bin'/arch
csc=compiler(app,args.arm64)

with tempfile.TemporaryDirectory() as tmp:
    root=Path(tmp).resolve()
    shutil.copyfile(binary/'Relay.exe',root/'Relay.exe')
    shutil.copyfile(app/'bin/sample'/arch/'Relay.Hyperion.exe',root/'Relay.Hyperion.exe')
    subprocess.run([*csc,'/nologo','/platform:'+arch,'/r:Relay.exe','/out:direct.exe',app/'tests/Direct.cs'],cwd=root,check=True)

    def run(folder,url,mode,*extra):
        print(arch,mode,flush=True)
        # Isolate the code page change from the caller's console.
        flags=subprocess.CREATE_NO_WINDOW if mode=='utf8' else 0
        subprocess.run([root/'direct.exe',folder,url,mode,*extra],cwd=root,check=True,timeout=90,creationflags=flags)

    if args.mounted_recovery_root:
        volume = args.mounted_recovery_root.resolve()
        verified = os.environ.get('RELAY_DISPOSABLE_VHD_ROOT')
        mib = 1024 * 1024
        if (os.environ.get('RUNNER_ENVIRONMENT') != 'github-hosted' or not verified or
                not volume.samefile(verified) or volume != Path(volume.anchor) or
                volume.drive.casefold() == Path(tempfile.gettempdir()).drive.casefold() or
                not 120 * mib <= shutil.disk_usage(volume).total <= 192 * mib):
            raise SystemExit('Refusing low-space fixture outside the verified disposable CI VHD')
        with serve(16) as (base,digest,_), tempfile.TemporaryDirectory(dir=volume) as isolated:
            path = Path(isolated).resolve()
            run(path,base+'/range','pause')
            partials = [file for file in path.rglob('hyperion.bin.partial*') if file.is_file()]
            assert len(partials) == 2,partials
            snapshots = {file: hashlib.sha256(file.read_bytes()).hexdigest() for file in partials}
            filler = path/'fixture-fill.bin'
            with filler.open('xb') as output:
                block_size = bytes(mib)
                count = 0
                while shutil.disk_usage(volume).free > 3 * mib:
                    if count >= 192:
                        raise RuntimeError('Disk allocation did not reduce free space')
                    output.write(block_size)
                    count += 1
                output.flush()
                os.fsync(output.fileno())
            run(path,base+'/range','resume-low-space')
            assert all(hashlib.sha256(file.read_bytes()).hexdigest() == saved for file,saved in snapshots.items())
            filler.unlink()
            run(path,base+'/range','resume')
            assert hashlib.sha256((path/'test.bin').read_bytes()).hexdigest() == digest
            print('PASS mounted VHD refused low-space resume, retained the checkpoint bytes and recovered after space returned')
    elif args.migration:
        # Extract the original desktop and its matching worker from the actual
        # release setups. Fixtures use disposable paths and never run setup.
        source=(root/'Extract.cs')
        source.write_text("""
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
class Extract {
    static void Main(string[] args){
        var setup=Assembly.LoadFile(args[0]);
        using(var input=setup.GetManifestResourceStream("Relay.payload"))
        using(var output=File.Create("Relay.exe"))input.CopyTo(output);
        using(var input=setup.GetManifestResourceStream("Relay.sample.gz"))
        using(var gzip=new GZipStream(input,CompressionMode.Decompress))
        using(var output=File.Create("Relay.Hyperion.exe"))gzip.CopyTo(output);
    }
}
""",encoding='ascii')
        extractors={}

        versions={
            '9.1.0':{'x64':'E88F48091FF555D1704AFD4F996E3CFD1131C8EC1FA21DEE10B68989D3E1E7F6',
                     'x86':'17AF30ABEB97DEE512620F19EF395DC4A0306F1B9D106C8D1E598A23DBBEFBB5'},
            '9.0.0':{'x64':'1C3191D7F48FEC78BFA372DA13A82D0E85787299BEA25FAFEFD84E67C5B78246',
                     'x86':'2DAD51E200F69A0B31957FDDCF877779FD615AD5CFA35F6EE81AC77A4313F1C0'},
            '9.1.0-rc.1':{'x64':'6C43620FC1D95ACCBBC4E9C72F16364C2711FA977CA15EE322097D45BDBC5C96',
                          'x86':'14620C2AECD23086FBFB335AB0D131ED8EFE35F80B00DBE006A8B4C422F375CF'}
        }
        if args.arm64 or args.dev or args.stable93:
            versions={'9.2.0':{
                'x64':'E88AA156C75361D934392FF2709C841DCC10C0E3FF3B33C14B306CAD017E7D91',
                'x86':'6BABE0703CD7989101028EDD53243F951210E09F341F4CC2735317B35A28B510'}}
        if args.arm64 and (args.dev or args.stable93):
            versions['9.2.1-arm64.1']={
                'arm64':'377BB4A1A4A6349D7B2A8E2BC57875A0BD87EB26327823217278F50C0A02B369'}
        if args.stable93:
            versions['9.3.0-rc.1']={
                'x64':'373FAB3CAC634DFE31C1D15F8D2F6D6F4DD49E74858A4615278A8C9FF7A929F8',
                'x86':'F329D2F84B10973C5710B11B96AFF822D190FFC148F91CE6DE55DFEA6AF35F82'}
            if args.arm64:
                versions['9.3.0-rc.1-native']=dict(arm64='7D36217A41D181A6A19478D9A49742DCB49E6416ABCCDB272D21B39F8E277972')
        if args.dev94:
            versions={'9.3.0':{
                'x64':'FDC22B3560762A3FCCAF05E33400291F76837E1B29549F4CA0C9B1D5845DCB0C',
                'x86':'30D28693C99D689F2E9B3854A496C01DD9EEC343A001A583ABA82E5C44FE4C40'}}
            if args.arm64:
                versions['9.3.0-native']=dict(arm64='51793D74BCEC535839310CCC91244E1A86BB41A258598FBA107ACAB4BABA4671')
        if args.rc1_fixture:
            versions['9.2.0-rc.1']={
                'x64':'068FB17EF2821A015AA96D683CDE9877493B8719870CC1CFCC957F533EA242BB',
                'x86':'0CA149A5FEB1028FF057295AA5FDF9E38E0BDE6FC69231ABA0A3A1DCBDBC38C2'}
        if args.rc94_fixture:
            if args.arm64:
                versions['9.4.0-rc.1']=dict(arm64='0010170C5B39FE1ACAF08703E9327A6F2BAA97791D633224B5BC9011764344D6')
            else:
                versions['9.4.0-rc.1']={
                    'x64':'64C27DCF428E3CBB1E4F292FE492B75EEA46AE1C2727B11B7F06DDCAA1162356',
                    'x86':'B2960B75F9172891C0C6F302B9E42A1073A8028F213E167F6BB194C4DF84C064'}
        with serve(4) as (base,digest,_):
            for version,checksums in versions.items():
                fixture_arch='arm64' if 'arm64' in checksums else 'x64' if args.arm64 else arch
                if fixture_arch not in extractors:
                    extractor=root/f'extract-{fixture_arch}.exe'
                    subprocess.run([*csc,'/nologo','/platform:'+fixture_arch,'/out:'+str(extractor),source],cwd=root,check=True)
                    extractors[fixture_arch]=extractor
                fixture=root/version
                fixture.mkdir()
                release_version=version.removesuffix('-native')
                name=f'Relay-{release_version}-{fixture_arch}-Setup.exe'
                published=app/'bin'/('published' if version=='9.0.0' else 'distribution')/version/name
                if version=='9.2.1-arm64.1':
                    published=app/'bin'/'arm64-preview-public'/name
                if version=='9.1.0' and (app/'bin'/'public91-verified'/arch/name).is_file():
                    published=app/'bin'/'public91-verified'/arch/name
                if version=='9.2.0-rc.1':
                    published=args.rc1_fixture.resolve()/name
                    if not published.is_file() or hashlib.sha256(published.read_bytes()).hexdigest().upper()!=checksums[arch]:
                        raise ValueError(f'Invalid local RC1 fixture: {published}')
                if version=='9.4.0-rc.1':
                    published=args.rc94_fixture.resolve()/name
                    if not published.is_file() or hashlib.sha256(published.read_bytes()).hexdigest().upper()!=checksums[fixture_arch]:
                        raise ValueError(f'Invalid 9.4 RC1 fixture: {published}')
                if published.is_file() and hashlib.sha256(published.read_bytes()).hexdigest().upper()==checksums[fixture_arch]:
                    setup=published
                else:
                    setup=fixture/name
                    url=f'https://github.com/Zephyrex21/relay-download-manager/releases/download/v{release_version}/{name}'
                    with urllib.request.urlopen(url,timeout=90) as response, setup.open('wb') as output:
                        shutil.copyfileobj(response,output)
                assert hashlib.sha256(setup.read_bytes()).hexdigest().upper()==checksums[fixture_arch], (version,fixture_arch,'unexpected installer digest')
                subprocess.run([extractors[fixture_arch],setup],cwd=fixture,check=True)
                if version=='9.1.0':
                    previous_setup=fixture/'Relay-Setup.exe'
                    if setup!=previous_setup:
                        shutil.copyfile(setup,previous_setup)
                    candidate=(app/'bin/x86' if args.x86 else app)/'Relay-Setup.exe'
                    for baseline in ([],[fixture]):
                        subprocess.run([candidate,'/test',*baseline],check=True,timeout=90)
                    print('PASS',arch,'isolated clean install, 9.1 setup upgrade, reinstall and uninstall',flush=True)
                subprocess.run([*csc,'/nologo','/platform:'+fixture_arch,'/r:Relay.exe','/out:direct.exe',
                                app/'tests/Direct.cs'],cwd=fixture,check=True)
                old=fixture/'old-profile'
                new=fixture/'new-profile'
                url=base+'/range'
                subprocess.run([fixture/'direct.exe',old,url,'seed-library'],cwd=fixture,check=True,timeout=60)
                checkpoint=next(old.glob('.relay-*/hyperion.bin.partial.json'))
                originals={file:file.read_bytes() for file in [old/'library.xml',checkpoint,
                           checkpoint.with_suffix(''),next(old.glob('.relay-*/0.part'))]}
                checkpoint.rename(checkpoint.with_suffix('.backup'))
                try:
                    subprocess.run([root/'direct.exe',new,url,'reject-library',old],cwd=root,check=True,timeout=35)
                    assert not (new/'library.xml').exists()
                finally:
                    checkpoint.with_suffix('.backup').rename(checkpoint)
                subprocess.run([root/'direct.exe',new,url,'migrate-library',old],cwd=root,check=True,timeout=60)
                result=old/'test.bin'
                assert hashlib.sha256(result.read_bytes()).hexdigest()==digest
                assert all(file.read_bytes()==data for file,data in originals.items())
                result.rename(fixture/'migrated-output.bin')
                subprocess.run([fixture/'direct.exe',old,url,'rollback-library'],cwd=fixture,check=True,timeout=60)
                assert hashlib.sha256(result.read_bytes()).hexdigest()==digest
                print('PASS',arch,version,'published library migration, checksum and rollback',flush=True)
    elif args.public:
        url='https://raw.githubusercontent.com/Zephyrex21/relay-download-manager/41158244ba93f63b6f51298d155776964937a0ba/README.md'
        expected=root/'reference.md'
        subprocess.run(['curl.exe','--fail','--silent','--show-error','--max-time','30',url,'-o',expected],check=True)
        run(root/'public',url,'public')
        data=(root/'public/test.bin').read_bytes()
        assert data==expected.read_bytes()
        assert hashlib.sha256(data).hexdigest()=='383d79457834de04879e2cf5aa3c2b8ae1a23785853200547889d299cf50da9b'
        print('PASS public HTTPS',arch,len(data),hashlib.sha256(data).hexdigest())
        subprocess.run([*csc,'/nologo','/platform:'+arch,'/r:Relay.exe','/out:public.exe',app/'tests/PublicLink.cs'],
                       cwd=root,check=True)
        subprocess.run([root/'public.exe',root/'public-standard',expected,url],cwd=root,check=True,timeout=90)
        print('PASS Standard public HTTPS',arch,len(data))
    else:
        # Hold one range until a second job can borrow a released slot.
        peer=threading.Event()
        def hold_tail(path,interval):
            if path=='/ignore':
                peer.set()
            elif path=='/range' and interval=='bytes=3145728-4194303' and not peer.is_set():
                if not peer.wait(12):
                    raise TimeoutError("Peer was blocked by a completed range")
        peer.set()
        with serve(4,before_response=hold_tail) as (base,digest,requests):
            for i,(case,mode) in enumerate([
                ('range','normal'),('ignore','normal'),('weak','normal'),('range','pause'),
                ('range','collision'),('range','limited'),('range','bad-digest'),('wrong','invalid'),
                ('changed','invalid'),('drop','invalid'),('redirect','invalid'),('redirect','redirect-fallback'),('range','reserve'),
                ('slow','cancel'),('range','staged'),('range','corrupt'),('range','resized'),
                ('retry503','retry'),('range','mixed'),('range','utf8'),('ignore','share'),
                ('broken-once','suffix'),('broken-changed','reject'),
                ('broken-twice','reject'),('broken-budget','reject'),('range','tail'),
                ('range','global-share'),('range','queue-share'),('range','queue-aging'),('retry429','origin-cooldown'),
                ('401','access-denied'),
                ('range','browser-size'),('range','missing-part'),('range','worker-mismatch')]):
                if args.worker_checks and mode not in ('browser-size','normal','missing-part','worker-mismatch','redirect-fallback'):
                    continue
                if args.mode and mode not in args.mode:
                    continue
                folder=root/str(i)
                url=base+'/'+case
                start=len(requests)
                if mode in ('staged','corrupt'):
                    folder.mkdir()
                    (folder/'fixture').write_bytes(b''.join(block(i) for i in range(64)))
                if mode=='tail':
                    peer.clear()
                if mode == 'worker-mismatch':
                    worker = root/'Relay.Hyperion.exe'
                    length = worker.stat().st_size
                    with worker.open('ab') as stream:
                        stream.write(b'\x00')
                    try:
                        run(folder,url,mode)
                    finally:
                        with worker.open('r+b') as stream:
                            stream.truncate(length)
                elif mode=='origin-cooldown':
                    with serve(4) as (alternate,alternate_digest,_):
                        run(folder,url,mode,alternate+'/range')
                        assert hashlib.sha256((folder/'throttled (2).bin').read_bytes()).hexdigest()==alternate_digest
                else:
                    run(folder,url,mode)
                if mode in ('staged','corrupt','missing-part','worker-mismatch'):
                    assert len(requests)==start
                if mode=='retry':
                    assert requests[start:start+2]==[('/retry503','bytes=0-0')]*2
                if mode=='origin-cooldown':
                    assert requests[start]==('/retry429','bytes=0-0') and sum(
                        path=='/retry429' for path,interval in requests[start:])==1
                if mode=='access-denied':
                    assert requests[start:]==[('/401','bytes=0-0')]
                if mode in ('suffix','reject'):
                    observed=[interval for _,interval in requests[start:]]
                    last='bytes=0-1048575' if case=='broken-budget' else 'bytes=524288-1048575'
                    expected=['bytes=0-0','bytes=0-1048575',last]
                    if mode=='suffix':
                        expected.extend(f'bytes={i*1048576}-{(i+1)*1048576-1}' for i in range(1,4))
                    assert observed==expected, (case,observed)
                if mode=='share':
                    assert hashlib.sha256((folder/'peer.bin').read_bytes()).hexdigest()==digest
                if mode in ('mixed','tail','global-share','queue-share'):
                    assert hashlib.sha256((folder/'standard.bin').read_bytes()).hexdigest()==digest
                if mode=='pause':
                    start=len(requests)
                    run(folder,url,'resume')
                    assert len(requests)-start<5
                if mode in ('browser-size','bad-digest','invalid','reserve','cancel','corrupt','resized','reject','missing-part','worker-mismatch','access-denied'):
                    assert not (folder/'test.bin').exists()
                else:
                    file=folder/('test (2).bin' if mode=='collision' else 'test.bin')
                    assert hashlib.sha256(file.read_bytes()).hexdigest()==digest
                print('PASS',case,mode,flush=True)
