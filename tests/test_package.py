import json
import os
from pathlib import Path
import struct
import unittest


ROOT = Path(__file__).resolve().parents[1]
MOD_ID = "LexNinjaHextech"
DIST = ROOT / os.environ.get("HEXTECH_PACKAGE_DIR", "dist")
RUNES = """
YI_CUT_UPGRADE_RUNE SHAKE_HANDS_UPGRADE_RUNE SLEEVE_LAN_BLADE_RUNE FUEL_SAVING_RUNE
NINJUTSU_MOMENTUM_RUNE NINJA_DELIVERY_RUNE PEA_SHOOTER_RUNE MONEY_COME_RUNE
XIANG_PIAO_PIAO_RUNE FROG_FROG_NANO_RUNE
ANGRY_SNAKE_BITE_UPGRADE_RUNE I_AM_SAND_WALL_RUNE INDUSTRIAL_REVOLUTION_RUNE
HAND_BLADE_HARMONY_RUNE SHARPEN_BLADE_RUNE CRAZY_THURSDAY_VIP_RUNE OLD_EIGHT_BURGER_RUNE
TOO_PAINFUL_RUNE
ALL_ARTS_UNIFIED_RUNE DOUBLE_CAST_RUNE INFINITE_CHAKRA_RUNE GRANDMASTER_SHINOBI_RUNE
REPEATER_RUNE INFINITE_PEA_FORM_RUNE SCARE_FORM_UPGRADE_RUNE REWIND_NINJUTSU_RUNE
""".split()
ART = ("SheBuJin", "OhZombie", "PeaShooter84", "Zombie84")


def keys(ids, fields):
    return {f"{entry}.{field}" for entry in ids for field in fields}


TABLES = {
    "relics": keys(RUNES, ("title", "description", "flavor")),
    "cards": keys(
        ("LEX_NINJA_HEXTECH_CARD_HEXTECH_SHE_BU_JIN", "LEX_NINJA_HEXTECH_CARD_HEXTECH_OH_ZOMBIE"),
        ("title", "description"),
    ),
    "powers": keys(
        ("LEX_NINJA_HEXTECH_POWER_HEXTECH_PEA_SHOOTER_POWER", "LEX_NINJA_HEXTECH_POWER_HEXTECH_ZOMBIE_POWER"),
        ("title", "description", "smartDescription"),
    ),
    "settings_ui": {
        "LEX_NINJA_HEXTECH_PAGE.title", "LEX_NINJA_HEXTECH_SECTION.title",
        "LEX_NINJA_HEXTECH_DISABLE_EASTER_EGG.title", "LEX_NINJA_HEXTECH_DISABLE_EASTER_EGG.description",
    },
    "relic_collection": {"LEX_NINJA_HEXTECH_SOURCE_TITLE", "HEXTECH_POOL.LEX_NINJA"},
}


def read_pack(path):
    with path.open("rb") as stream:
        magic, version = struct.unpack("<4sI", stream.read(8))
        if magic != b"GDPC" or version not in (2, 3):
            raise ValueError(f"Unexpected Godot pack header: {magic!r}, {version}")
        stream.seek(24)
        file_base, directory = struct.unpack("<QQ", stream.read(16))
        stream.seek(directory if version == 3 else 96)
        count, = struct.unpack("<I", stream.read(4))
        entries = {}
        for _ in range(count):
            length, = struct.unpack("<I", stream.read(4))
            name = stream.read(length).rstrip(b"\0").decode("utf-8").removeprefix("res://")
            offset, size, _, flags = struct.unpack("<QQ16sI", stream.read(36))
            if flags:
                raise ValueError(f"Unexpected PCK file flags for {name}: {flags}")
            entries[name] = (file_base + offset, size)
        result = {}
        for name, (offset, size) in entries.items():
            stream.seek(offset)
            result[name] = stream.read(size)
        return result


class PackageTest(unittest.TestCase):
    def test_manifest_and_standalone_binaries(self):
        manifest = json.loads((DIST / f"{MOD_ID}.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["id"], MOD_ID)
        self.assertEqual(manifest["version"], "1.2.1")
        self.assertEqual(manifest["description"], f"{len(RUNES)} Hextech augments for LexNinja2.")
        self.assertEqual(manifest["min_game_version"], "0.114.0")
        self.assertTrue(manifest["has_dll"] and manifest["has_pck"] and manifest["affects_gameplay"])
        self.assertEqual(manifest["dependencies"], [
            {"id": "HextechRunes", "min_version": "0.10.4"},
            {"id": "LexNinja2", "min_version": "3.1.2"},
            {"id": "STS2-RitsuLib", "min_version": "0.6.18"},
        ])
        self.assertEqual({path.name for path in DIST.glob("*.dll")}, {f"{MOD_ID}.dll"})
        self.assertGreater((DIST / f"{MOD_ID}.dll").stat().st_size, 0)
        self.assertGreater((DIST / f"{MOD_ID}.pck").stat().st_size, 0)

    def test_packed_localization_matches_both_source_languages(self):
        pack = read_pack(DIST / f"{MOD_ID}.pck")
        for language in ("zhs", "eng"):
            for table, expected in TABLES.items():
                with self.subTest(language=language, table=table):
                    path = f"{MOD_ID}/localization/{language}/{table}.json"
                    packed = json.loads(pack[path])
                    source = json.loads((ROOT / "assets" / path).read_text(encoding="utf-8"))
                    self.assertEqual(packed, source)
                    self.assertEqual(set(packed), expected)
                    self.assertTrue(all(isinstance(value, str) and value.strip() for value in packed.values()))

    def test_packed_art_has_fallback_and_expected_original_resources(self):
        pack = read_pack(DIST / f"{MOD_ID}.pck")
        for name in ART:
            with self.subTest(asset=name):
                self.assertIn(pack[f"{MOD_ID}/art/{name}.res"][:4], (b"RSRC", b"RSCC"))
                original = f"{MOD_ID}/original/{name}.res"
                if os.environ.get("HEXTECH_EXPECT_FALLBACK") == "1":
                    self.assertNotIn(original, pack)
                else:
                    self.assertIn(pack[original][:4], (b"RSRC", b"RSCC"))


if __name__ == "__main__":
    unittest.main()
