# STEPEFFECTS — C# developer kit

Version 0.2.0 validation candidate · Windows x64 · ME3 asset override package

## Read this first

This is the replacement for the Python/WitchyBND implementation. It includes a complete C# source project and a Windows build script, **not an already compiled or tested executable**. The generation environment has no .NET SDK, GitHub/NuGet network access from the build container, Windows or your working Elden Ring assets. The upstream APIs were checked against public source, but this exact C# project has not been compiled. The initial validation gate is a successful Windows build and self-tests, followed by a real binder round trip and an offline game test.

The initial version intentionally supports **one prepared BND4/FFXBND archive**, with source and reserved destination FXRs and their resource lists already in that archive. It does not import arbitrary effects from other archives, reconstruct missing entries, or merge other mods. This restriction makes the configurator much simpler and preserves the successful game-side setup you already created.

## 1. Install developer prerequisites (once)

Only YOU, the developer, need these tools:

- Windows x64 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (SDK, not just runtime).
- [Git for Windows](https://git-scm.com/download/win) for fetching SoulsFormatsNEXT.
- An internet connection at build time for upstream source and NuGet/runtime restore.
- Your working STEPEFFECTS game assets, and Elden Ring with its original compression DLLs.
- ME3 for in-game validation. Smithbox is optional for verifying the game-side data; WitchyBND is optional for independent inspection, not needed by this utility.

Confirm the prerequisites in PowerShell:

```powershell
dotnet --list-sdks
git --version
```

The SDK list must include 10.x. The upstream project inspected at generation targets net9.0; the net10.0 app references it and the SDK restores compatible reference/runtime packs. If dependency restore fails, inspect the build output rather than changing the formats or trying random compression settings.

## 2. Prepare the real assets

Extract the developer ZIP to a normal local directory (not the Steam game folder, a junction or a symbolic link). Keep an independent backup of your current working mod.

Copy the working game-relative files into `mod/`, for example:

```text
STEPEFFECTS/
  mod/
    regulation.bin
    chr/                             (only if your working mod uses this)
    sfx/
      sfxbnd_commoneffects.ffxbnd.dcx
```

The archive must already contain the exact custom entries that work in your game:

- `f900000000.fxr` — player footsteps
- `f900000001.fxr` — Dane's Footwork trail
- Matching `.ffxreslist` or `.ffxlist` entries for both
- Original FXRs and their original resource lists, plus the required resources

The utility modifies the existing two custom entries; it does not create binder member IDs, change binder filenames, rewrite regulation.bin, alter the player foot identifier, or edit animations. This ensures it retains the exact player-only mapping that you verified. If your working archive has a different filename, change `[Advanced] Archive` in `STEPEFFECTS.ini` to a path relative to `mod/` (for example `sfx/sfxbnd_c0000.ffxbnd.dcx`). Both reserved entries must still be in the same archive. If they are in different binders, report that: this version does not support a multi-binder transaction.

Remove `PUT-YOUR-...-HERE.txt` placeholders before release. Do not copy vanilla Game directory contents wholesale or replace any file in the Steam installation.

## 3. Build the Windows executable

Double-click **Build EXE.bat**, or from PowerShell in the extracted kit:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

The script:

1. Checks the developer SDK.
2. Clones SoulsFormatsNEXT into `vendor/SoulsFormatsNEXT` on the first build. Subsequent builds reuse that checkout. Alternatively it can unpack an included exact upstream source snapshot.
3. Records the upstream commit in `SoulsFormatsNEXT-revision.txt`. For subsequent reproducible builds, use `-Revision <commit>` with a Git checkout. Do not publish a release built from an unreviewed newer revision.
4. Calls `dotnet publish` in Release mode with Windows x64, self-contained, single-file publishing and native-library extraction enabled. Trimming and Native AOT are disabled for the initial compatibility build.
5. Runs `ApplyEffects.exe --self-test`. If compilation or tests fail, no release folder is created.
6. Creates a fresh `dist/STEPEFFECTS-<date>-<suffix>/` validation release folder, copies your `mod/` assets, configuration, helper scripts, notices and corresponding source, and prints the actual program/runtime size in MiB.

Equivalent publish command after dependency setup:

```powershell
dotnet publish .\src\STEPEFFECTS.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -o .\build\manual
.\build\manual\ApplyEffects.exe --self-test
```

Retain any additional DLLs emitted by publish; some native/transitive packages may require separate files even with single-file publishing. The end user should not need a .NET runtime installation. Do not use the estimated sizes from earlier planning as measured sizes. The build prints the actual size; zip the release and measure it separately. The Windows build has not yet been executed by the assistant.

## 4. Run the initial validation

From the new `dist/STEPEFFECTS-...` folder (this is separate from the source directory):

1. Close Elden Ring.
2. Run `List Effects.bat` (equivalent to `.\ApplyEffects.exe --list`).
3. Inspect `supported_effects.txt`. Only IDs present in this binder with a unique FXR, a matching resource list, matching header ID, and compatible directory layout are included. `unsupported_effects.txt` explains rejected IDs. It is not a visual compatibility list.
4. Set two supported IDs in `STEPEFFECTS.ini`. The example `4012` and `4871` are test values only. Use IDs known to work in your actual prepared archive if they are unavailable.
5. Run `Verify Effects.bat` (equivalent to `.\ApplyEffects.exe --check`). This performs a full staged write and read-back, but NEVER installs the result. It checks every binder member against the intended bytes and verifies the outer DCX header, excluding compressed/uncompressed sizes.
6. Run `ApplyEffects.exe`. It makes a backup of the existing archive and replaces it only after successful validation. Run it again without changing the INI: it should report `Already up to date`.
7. Test your existing ME3 profile offline. See section 6.

The app looks for the game's own Oodle compression library via Steam registry entries and libraryfolders.vdf. If automatic detection fails, set:

```ini
[Advanced]
GameDirectory = D:\SteamLibrary\steamapps\common\ELDEN RING\Game
Archive = sfx/sfxbnd_commoneffects.ffxbnd.dcx
```

Set the directory containing `eldenring.exe` and its `oo2core_*_win64.dll`, not the Steam library root. The program uses `SoulsFormats.Oodle.SearchPaths` before reading the binder; it does not copy, package or modify the DLL. ZSTD-compressed archives are handled by the library's ZstdNet dependency. If the original uses a DCX variant not supported by the upstream library, the program refuses to install a guessed output.

### Command line reference

Run in the release directory, not the Steam game directory. All file paths are resolved relative to the executable location (not the working directory).

| Command | Behavior |
|---|---|
| `ApplyEffects.exe` | Apply INI choices, pause before exit |
| `ApplyEffects.exe --no-pause` | Same operation without pause (for scripts) |
| `ApplyEffects.exe --list` | Read-only binder inspection; write supported/excluded ID text lists |
| `ApplyEffects.exe --check` | Full dry-run repack and read-back; no replacement |
| `ApplyEffects.exe --restore` | Restore most recent backup; back up the replaced version |
| `ApplyEffects.exe --self-test` | Synthetic code/format tests; no game files needed |
| `ApplyEffects.exe --help` | Show available options |

Exit code 0 = success; 1 = failure. `STEPEFFECTS.log` holds the most recent operation and exception details. It may contain local paths; redact personal paths before posting logs. The empty `.stepeffects.lock` file is expected and can remain; an open handle, not the file's existence, prevents concurrent utility runs.

## 5. Implementation details

### Source modules

- `src/Program.cs`: console interface, argument handling, file safety, dry run, archive read/write, backup/restore, listing, logging.
- `src/Effects.cs`: strict FXR header validation, member indexing, plan creation, four destination payload changes and whole-binder verification.
- `src/Settings.cs`: small INI parser, local archive path validation, automatic Steam/Oodle discovery.
- `src/SelfTests.cs`: 12 built-in synthetic tests covering cloning and binder behavior.
- `src/STEPEFFECTS.csproj`: direct source ProjectReference to SoulsFormatsNEXT; no WitchyBND subprocess.
- `Build.ps1`: dependency setup, build, self-test and release staging.

### The actual cloning algorithm

The upstream FXR3 reader confirms the internal signed little-endian 32-bit effect ID at offset `0x0C`. We clone the raw array, change those four bytes only, and use the clone as the replacement payload for an existing reserved binder entry. Every original source remains intact.

```csharp
var result = (byte[])source.Clone();
BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12), targetId);
```

Both source and destination must have valid FXR3 magic, supported header version and matching internal ID. The corresponding source resource-list bytes are copied into the existing destination resource-list member, not the source member. Because all source effects/resources already reside within one binder, no additional textures or models are imported. Some resource requirements may still be context-dependent; the in-game test is essential.

No archive member is added or deleted, and IDs, names, flags and order are retained. The utility builds the entire plan before mutation. `BND4.Read` and `BND4.Write` transparently handle the outer compression and binder file data. The stage is a single temporary archive beside the destination, not a fully extracted directory. The read-back comparison checks decompressed member data and basic binder metadata; it is not a proof of semantic equivalence, or of byte-for-byte identical compressed streams. Re-encoding can change packed bytes outside the selected FXRs even when member content is preserved. The utility rejects changes in the DCX wrapper header other than size fields.

The source archive SHA-256 is checked again before commit. `File.Replace` replaces the destination and retains a backup on the same volume. Backups are outside `mod/`, scoped by archive path, and named uniquely. They are retained until the user cleans them up. Restore swaps back the latest backup and makes a new backup of the replaced file, so successive restore operations can toggle the two most recent states. Keep an independent master copy.

The initial implementation uses synchronous disk processing and in-memory BND4 objects, with no background services, networking, DLL injection or game-process memory access. Memory use depends on the decompressed binder size and verification requires a second BND4 object. The utility queries the game process name only to prevent changes during gameplay. The entire process is external to the running game. It never writes to the original game installation or modifies the user's ME3 profile.

### Why not Native AOT yet?

AOT and aggressive trimming can break reflection or dynamic/native-library behavior. Establish the baseline with the normal self-contained build. If the actual package is too large, a separate experimental build with PublishAot can be evaluated after the real archive tests pass. No AOT compatibility or size is claimed in this release.

## 6. ME3 and game validation

The normal asset package is `STEPEFFECTS/mod`, not the entire utility directory. If `STEPEFFECTS` is next to the user's `profile.me3`, add:

```toml
[[packages]]
path = 'STEPEFFECTS/mod'
```

Use the actual relative path from the existing profile, or an absolute path. ME3 is not asked to run the configurator automatically; the user runs ApplyEffects only after changing their INI. Users who like the preconfigured defaults simply load the package. Keep the existing profile's offline settings and saves intact. Test with a minimal offline profile first, then with the user's normal mod combination.

Required checks (record the outcomes):

- [ ] Windows build completes and all 12 self-tests pass.
- [ ] Real prepared binder appears in `--list`; both targets and chosen sources are recognised.
- [ ] Real `--check` succeeds; SHA-256 of archive before/after dry run matches.
- [ ] Applying works; original FXRs, resource lists and unrelated members preserved.
- [ ] Test walking, running, sprinting, backstepping, rolling and other applicable actions.
- [ ] Test Dane's Footwork trail, including termination after attack.
- [ ] Enemies do not spawn the custom footsteps, and vanilla effects stay normal.
- [ ] Change only footsteps, then only trail, then use same original for both.
- [ ] Repeat identical choices: no unnecessary write/backup.
- [ ] Invalid/missing FXR or malformed INI fails; archive hash unchanged.
- [ ] Restore previous archive and verify in game.
- [ ] Test existing ME3 profile and a Windows PC without Python, WitchyBND or installed .NET runtime.
- [ ] Confirm total release size, dependencies, licenses and Nexus upload requirements.

Use original game-side data for the comparison, not the earlier Python implementation's synthetic test results. The C# self-tests have been written but NOT run in the assistant environment. A successful synthetic test does not establish real Oodle/ZSTD or game compatibility.

## 7. Prepare Nexus release

Only after validation, rename the release folder to `STEPEFFECTS`, ensure its `mod/` contains the working default assets, and set INI defaults to the IDs you actually ship. Generate and include `supported_effects.txt`. Remove logs, backups, development placeholders and temporary files. Zip the final folder and inspect it before publishing. Do not include an Oodle DLL or unmodified game files merely because they were used during development.

Example end-user package:

```text
STEPEFFECTS/
  ApplyEffects.exe
  STEPEFFECTS.ini
  README.txt
  List Effects.bat
  Verify Effects.bat
  Restore Previous Effects.bat
  ME3-profile-entry.txt
  supported_effects.txt
  LICENSE.txt
  THIRD_PARTY.txt
  mod/ ...
  source/ ...
```

Keep any publish-generated companion files if required. The source folder includes the exact upstream revision snapshot and the build scripts. SoulsFormatsNEXT is GPL-3.0; this linked utility's generated C# source is provided under GPL-3.0-only. Review the exact built dependencies' licenses, .NET runtime notices, complete corresponding-source requirements and any game asset redistribution restrictions before public distribution. `THIRD_PARTY.txt` is a starting point, not a certification of license compliance. Review current Nexus Mods policies and disclose AI assistance where required. ME3 does not merge conflicting `regulation.bin` or FFXBND overrides; document conflicts with other mods that replace these same files.

## Sources for technical verification

- SoulsFormatsNEXT project and API usage: https://github.com/soulsmods/SoulsFormatsNEXT
- BND4 implementation: https://github.com/soulsmods/SoulsFormatsNEXT/blob/master/SoulsFormats/Formats/Binder/BND4/BND4.cs
- BinderFile fields: https://github.com/soulsmods/SoulsFormatsNEXT/blob/master/SoulsFormats/Formats/Binder/BinderFile.cs
- FXR header layout: https://github.com/soulsmods/SoulsFormatsNEXT/blob/master/SoulsFormats/Formats/FXR3.cs
- Oodle search paths: https://github.com/soulsmods/SoulsFormatsNEXT/blob/master/SoulsFormats/Utilities/Compression/Oodle/Oodle.cs
- DCX handling: https://github.com/soulsmods/SoulsFormatsNEXT/blob/master/SoulsFormats/Formats/DCX.cs
- ME3 profile creation: https://github.com/garyttierney/me3/blob/main/docs/user-guide/creating-mod-profiles.md
- FXR resource lists: https://soulsmodding.wikidot.com/tutorial:fxr-files-for-sfx-explained

These were checked at development time, not vendored into the source kit. The build script retrieves and records the actual upstream revision. Send the first build error or STEPEFFECTS.log if validation fails; do not experiment on your only working copy.
