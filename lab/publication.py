"""Inject failures only into a disposable, framework-dependent copy of the worker."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from fixture import serve
from large_resume import transfer


def build(dotnet, root):
    source = Path(__file__).resolve().parents[1] / "hyperion"
    for project in ("Core", "Preview"):
        for file in (source / project).glob("*.cs"):
            text = file.read_text(encoding="utf8")
            if file.name == "Checkpoints.cs":
                mark = "JsonSerializer.Serialize(stream,map);"
                if text.count(mark) != 1:
                    raise ValueError(mark)
                text = text.replace(mark, mark + """
                if (map.Generation == 2) {
                    var fault = Environment.GetEnvironmentVariable("RELAY_LAB_CASE");
                    if (fault == "write") Environment.Exit(93);
                    if (fault == "full") throw new IOException("simulated disk full", unchecked((int)0x80070070));
                }""")
                mark = "File.Move(pending,path,replace);"
                if text.count(mark) != 1:
                    raise ValueError(mark)
                text = text.replace(mark, """
            if (map.Generation == 2 && Environment.GetEnvironmentVariable("RELAY_LAB_CASE") == "replace")
                Environment.Exit(93);
            """ + mark)
            if file.name == "HttpTransfer.cs":
                mark = "File.Move(staging, target, false);"
                if text.count(mark) != 1:
                    raise ValueError(mark)
                text = text.replace(mark, """
            if (Environment.GetEnvironmentVariable("RELAY_LAB_CASE") == "before") Environment.Exit(93);
            """ + mark + """
            if (Environment.GetEnvironmentVariable("RELAY_LAB_CASE") == "after") Environment.Exit(93);""")
            (root / (project + file.name)).write_text(text, encoding="utf8")
    (root / "Probe.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
      <Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
    </Project>""", encoding="utf8")
    subprocess.run([dotnet, "build", "-c", "Release", "--source", root, "--disable-build-servers"],
                   cwd=root, timeout=100, check=True)
    return root / "bin/Release/net10.0/Probe.dll"


def exercise(dotnet, probe, worker, folder, case, base, digest, requests):
    url = base + "/range"
    fields = [url, str(folder), digest, "1", "0", "Relay/Lab", "", "15", "30"]
    # Pre-supply acknowledgments so the test process is bounded by a timeout.
    data = base64.b64encode(json.dumps(fields).encode()) + b"\n" + b"ok\n" * 4096
    proc = subprocess.run([dotnet, probe, "--direct"], input=data, timeout=60,
                          env=dict(os.environ, RELAY_LAB_CASE=case), capture_output=True)
    if proc.returncode != (8 if case == "full" else 93):
        raise RuntimeError((case, proc.returncode, proc.stderr[-500:]))
    target = folder / "hyperion.bin"
    journal = folder / "hyperion.bin.partial.json"
    if case != "after":
        generation = 4 if case == "before" else 1
        if target.exists() or json.loads(journal.read_bytes())["Generation"] != generation:
            raise RuntimeError(f"{case} exposed incomplete data or lost the prior checkpoint")
        requests.clear()
        transfer(worker, folder, url, digest, False)
        if len([r for _, r in requests if r != "bytes=0-0"]) != 4 - generation:
            raise RuntimeError(f"{case} repeated a saved block")
    if hashlib.sha256(target.read_bytes()).hexdigest() != digest:
        raise RuntimeError(f"{case} incorrect published data")
    print("PASS", case, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("dotnet", type=Path)
    parser.add_argument("worker", type=Path)
    args = parser.parse_args()
    with TemporaryDirectory() as tmp, serve(4) as source:
        root = Path(tmp).resolve()
        probe = build(args.dotnet.resolve(), root)
        for case in ("write", "full", "replace", "before", "after"):
            folder = root / case
            folder.mkdir()
            exercise(args.dotnet.resolve(), probe, args.worker.resolve(), folder, case, *source)
