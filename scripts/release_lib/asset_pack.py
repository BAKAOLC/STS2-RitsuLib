from __future__ import annotations

import argparse
import os
import shutil
import struct
import sys
import tempfile
import zlib
from collections import defaultdict
from pathlib import Path

MAGIC = b"RITSUPK\0"
VERSION = 1
HEADER = struct.Struct("<8sIIQQ")
ENTRY = struct.Struct("<IIQQQ")
PAGE_SIZE = 4096
LARGE_RESOURCE = 64 * 1024
MAX_ENTRIES = 100_000
MAX_INDEX_BYTES = 16 * 1024 * 1024
MAX_PATH_BYTES = 4096


def align(value: int, boundary: int) -> int:
    return (value + boundary - 1) // boundary * boundary


def validate_path(name: str) -> bytes:
    encoded = name.encode("utf-8")
    if not name.strip() or any(char in name for char in ("\\", ":", "\0")) or any(part in ("", ".", "..") for part in name.split("/")):
        raise ValueError(f"Invalid RPAK resource path: {name!r}")
    if len(encoded) > MAX_PATH_BYTES:
        raise ValueError(f"RPAK path exceeds {MAX_PATH_BYTES} UTF-8 bytes: {name!r}")
    return encoded


def build_asset_pack(source: Path, destination: Path, compression: str = "none") -> None:
    """Write a deterministic RPAK v1 using directory/type clusters and page-aligned large resources."""
    if compression == "auto":
        with tempfile.TemporaryDirectory(prefix="ritsulib-assets-") as directory:
            _build_asset_pack(source, destination, compression, Path(directory))
    else:
        _build_asset_pack(source, destination, compression, None)


def _build_asset_pack(source: Path, destination: Path, compression: str, staging: Path | None) -> None:
    source, destination = source.resolve(strict=True), destination.resolve()
    if compression not in ("none", "auto"):
        raise ValueError("Compression must be none or auto.")
    if not source.is_dir():
        raise ValueError(f"Asset source is not a directory: {source}")
    if destination.is_relative_to(source):
        raise ValueError("The RPAK output must be outside the asset source directory.")
    files: dict[str, tuple[Path, bytes, int]] = {}
    for path in source.rglob("*"):
        if path.is_symlink():
            raise ValueError(f"Asset symlinks are not supported: {path}")
        if path.is_file():
            name = path.relative_to(source).as_posix()
            files[name] = path, validate_path(name), path.stat().st_size
    index_size = sum(ENTRY.size + len(encoded) for _, encoded, _ in files.values())
    if len(files) > MAX_ENTRIES or index_size > MAX_INDEX_BYTES:
        raise ValueError("RPAK exceeds the v1 entry count or index size limit.")
    data_offset = align(HEADER.size + index_size, PAGE_SIZE)
    groups: dict[tuple[str, str], list[str]] = defaultdict(list)
    for name, (path, _, _) in files.items():
        groups[(path.parent.relative_to(source).as_posix(), path.suffix.lower())].append(name)
    payloads: dict[str, tuple[Path, int]] = {}
    if staging is not None:
        for number, (name, (path, _, size)) in enumerate(sorted(files.items())):
            compressed = staging / str(number)
            compressor = zlib.compressobj()
            with path.open("rb") as resource, compressed.open("wb") as output:
                while chunk := resource.read(64 * 1024):
                    output.write(compressor.compress(chunk))
                output.write(compressor.flush())
            compressed_size = compressed.stat().st_size
            if compressed_size < size:
                payloads[name] = compressed, compressed_size
    cursor = data_offset
    locations: dict[str, int] = {}
    for group in sorted(groups):
        cursor = align(cursor, PAGE_SIZE)
        for name in sorted(groups[group], key=lambda name: (payloads.get(name, (None, files[name][2]))[1] >= LARGE_RESOURCE, name)):
            size = payloads.get(name, (None, files[name][2]))[1]
            cursor = align(cursor, PAGE_SIZE if size >= LARGE_RESOURCE else 16)
            locations[name] = cursor
            cursor += size
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=f".{destination.name}.", dir=destination.parent) as publication:
        staged = Path(publication) / destination.name
        with staged.open("wb") as output:
            output.write(HEADER.pack(MAGIC, VERSION, len(files), index_size, data_offset))
            for name in sorted(files):
                _, encoded, size = files[name]
                stored_size = payloads.get(name, (None, size))[1]
                output.write(ENTRY.pack(len(encoded), int(name in payloads), locations[name], stored_size, size))
                output.write(encoded)
            for name in sorted(files, key=locations.__getitem__):
                path, _, size = files[name]
                output.seek(locations[name])
                payload_path, expected_size = payloads.get(name, (path, size))
                with payload_path.open("rb") as resource:
                    shutil.copyfileobj(resource, output)
                if output.tell() != locations[name] + expected_size:
                    raise RuntimeError(f"Asset changed size during packing: {path}")
            output.truncate(max(cursor, data_offset))
        _replace_resource_file(staged, destination)


def _replace_resource_file(staged: Path, destination: Path) -> None:
    if os.name != "nt" or not destination.exists():
        os.replace(staged, destination)
        return
    import ctypes

    replace = ctypes.WinDLL("kernel32", use_last_error=True).ReplaceFileW
    replace.argtypes = [ctypes.c_wchar_p, ctypes.c_wchar_p, ctypes.c_wchar_p, ctypes.c_uint, ctypes.c_void_p, ctypes.c_void_p]
    replace.restype = ctypes.c_int
    if not replace(str(destination), str(staged), None, 0, None, None):
        raise ctypes.WinError(ctypes.get_last_error())


def read_asset_index(data: bytes, file_size: int) -> dict[str, tuple[int, int, int, int]]:
    """Read path -> (codec, offset, stored size, decoded size) from a file's header and index."""
    if len(data) < HEADER.size:
        raise ValueError("Truncated RPAK header.")
    magic, version, count, index_size, data_offset = HEADER.unpack_from(data)
    if magic != MAGIC or version != VERSION:
        raise ValueError("Unsupported RPAK signature or version.")
    if count > MAX_ENTRIES or not count * ENTRY.size <= index_size <= MAX_INDEX_BYTES:
        raise ValueError("Invalid RPAK index size.")
    if not HEADER.size + index_size <= data_offset <= file_size or data_offset % PAGE_SIZE:
        raise ValueError("Invalid RPAK data offset.")
    if len(data) < HEADER.size + index_size:
        raise ValueError("Truncated RPAK index.")
    cursor, end = HEADER.size, HEADER.size + index_size
    entries: dict[str, tuple[int, int, int, int]] = {}
    for _ in range(count):
        if end - cursor < ENTRY.size:
            raise ValueError("Truncated RPAK entry.")
        path_size, codec, offset, stored_size, size = ENTRY.unpack_from(data, cursor)
        cursor += ENTRY.size
        if not 0 < path_size <= MAX_PATH_BYTES or path_size > end - cursor:
            raise ValueError("Invalid RPAK path size.")
        name = data[cursor:cursor + path_size].decode("utf-8", errors="strict")
        validate_path(name)
        if name in entries or not data_offset <= offset <= file_size or stored_size > file_size - offset:
            raise ValueError("Duplicate RPAK path or invalid resource range.")
        if codec not in (0, 1) or size > 2**63 - 1 or (codec == 0 and stored_size != size):
            raise ValueError("Unsupported RPAK codec or invalid decoded length.")
        entries[name] = codec, offset, stored_size, size
        cursor += path_size
    if cursor != end:
        raise ValueError("Unexpected trailing RPAK index data.")
    return entries


def validate_asset_pack(data: bytes) -> None:
    """Check the runtime asset file in packaged installations without extracting its resources."""
    read_asset_index(data, len(data))


def extract_asset_pack(source: Path, destination: Path) -> None:
    """Export resources for editing without loading the whole pack into memory."""
    source, destination = source.resolve(strict=True), destination.resolve()
    if destination.exists() and any(destination.iterdir()):
        raise ValueError("Extract resources into an empty directory to avoid mixing different pack contents.")
    with source.open("rb") as pack:
        header = pack.read(HEADER.size)
        if len(header) != HEADER.size:
            raise ValueError("Truncated RPAK header.")
        index_size = HEADER.unpack(header)[3]
        if index_size > MAX_INDEX_BYTES:
            raise ValueError("RPAK index exceeds the v1 size limit.")
        entries = read_asset_index(header + pack.read(index_size), source.stat().st_size)
        paths = set()
        for name in entries:
            path = destination / name
            key = str(path).casefold() if sys.platform == "win32" else str(path)
            if key in paths or not path.resolve().is_relative_to(destination):
                raise ValueError(f"RPAK path cannot be safely exported on this file system: {name}")
            paths.add(key)
        destination.mkdir(parents=True, exist_ok=True)
        for name, (codec, offset, stored_size, size) in entries.items():
            path = destination / name
            path.parent.mkdir(parents=True, exist_ok=True)
            pack.seek(offset)
            decoder = zlib.decompressobj() if codec == 1 else None
            remaining, written = stored_size, 0
            with path.open("wb") as output:
                while remaining:
                    chunk = pack.read(min(remaining, 64 * 1024))
                    if not chunk:
                        raise ValueError(f"Truncated RPAK resource: {name}")
                    remaining -= len(chunk)
                    while chunk:
                        decoded = decoder.decompress(chunk, 64 * 1024) if decoder else chunk
                        chunk = decoder.unconsumed_tail if decoder else b""
                        written += len(decoded)
                        if written > size:
                            raise ValueError(f"RPAK resource exceeds its declared size: {name}")
                        output.write(decoded)
                if written != size or (decoder and (not decoder.eof or decoder.unused_data)):
                    raise ValueError(f"Invalid RPAK resource data: {name}")


def main() -> None:
    parser = argparse.ArgumentParser(description="Build an indexed RPAK resource file.")
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--compression", choices=("none", "auto"), default="none")
    args = parser.parse_args()
    build_asset_pack(args.source, args.destination, args.compression)


if __name__ == "__main__":
    main()
