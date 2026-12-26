#!/usr/bin/env python3
"""Create a machine-readable inventory for the verified Android resource archives.

This records real archive sizes and SHA-256 digests. It deliberately does not
claim that source GLB/texture archives are Android runtime bundles or that they
are downloadable by the game client.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import tempfile
from pathlib import Path

PACKS = (
    ("models", "NezlamnyiRubizh-ModelsPack.tar.gz", Path("UnityGame/Assets/Game/Models")),
    ("textures", "NezlamnyiRubizh-TexturesPack.tar.gz", Path("UnityGame/Assets/Game/Textures")),
    ("animations", "NezlamnyiRubizh-AnimationsPack.tar.gz", Path("UnityGame/Assets/Game/Animations/CC0")),
    ("audio", "NezlamnyiRubizh-AudioPack.tar.gz", Path("UnityGame/Assets/Game/Audio/Resources/CombatAudio")),
)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def describe_pack(root: Path, pack_id: str, archive_name: str, source: Path) -> dict:
    archive = root / "release" / archive_name
    source_dir = root / source
    if not archive.is_file() or archive.stat().st_size == 0:
        raise SystemExit(f"Missing or empty archive: {archive}")
    if not source_dir.is_dir():
        raise SystemExit(f"Missing source directory: {source_dir}")
    files = sorted(p for p in source_dir.rglob("*") if p.is_file())
    if not files:
        raise SystemExit(f"Pack has no source files: {source_dir}")
    return {
        "id": pack_id,
        "archive": archive_name,
        "archive_bytes": archive.stat().st_size,
        "sha256": sha256(archive),
        "source_file_count": len(files),
        "source_bytes": sum(p.stat().st_size for p in files),
        "source_root": source.as_posix(),
    }


def self_test() -> None:
    with tempfile.TemporaryDirectory() as temp:
        root = Path(temp)
        (root / "release").mkdir()
        for pack_id, archive_name, source in PACKS:
            source_dir = root / source
            source_dir.mkdir(parents=True)
            (source_dir / "fixture.bin").write_bytes(pack_id.encode("utf-8"))
            (root / "release" / archive_name).write_bytes((pack_id + "-archive").encode("utf-8"))
        packs = [describe_pack(root, *entry) for entry in PACKS]
        assert len(packs) == 3
        assert all(pack["source_file_count"] == 1 for pack in packs)
        assert all(len(pack["sha256"]) == 64 for pack in packs)
        assert len({pack["id"] for pack in packs}) == 3
    print("PASS: resource manifest inventory, byte counts and SHA-256 self-test")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--output", type=Path, default=Path("release/RESOURCE_PACK_MANIFEST.json"))
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return
    root = args.root.resolve()
    packs = [describe_pack(root, *entry) for entry in PACKS]
    total_archive_bytes = sum(pack["archive_bytes"] for pack in packs)
    total_source_bytes = sum(pack["source_bytes"] for pack in packs)
    if total_archive_bytes > 27_000_000_000:
        raise SystemExit(f"Resource archives exceed the 27 GB ceiling: {total_archive_bytes}")
    manifest = {
        "schema_version": 1,
        "game": "Незламний рубіж",
        "generated_from": "UnityGame/Assets",
        "status": "source_asset_archives_not_runtime_asset_bundles",
        "download_delivery": "not_configured",
        "android_installable": False,
        "archive_total_bytes": total_archive_bytes,
        "source_total_bytes": total_source_bytes,
        "maximum_archive_total_bytes": 27_000_000_000,
        "packs": packs,
    }
    output = args.output if args.output.is_absolute() else root / args.output
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {output}: {total_archive_bytes} compressed bytes across {len(packs)} packs")


if __name__ == "__main__":
    main()
