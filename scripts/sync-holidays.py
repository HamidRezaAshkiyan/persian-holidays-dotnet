#!/usr/bin/env python3
"""Sync the embedded holiday data with the latest stable Karfekr release."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
import tempfile
from urllib.error import URLError
from urllib.request import Request, urlopen


UPSTREAM = "karfekr/persian-holidays"
LATEST_RELEASE = f"https://api.github.com/repos/{UPSTREAM}/releases/latest"
DATA_DIR = Path(__file__).resolve().parents[1] / "Data"
ASSET_NAMES = ("gregorian.json", "hijri.json", "jalali.json")


def fetch(url, accept):
    request = Request(url, headers={"Accept": accept, "User-Agent": "persian-holidays-dotnet-sync"})
    with urlopen(request, timeout=30) as response:
        return response.read()


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def sync(check):
    release = json.loads(fetch(LATEST_RELEASE, "application/vnd.github+json"))
    assets = {asset["name"]: asset for asset in release["assets"]}
    print(f"Upstream release {release['tag_name']}")

    pending = []
    for name in ASSET_NAMES:
        asset = assets.get(name)
        digest = asset.get("digest") if asset else None
        if not isinstance(digest, str) or not re.fullmatch(r"sha256:[0-9a-f]{64}", digest):
            raise ValueError(f"{name}: release asset is missing or has no valid SHA-256 digest")

        destination = DATA_DIR / name
        if destination.is_file() and sha256(destination.read_bytes()) == digest[7:]:
            print(f"{name}: up to date")
        else:
            pending.append((destination, asset["browser_download_url"], digest[7:]))
            if check:
                print(f"{name}: update available")

    if check or not pending:
        return int(bool(pending))

    # Verify all changed assets before replacing any existing data.
    with tempfile.TemporaryDirectory(dir=DATA_DIR, prefix=".sync-") as staging:
        for destination, url, expected_digest in pending:
            data = fetch(url, "application/octet-stream")
            if sha256(data) != expected_digest:
                raise ValueError(f"{destination.name}: downloaded SHA-256 does not match the release")
            events = json.loads(data)
            if not isinstance(events, list) or not events or not all(isinstance(e, dict) for e in events):
                raise ValueError(f"{destination.name}: expected a nonempty JSON array of events")
            (Path(staging) / destination.name).write_bytes(data)

        for destination, _, _ in pending:
            (Path(staging) / destination.name).replace(destination)
            print(f"{destination.name}: updated")

    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Exit with 1 if data needs updating. Do not write files.")
    args = parser.parse_args()
    try:
        return sync(args.check)
    except (OSError, URLError, ValueError, KeyError, TypeError) as error:
        print(f"Holiday sync failed: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
