from __future__ import annotations

import struct
import sys
import tempfile
import unittest
import zlib
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from release_lib.asset_pack import build_asset_pack, extract_asset_pack, read_asset_index, validate_asset_pack


class AssetPackTests(unittest.TestCase):
    def test_layout_roundtrip_and_reproducibility(self) -> None:
        resources = {
            "images/z-small.png": b"image bytes",
            "images/a-large.png": bytes(range(256)) * 300,
            "localization/设置/中文.json": '{"name":"设置"}'.encode(),
            "themes/empty.json": b"",
        }
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for label, items in (("first", resources.items()), ("second", reversed(list(resources.items())))):
                source = root / label
                for name, data in items:
                    path = source / name
                    path.parent.mkdir(parents=True, exist_ok=True)
                    path.write_bytes(data)
                build_asset_pack(source, root / f"{label}.rpak")
            data = (root / "first.rpak").read_bytes()
            self.assertEqual(data, (root / "second.rpak").read_bytes())
        self.assertEqual(data[:8], b"RITSUPK\0")
        version, count, index_size, data_start = struct.unpack_from("<IIQQ", data, 8)
        self.assertEqual((version, count), (1, len(resources)))
        self.assertEqual(data_start % 4096, 0)
        cursor = 32
        entries = {}
        for _ in range(count):
            name_size, codec, offset, stored_size, size = struct.unpack_from("<IIQQQ", data, cursor)
            cursor += 32
            self.assertEqual(codec, 0)
            self.assertEqual(stored_size, size)
            name = data[cursor:cursor + name_size].decode("utf-8")
            cursor += name_size
            entries[name] = (offset, size)
            self.assertEqual(data[offset:offset + size], resources[name])
        self.assertEqual(cursor, 32 + index_size)
        self.assertEqual(list(entries), sorted(resources))
        self.assertLess(entries["images/z-small.png"][0], entries["images/a-large.png"][0])
        self.assertEqual(entries["images/a-large.png"][0] % 4096, 0)
        validate_asset_pack(data)
        for corrupt in (data[:20], data[:-1], b"PK\x03\x04" + data[4:]):
            with self.subTest(length=len(corrupt)), self.assertRaises(ValueError):
                validate_asset_pack(corrupt)

    def test_empty_source_and_output_inside_source(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source"
            source.mkdir()
            build_asset_pack(source, root / "empty.rpak")
            validate_asset_pack((root / "empty.rpak").read_bytes())
            self.assertEqual((root / "empty.rpak").stat().st_size, 4096)
            with self.assertRaises(ValueError):
                build_asset_pack(source, source / "self.rpak")

    def test_editing_roundtrip_with_optional_compression(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source"
            source.mkdir()
            original = b"{\"text\":\"editable\"}\n" * 20000
            (source / "text.json").write_bytes(original)
            (source / "empty.dat").write_bytes(b"")
            pack = root / "assets.rpak"
            build_asset_pack(source, pack, "auto")
            data = pack.read_bytes()
            index = read_asset_index(data, len(data))
            codec, offset, stored_size, size = index["text.json"]
            self.assertEqual((codec, size), (1, len(original)))
            self.assertLess(stored_size, len(original))
            self.assertEqual(zlib.decompress(data[offset:offset + stored_size]), original)
            self.assertEqual(index["empty.dat"][0], 0)
            exported = root / "exported"
            extract_asset_pack(pack, exported)
            self.assertEqual((exported / "text.json").read_bytes(), original)
            self.assertEqual((exported / "empty.dat").read_bytes(), b"")
            with self.assertRaises(ValueError):
                extract_asset_pack(pack, exported)
            (exported / "text.json").write_text("edited", encoding="utf-8")
            build_asset_pack(exported, root / "edited.rpak")
            extract_asset_pack(root / "edited.rpak", root / "edited")
            self.assertEqual((root / "edited/text.json").read_text(), "edited")
            corrupt = bytearray(data)
            struct.pack_into("<Q", corrupt, 32 + 32 + len("empty.dat") + 24, size - 1)
            (root / "corrupt.rpak").write_bytes(corrupt)
            with self.assertRaises(ValueError):
                extract_asset_pack(root / "corrupt.rpak", root / "invalid")

    def test_failed_generation_preserves_previous_resource_file(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source"
            source.mkdir()
            (source / "file.txt").write_bytes(b"original")
            destination = root / "assets.rpak"
            build_asset_pack(source, destination)
            original = destination.read_bytes()
            (source / "file.txt").write_bytes(b"replacement")
            with patch("release_lib.asset_pack.shutil.copyfileobj", side_effect=OSError("write failed")):
                with self.assertRaises(OSError):
                    build_asset_pack(source, destination)
            self.assertEqual(destination.read_bytes(), original)
            self.assertEqual({path.name for path in root.iterdir()}, {"source", "assets.rpak"})


if __name__ == "__main__":
    unittest.main()
