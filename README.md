# LexNinja Hextech

Adds 26 LexNinja2-exclusive augments to Hextech Runes for Slay the Spire 2 v0.114.0. The mod includes ten Silver, eight Gold, and eight Prismatic augments, with Simplified Chinese and English localization and LexNinja2 SFX triggers.

**Reverse Ninjutsu** replays each card that triggered Ninjutsu this turn for free in reverse order, including auto-played cards. Replays preserve the original Kela X value and play short voice clips backwards.

## Install

Install HextechRunes 0.10.4 or later, LexNinja2 3.1.2 or later, and STS2-RitsuLib 0.6.18 or later, along with their dependencies. Put `LexNinjaHextech.dll`, `LexNinjaHextech.pck`, and `LexNinjaHextech.json` together in `Slay the Spire 2/mods/LexNinjaHextech/`.

In the RitsuLib main-menu settings for LexNinja Hextech, enable **Disable Easter-Egg Content** (屏蔽私货) to hide Pea Shooter and Endless Pea Form from rune offers and the Hextech pool settings. Existing saves can still load and use those runes.

## Build on Windows

```powershell
.\build.ps1
python -m unittest tests/test_package.py -v
.\build.ps1 -SmokeTest
```

The Release files go to `dist/` and the smoke build goes to `dist-smoke/`. The build detects .NET 9 on PATH or in `%TEMP%\lex-dotnet9`, and Godot 4.5.1 in `%TEMP%\lex-godot`. Pass `-SteamApps`, `-Dotnet`, or `-Godot` to override those locations.

The packer uses the original STS1 art when it finds `ninja.jar` in the workshop directory or at `-OriginalArtJar`. With a missing JAR, it packages the four bundled PNGs as Godot textures. To test the fallback package, build with `-OriginalArtJar .\missing.jar` and set `HEXTECH_EXPECT_FALLBACK=1` before running the package tests.

The smoke DLL runs automatically when STS2 reaches the main menu. Launch it with the dependencies in an isolated game profile. The harness logs `HEXTECH SMOKE PASSED` and exits on success. Use the Release package for normal play.
