"""Exercise the packaged macOS executable with the existing Hyperion range fixture."""
import hashlib
import os
from pathlib import Path
import queue
import subprocess
import sys
import tempfile
import threading

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "lab"))
from fixture import serve

app = Path(sys.argv[1]).resolve()
binary = app / "Contents" / "MacOS" / "Relay.Desktop"

def run(*args):
    return subprocess.run([binary, "--fixture", *map(str, args)], check=True, timeout=90)

def rejected(*args, message):
    result = subprocess.run([binary, "--fixture", *map(str, args)], capture_output=True, text=True, timeout=90)
    assert result.returncode != 0 and message in result.stderr, result.stderr

def verify(path, digest):
    assert hashlib.sha256(path.read_bytes()).hexdigest().lower() == digest.lower()
    assert b"Relay" in subprocess.check_output(["xattr", "-p", "com.apple.quarantine", path], timeout=5)

with tempfile.TemporaryDirectory(prefix="relay-macos-") as scratch:
    root = Path(scratch).resolve()
    with serve(8) as (base, digest, requests):
        url = base + "/range"
        first = root / "parallel"
        first.mkdir()
        run("download", first, url, "first.zip", digest)
        verify(first / "first.zip", digest)
        ranges = [entry for entry in requests if entry[1] not in (None, "bytes=0-0")]
        assert len(ranges) >= 4, ranges
        run("history", first)

        second = root / "recovery"
        second.mkdir()
        child = subprocess.Popen([binary, "--fixture", "interrupt", second, url, "recovered.zip", digest],
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        lines = queue.Queue()
        def read_output():
            for line in child.stdout:
                lines.put(line.strip())

        reader = threading.Thread(target=read_output, daemon=True)
        reader.start()
        try:
            assert lines.get(timeout=60) == "CHECKPOINT", "The child did not checkpoint"
            rejected("history", second, message="already in use")
        finally:
            child.kill()
            child.wait(timeout=10)
            reader.join(timeout=5)
        assert not (second / "recovered.zip").exists()
        run("resume", second)
        verify(second / "recovered.zip", digest)
        run("history", second)

        wrong = root / "wrong"
        wrong.mkdir()
        rejected("download", wrong, url, "wrong.zip", "0" * 64, message="SHA-256 mismatch")
        assert not (wrong / "wrong.zip").exists()

        collision = root / "collision"
        collision.mkdir()
        held = collision / "existing.zip"
        held.write_bytes(b"keep")
        rejected("download", collision, url, held.name, digest, message="already exists")
        assert held.read_bytes() == b"keep"

    source = root / "original"
    source.write_bytes(b"keep")
    symlink = root / "symlink"
    symlink.symlink_to(source)
    rejected("guard", symlink, message="safe local storage path")
    hardlink = root / "hardlink"
    os.link(source, hardlink)
    rejected("guard", hardlink, message="additional links")
    assert source.read_bytes() == b"keep"

    https = root / "https"
    https.mkdir()
    url = "https://raw.githubusercontent.com/Zephyrex21/relay-download-manager/41158244ba93f63b6f51298d155776964937a0ba/README.md"
    digest = "383d79457834de04879e2cf5aa3c2b8ae1a23785853200547889d299cf50da9b"
    run("download", https, url, "reference.md", digest)
    verify(https / "reference.md", digest)

    smoke = root / "startup"
    smoke.mkdir()
    subprocess.run([binary, "--smoke-ui", smoke], check=True, timeout=30)
    print("PASS quarantine, locking, link rejection, collision, persistent resume and app startup")
