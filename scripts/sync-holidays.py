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
LOCK_FILE = Path(__file__).with_name("holiday-data-lock.json")


def fetch(url, accept):
    request = Request(url, headers={"Accept": accept, "User-Agent": "persian-holidays-dotnet-sync"})
    with urlopen(request, timeout=30) as response:
        return response.read()


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def pretty_json(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def sync(check):
    release = json.loads(fetch(LATEST_RELEASE, "application/vnd.github+json"))
    assets = {asset["name"]: asset for asset in release["assets"]}
    print(f"Upstream release {release['tag_name']}")
    recorded = json.loads(LOCK_FILE.read_bytes()) if LOCK_FILE.is_file() else {}
    if not isinstance(recorded, dict):
        raise ValueError(f"{LOCK_FILE.name}: expected a JSON object")

    pending = []
    for name in ASSET_NAMES:
        asset = assets.get(name)
        digest = asset.get("digest") if asset else None
        if not isinstance(digest, str) or not re.fullmatch(r"sha256:[0-9a-f]{64}", digest):
            raise ValueError(f"{name}: release asset is missing or has no valid SHA-256 digest")

        destination = DATA_DIR / name
        current = destination.read_bytes() if destination.is_file() else None
        local_digest = sha256(current) if current is not None else None
        if local_digest is not None and recorded.get(name) == {
            "upstream_sha256": digest[7:],
            "local_sha256": local_digest,
        }:
            print(f"{name}: up to date")
        else:
            pending.append((destination, asset["browser_download_url"], digest[7:], current))
            if check:
                print(f"{name}: update available or local data needs verification")

    if check or not pending:
        return int(bool(pending))

    # Verify all changed assets before replacing any existing data.
    with tempfile.TemporaryDirectory(dir=DATA_DIR, prefix=".sync-") as staging:
        staged = []
        next_record = recorded.copy()
        for destination, url, expected_digest, current in pending:
            data = fetch(url, "application/octet-stream")
            if sha256(data) != expected_digest:
                raise ValueError(f"{destination.name}: downloaded SHA-256 does not match the release")
            events = json.loads(data)
            if not isinstance(events, list) or not events or not all(isinstance(e, dict) for e in events):
                raise ValueError(f"{destination.name}: expected a nonempty JSON array of events")

            pretty = pretty_json(events)
            next_record[destination.name] = {
                "upstream_sha256": expected_digest,
                "local_sha256": sha256(pretty),
            }
            if current != pretty:
                saved = Path(staging) / destination.name
                saved.write_bytes(pretty)
                staged.append((saved, destination))

        lock_bytes = pretty_json({name: next_record[name] for name in ASSET_NAMES})
        # Stage the lock next to its destination and replace it only after the data.
        with tempfile.TemporaryDirectory(dir=LOCK_FILE.parent, prefix=".sync-") as lock_staging:
            staged_lock = Path(lock_staging) / LOCK_FILE.name
            staged_lock.write_bytes(lock_bytes)
            for saved, destination in staged:
                saved.replace(destination)
                print(f"{destination.name}: updated")
            staged_lock.replace(LOCK_FILE)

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
