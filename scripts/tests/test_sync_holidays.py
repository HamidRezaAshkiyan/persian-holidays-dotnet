import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch


SCRIPT = Path(__file__).resolve().parents[1] / "sync-holidays.py"
SPEC = importlib.util.spec_from_file_location("sync_holidays", SCRIPT)
sync = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(sync)


class SyncHolidaysTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        self.data = root / "Data"
        self.data.mkdir()
        self.lock = root / "holiday-data-lock.json"
        self.events = [{"id": "test", "title": {"fa": "نوروز", "en": "Nowruz"}}]
        self.raw = json.dumps(self.events, ensure_ascii=False, separators=(",", ":")).encode()
        self.assets = {
            name: [self.raw, sync.sha256(self.raw)] for name in sync.ASSET_NAMES
        }
        self.downloads = []
        patcher = patch.multiple(sync, DATA_DIR=self.data, LOCK_FILE=self.lock, fetch=self.fetch)
        patcher.start()
        self.addCleanup(patcher.stop)

    def fetch(self, url, _accept):
        if url == sync.LATEST_RELEASE:
            return json.dumps({
                "tag_name": "2.1.0",
                "assets": [
                    {"name": name, "browser_download_url": name, "digest": "sha256:" + digest}
                    for name, (_, digest) in self.assets.items()
                ],
            }).encode()
        self.downloads.append(url)
        return self.assets[url][0]

    def test_check_does_not_download_or_write_then_repeat_is_noop(self):
        self.assertEqual(sync.sync(True), 1)
        self.assertFalse(self.lock.exists())
        self.assertEqual(list(self.data.iterdir()), [])
        self.assertEqual(self.downloads, [])

        self.assertEqual(sync.sync(False), 0)
        self.assertEqual(self.downloads, list(sync.ASSET_NAMES))
        for name in sync.ASSET_NAMES:
            local = (self.data / name).read_bytes()
            self.assertEqual(json.loads(local), self.events)
            self.assertIn("نوروز".encode(), local)
            self.assertTrue(local.startswith(b"[\n  {"))
            self.assertTrue(local.endswith(b"]\n"))
        before = self.lock.read_bytes()
        self.downloads.clear()
        self.assertEqual(sync.sync(True), 0)
        self.assertEqual(sync.sync(False), 0)
        self.assertEqual(self.lock.read_bytes(), before)
        self.assertEqual(self.downloads, [])

    def test_formatting_only_upstream_change_does_not_rewrite_data(self):
        sync.sync(False)
        name = "hijri.json"
        current = self.data / name
        before = current.stat().st_ino
        raw = self.raw + b"\n"
        self.assets[name] = [raw, sync.sha256(raw)]
        self.downloads.clear()
        self.assertEqual(sync.sync(False), 0)
        self.assertEqual(self.downloads, [name])
        self.assertEqual(current.stat().st_ino, before)

    def test_corrupt_local_file_is_detected_and_repaired(self):
        sync.sync(False)
        name = "gregorian.json"
        (self.data / name).write_bytes(b"[]")
        self.downloads.clear()
        self.assertEqual(sync.sync(True), 1)
        self.assertEqual(self.downloads, [])
        self.assertEqual(sync.sync(False), 0)
        self.assertEqual(self.downloads, [name])
        self.assertEqual(json.loads((self.data / name).read_bytes()), self.events)

    def test_bad_upstream_hash_leaves_every_file_untouched(self):
        sync.sync(False)
        before = {p: p.read_bytes() for p in [self.lock, *self.data.iterdir()]}
        self.assets["gregorian.json"] = [b'[{"id":"updated"}]', sync.sha256(b'[{"id":"updated"}]')]
        self.assets["jalali.json"] = [b"invalid", "0" * 64]
        with self.assertRaisesRegex(ValueError, "downloaded SHA-256 does not match"):
            sync.sync(False)
        self.assertEqual({p: p.read_bytes() for p in before}, before)


if __name__ == "__main__":
    unittest.main()
