"""Check that release channels point to the expected published packages."""
from html.parser import HTMLParser
from pathlib import Path

root = Path(__file__).resolve().parents[2]
# The engineering branch may be ahead of the latest public preview.
version = '9.0.0-dev.7'
base = 'https://github.com/Zephyrex21/relay-download-manager/releases/download/'
readme = (root/'README.md').read_text(encoding='utf8')


# Keep the stable report link valid when merging the release branch.
assert "(docs/8.2.0.md)" in readme and (root / "docs/8.2.0.md").is_file()


class Downloads(HTMLParser):
    def __init__(self):
        super().__init__()
        self.channels = {}
        self.panels = {}
        self.depth = 0
        self.active = None

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if 'data-channel' in attrs:
            self.channels[attrs['data-channel']] = attrs['aria-pressed']
        if 'data-build' in attrs:
            self.active = attrs['data-build']
            assert self.active not in self.panels
            assert ('hidden' in attrs) == (self.active != 'stable')
            self.panels[self.active] = []
        if self.active:
            if tag == 'div':
                self.depth += 1
            if tag == 'a' and attrs.get('href','').endswith('.exe'):
                self.panels[self.active].append(attrs['href'])

    def handle_endtag(self,tag):
        if tag == 'div' and self.active:
            self.depth -= 1
            if not self.depth:
                self.active = None


page = Downloads()
page.feed((root/'website/index.html').read_text(encoding='utf8'))
assert page.channels == {'stable':'true','experimental':'false'}
assert set(page.channels) == set(page.panels)
for channel,label,arches,kinds in [
    ('stable','9.2.0',['x64','x86'],['Setup']),
    ('experimental',version,['x64','x86'],['Setup'])
]:
    expected = [f'{base}v{label}/Relay-{label}-{arch}-{kind}.exe' for arch in arches for kind in kinds]
    assert sorted(page.panels[channel]) == sorted(expected), (channel,page.panels[channel])
    assert all(link in readme for link in expected)
    print('PASS',channel,label,len(expected),'website and README links')

# Keep source snapshots distinct from releases with downloadable installers.
class History(HTMLParser):
    def __init__(self):
        super().__init__()
        self.current = None
        self.entries = {}
        self.sources = []

    def handle_starttag(self,tag,attrs):
        attrs=dict(attrs)
        if "data-version-id" in attrs:
            self.current=attrs["data-version-id"]
            assert self.current not in self.entries
            self.entries[self.current]=[]
        if tag=="a":
            link=attrs.get("href","")
            if self.current:
                self.entries[self.current].append(link)
            elif "/relay-download-manager/tree/" in link:
                self.sources.append(link)

    def handle_endtag(self,tag):
        if tag=="details":
            self.current=None


history=History()
history.feed((root/"website/index.html").read_text(encoding="utf8"))
assert list(history.entries)==["9.1.0","9.1.0-rc.1","9.0.0",*(f"9.0.0-dev.{i}" for i in range(7,0,-1)),"8.2.0","8.2.0-beta.1","8.1.0-beta.1","8.0.0"]
for label,links in history.entries.items():
    if label in {"9.0.0-dev.3","9.0.0-dev.4","9.0.0-dev.5"}:
        assert len(links)==1 and links[0].startswith("https://github.com/Zephyrex21/relay-download-manager/tree/")
        history.sources.append(links[0])
        continue
    arches=["x64","x86"] if label.startswith(("9.","8.2.")) else ["x64"]
    kinds=["Setup"] if label.startswith("9.") else ["Setup","Standalone"]
    files=[f"Relay-{label}-{arch}-{kind}.exe" for arch in arches for kind in kinds]
    if label=="8.1.0-beta.1":
        files=["Relay-Setup.exe","Relay.exe"]
    if label in {"9.1.0","9.1.0-rc.1"}:
        files.append(f"Relay-Companion-{label}.zip")
    files.append("SHA256SUMS.txt")
    wanted=[f"{base}v{label}/{name}" for name in files]
    wanted.append(base.replace("/download/","/tag/")+"v"+label)
    assert sorted(wanted)==sorted(links),label
assert len(set(history.sources))==3
print("PASS previous releases and three development snapshots")

page = (root/'website/index.html').read_text(encoding='utf8')
preview = page.split('id="hyperion"', 1)[1].split('</section>', 1)[0]
assert '9.2.0' in preview and 'data-version="stable"' in preview
assert 'blob/main/BENCHMARKS.md#dev-7-medium-file-ranges' in preview
assert '## Dev 7 medium-file ranges' in (root/'BENCHMARKS.md').read_text(encoding='utf8')
print("PASS Hyperion preview and benchmark reference")

companion = page.split('id="companion"',1)[1].split('</section>',1)[0]
for name in ('Relay-9.2.0-x64-Setup.exe','Relay-9.2.0-x86-Setup.exe','Relay-Companion-9.2.0.zip','SHA256SUMS.txt'):
    assert f'{base}v9.2.0/{name}' in companion
assert 'companion-privacy.html' in companion and 'docs/9.2.0.md' in companion
print("PASS Companion stable download links and setup guide")
