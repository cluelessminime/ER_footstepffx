STEPEFFECTS | 0.2.0 validation build
===================================
Custom player footstep and Dane's Footwork trail effects for Elden Ring.

INSTALL (for the final built package, not the source-only developer kit)
1. Extract STEPEFFECTS anywhere you keep your mods.
2. Add STEPEFFECTS/mod to your existing ME3 profile. See ME3-profile-entry.txt.
3. Launch your existing ME3 profile offline. Default effects are preconfigured
   by the mod author in the final game asset package.

CUSTOMISE
1. Close Elden Ring.
2. Open STEPEFFECTS.ini with Notepad and change Footstep and/or FootworkTrail.
   Use an original numeric FXR ID. Run List Effects.bat to see available IDs.
3. Double-click ApplyEffects.exe. Wait for SUCCESS or Already up to date.
4. Launch your normal ME3 profile. No custom launcher is needed.

The executable is self-contained for Windows x64 when built as instructed.
No WitchyBND, Python, Smithbox or separately installed .NET runtime is needed.
For Oodle-compressed archives it uses the compression DLL from YOUR installed
Elden Ring game. Steam is detected automatically; if that fails, set the
GameDirectory entry in the INI to your ELDEN RING\Game folder. Do not download
Oodle from third-party websites.

Verify Effects.bat tests a repack without installing it. Restore Previous
Effects.bat restores the latest saved archive (and saves the replaced one).
Backups and logs live outside the ME3 mod folder. Invalid choices are rejected
before replacement. Do not run during gameplay. Do not move or link the mod
archive into the original Game directory. Keep an independent backup as well.

COMPATIBILITY
Only effects present in the prepared binder with matching raw resource lists
are supported. The list is structural, not a guarantee of in-game behavior.
Some effects are unsuitable for trails or may have missing contextual resources.
Other mods overriding the same regulation.bin or SFX binder require a compatible
merged version. ME3 does not merge these binary files automatically.

DEVELOPER KIT
The ZIP you initially receive contains source, not a compiled Windows executable
or game assets. See docs/DEVELOPER_GUIDE.md. The build script generates a release
folder; it must still be tested with actual game assets before uploading.
