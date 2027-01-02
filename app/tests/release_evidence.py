"""Generate an incomplete CycloneDX inventory and candidate evidence from verified artifacts."""
import argparse
import hashlib
import json
import re
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("packages", type=Path, help="Staged installers and SHA256SUMS.txt")
    parser.add_argument("--commit", required=True)
    parser.add_argument("--run-url", required=True)
    parser.add_argument("--nuget-assets", type=Path, action="append", default=[])
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9a-f]{40}", args.commit):
        parser.error("use the full tested Git commit SHA")
    if not re.fullmatch(r"https://github\.com/Zephyrex21/relay-download-manager/actions/runs/[0-9]+", args.run_url):
        parser.error("use the GitHub Actions run URL")
    if args.out.resolve().is_relative_to(args.packages.resolve()):
        parser.error("store evidence separately from the verified release files")

    files = {}
    for line in (args.packages / "SHA256SUMS.txt").read_text(encoding="ascii").splitlines():
        digest, name = line.split(maxsplit=1)
        if not re.fullmatch(r"[A-Fa-f0-9]{64}", digest) or not re.fullmatch(
            r"Relay-[A-Za-z0-9.-]+\.(exe|zip)", name
        ) or name in files:
            raise ValueError("Invalid release manifest entry")
        with (args.packages / name).open("rb") as data:
            actual = hashlib.file_digest(data, "sha256").hexdigest()
        if actual != digest.lower():
            raise ValueError(f"Incorrect hash for {name}")
        files[name] = actual
    if not files:
        raise ValueError("Release manifest has no files")

    components = [{"type": "file", "name": name, "hashes": [{"alg": "SHA-256", "content": digest}]}
                  for name, digest in sorted(files.items())]
    packages = set()
    for project in args.nuget_assets:
        assets = json.loads(project.read_text(encoding="utf-8-sig"))
        for identity, library in assets.get("libraries", {}).items():
            if library.get("type") == "package":
                packages.add(tuple(identity.rsplit("/", 1)))
        for framework in assets.get("project", {}).get("frameworks", {}).values():
            for dependency in framework.get("downloadDependencies", []):
                # NuGet writes exact runtime packs as [v] or [v, v].
                # Do not treat an actual version range as a resolved package.
                match = re.fullmatch(r"\[\s*([^,\[\]\s]+)(?:\s*,\s*\1)?\s*\]", dependency.get("version", ""))
                if match:
                    packages.add((dependency["name"], match[1]))
    for name, version in sorted(packages):
        components.append({"type": "library", "name": name, "version": version})
    inventory = {
        "bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
        "metadata": {
            "component": {"type": "application", "name": "Relay Download Manager"},
            "properties": [{"name": "relay:gitCommit", "value": args.commit},
                           {"name": "relay:workflowRun", "value": args.run_url},
                           {"name": "relay:evidenceScope", "value": "verified asset hashes and supplied NuGet restore data"}],
        },
        "components": components,
        "compositions": [{"aggregate": "incomplete"}],
    }
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(inventory, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
