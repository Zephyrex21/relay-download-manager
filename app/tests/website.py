"""Check that release channels point to the expected published packages."""
from html.parser import HTMLParser
from pathlib import Path
import json

root = Path(__file__).resolve().parents[2]
manifest = json.loads((root/'app/Browser/manifest.json').read_text(encoding='utf8'))
version = manifest['version_name']
base = 'https://github.com/Zephyrex21/relay-download-manager/releases/download/'
readme = (root/'README.md').read_text(encoding='utf8')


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
assert page.channels == {'stable':'true','beta':'false','experimental':'false'}
assert set(page.channels) == set(page.panels)
for channel,label,arches,kinds in [
    ('stable','8.0.0',['x64'],['Setup','Standalone']),
    ('beta','8.2.0-beta.1',['x64','x86'],['Setup','Standalone']),
    ('experimental',version,['x64','x86'],['Setup'])
]:
    expected = [f'{base}v{label}/Relay-{label}-{arch}-{kind}.exe' for arch in arches for kind in kinds]
    assert sorted(page.panels[channel]) == sorted(expected), (channel,page.panels[channel])
    assert all(link in readme for link in expected)
    print('PASS',channel,label,len(expected),'website and README links')
