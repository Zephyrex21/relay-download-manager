"""Select the existing Framework compiler or the ARM64-capable .NET SDK compiler."""
import json
import os
from pathlib import Path
import shutil
import subprocess


def compiler(app, arm64=False):
    if not arm64:
        return [Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe']
    dotnet = Path(shutil.which('dotnet')).resolve()
    sdk = subprocess.check_output([dotnet, '--version'], text=True).strip()
    assets = json.loads((app/'arm64/obj/project.assets.json').read_text(encoding='utf8'))
    package = assets['libraries']['Microsoft.NETFramework.ReferenceAssemblies.net481/1.0.3']['path']
    refs = Path(assets['project']['restore']['packagesPath'])/package/'build/.NETFramework/v4.8.1'
    return [dotnet, dotnet.parent/f'sdk/{sdk}/Roslyn/bincore/csc.dll', '/noconfig', '/nostdlib+',
            *[f'/r:{refs}/{name}.dll' for name in
              ('mscorlib','System','System.Core','System.Xml','System.IO.Compression')]]
