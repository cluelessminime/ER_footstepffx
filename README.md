# STEPEFFECTS

An offline configuration utility for custom player footsteps and Dane’s Footwork trails in Elden Ring. The game-side mod was developed and tested by the mod author; the C# configurator was developed with AI assistance, then compiled and validated by the author.

## Players

**This repository is the configurator source, not the complete mod.** Obtain the complete STEPEFFECTS package from the author’s Nexus Mods release when available. It must include the working `mod/` game assets, configuration, supported effects list and the compiled utility. GitHub Releases provides the configurator only; do not download the source ZIP expecting a playable mod.

Extract the complete mod, and add its `mod/` folder to your existing ME3 profile. If the `STEPEFFECTS` folder is beside `profile.me3`, use:

```toml
[[packages]]
path = 'STEPEFFECTS/mod'
```

Close the game before customising. Choose IDs from `supported_effects.txt`, edit `STEPEFFECTS.ini`, run `ApplyEffects.exe`, and launch the existing ME3 profile offline. The two reserved effect IDs are 900000000 and 900000001; originals are not replaced. The configurator modifies the prepared mod binder only. It loads the compression library from your installed game. No WitchyBND, Python, Smithbox or separately installed .NET runtime is required for the self-contained Windows x64 build.

Only IDs structurally supported by the prepared archive are selectable. Appearance and performance are not individually guaranteed. Other mods replacing the same assets may require merging. Keep independent backups. Do not copy the Oodle DLL into a distribution.

## Source and public builds

The vendored SoulsFormatsNEXT snapshot is at revision `e25d1a5c3cda83b801fdefe00f4d2903892cc526`. `Build.ps1` applies the legacy Oodle 2.6 compatibility patch during compilation and restores the dependency source afterward. The .NET SDK and GitHub Actions references are pinned. The workflow records the restored dependency inventory; a full NuGet transitive lock file has not yet been established.

GitHub Actions uses the same build script and runs its synthetic self-tests before publishing any artifacts. No Elden Ring assets are needed to compile or run those tests. The published executable is not a claim that all effects work, or a security audit. For maintainer instructions see [GitHub release guide](docs/GITHUB_RELEASE.md).

Build locally on Windows with .NET SDK 10.0.404:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 -SkipReleaseCopy
```

`-SkipReleaseCopy` is necessary for this source-only snapshot; the original full development packaging mode expects local mod assets and a dependency archive. The compiled files are in the printed `build/publish-...` directory. See [developer guide](docs/DEVELOPER_GUIDE.md) for the application’s design and game validation.

## Verify a distributed executable

Download `SHA256SUMS.txt` from the corresponding GitHub Release and compare the `ApplyEffects.exe` digest with:

```powershell
Get-FileHash .\ApplyEffects.exe -Algorithm SHA256
```

Matching digests identify the same bytes. With GitHub CLI installed, verify the build provenance using your actual repository name (replace OWNER):

```powershell
gh attestation verify .\ApplyEffects.exe --repo OWNER/STEPEFFECTS
```

An attestation links the binary to the public source commit and build workflow. It does not establish that the code is harmless. Inspect the source, dependencies and workflow or build locally if desired.

## Licence and credits

The configurator is GPL-3.0-only; see [LICENSE.txt](LICENSE.txt). SoulsFormatsNEXT and its contributors are credited in [THIRD_PARTY.txt](THIRD_PARTY.txt). Upstream source and licence are included under `vendor/`. The compression DLL and Elden Ring game assets are not included here. Review all runtime and dependency notices and applicable asset and community database permissions before public distribution.
