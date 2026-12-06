# SPDX-License-Identifier: GPL-3.0-only
# Developer-only script. Does not install anything or modify the game.
param([string]$Revision = "", [switch]$SkipReleaseCopy)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$root = $PSScriptRoot
function Run([string]$Exe, [string[]]$Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Exe failed with exit code $LASTEXITCODE" }
}
try {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 10 SDK (Windows x64), then reopen the terminal: https://dotnet.microsoft.com/download/dotnet/10.0' }
    if (-not ((& dotnet --list-sdks) -match '^10\.')) { throw 'The .NET 10 SDK is required.' }
    $vendor = Join-Path $root 'vendor\SoulsFormatsNEXT'
    $vendorProject = Join-Path $vendor 'SoulsFormats\SoulsFormats.csproj'
    $sourceZip = Join-Path $root 'SoulsFormatsNEXT-source.zip'
    $revisionFile = Join-Path $root 'SoulsFormatsNEXT-revision.txt'
    if (-not (Test-Path $vendorProject)) {
        New-Item -ItemType Directory -Force (Split-Path $vendor) | Out-Null
        if (Test-Path $sourceZip) {
            Expand-Archive -LiteralPath $sourceZip -DestinationPath $vendor -Force
        } else {
            if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Install Git for Windows to fetch SoulsFormatsNEXT: https://git-scm.com/download/win' }
            Run 'git' @('clone','--branch','master','https://github.com/soulsmods/SoulsFormatsNEXT.git',$vendor)
        }
    }
    if (-not (Test-Path $vendorProject)) { throw 'Could not locate SoulsFormatsNEXT project after dependency setup.' }
    if (Test-Path (Join-Path $vendor '.git')) {
        if ($Revision) { Run 'git' @('-C',$vendor,'checkout','--detach',$Revision) }
        $commit = (& git -C $vendor rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Unable to record upstream revision.' }
        $dirty = & git -C $vendor status --porcelain --untracked-files=no
        if ($dirty) { throw 'SoulsFormatsNEXT tracked files have local edits. Commit them or use an unmodified checkout before building.' }
        Set-Content -LiteralPath $revisionFile -Value $commit -Encoding ASCII
        Write-Host "SoulsFormatsNEXT revision: $commit"
    } elseif ($Revision) { throw 'Cannot select a revision in an extracted source snapshot; use the recorded revision.' }
    elseif (-not (Test-Path $revisionFile)) { throw 'Source snapshot must include SoulsFormatsNEXT-revision.txt.' }
    $project = Join-Path $root 'src\STEPEFFECTS.csproj'
    $out = Join-Path $root ('build\publish-' + [Guid]::NewGuid().ToString('N'))
    # STEPEFFECTS compatibility patch for the legacy Elden Ring Oodle 2.6 DLL.
    # Apply only during compilation; restore the upstream checkout afterwards.
    # This script is included in corresponding source releases so the build is reproducible.
    $oodleFile = Join-Path $vendor 'SoulsFormats\Utilities\Compression\Oodle\OodleCompressor.cs'
    $originalBytes = [System.IO.File]::ReadAllBytes($oodleFile)
    $originalText = [System.IO.File]::ReadAllText($oodleFile)
    $needle = 'return new OodleCompressor(handle, QueryVersion(handle));'
    if ([regex]::Matches($originalText, [regex]::Escape($needle)).Count -ne 1) {
        throw 'Unexpected SoulsFormatsNEXT Oodle loader source. Use the validated revision e25d1a5c3cda83b801fdefe00f4d2903892cc526 or review the patch before building.'
    }
    $compat = @'
uint version;
                try
                {
                    version = QueryVersion(handle);
                }
                catch (EntryPointNotFoundException) when (
                    string.Equals(System.IO.Path.GetFileName(path),
                        "oo2core_6_win64.dll", StringComparison.OrdinalIgnoreCase))
                {
                    // Legacy Oodle 2.6 builds can omit the version/logging exports.
                    // Only the major component is consumed by this constructor.
                    // Keep the normal constructor's required codec export checks.
                    version = 6u << 16;
                    Console.Error.WriteLine("Using legacy Oodle 2.6 compatibility fallback: " + path);
                }
                return new OodleCompressor(handle, version);
'@
    try {
        [System.IO.File]::WriteAllText($oodleFile, $originalText.Replace($needle, $compat), [System.Text.UTF8Encoding]::new($false))
        Write-Host 'Applied legacy Oodle 2.6 compatibility patch for this build.'
        Run 'dotnet' @('publish',$project,'-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true','-p:PublishTrimmed=false','-p:EnableSourceLink=false','-p:EnableSourceControlManagerQueries=false','-o',$out)
    } finally {
        [System.IO.File]::WriteAllBytes($oodleFile, $originalBytes)
    }
    $exe = Join-Path $out 'ApplyEffects.exe'
    if (-not (Test-Path $exe)) { throw 'Publish did not produce ApplyEffects.exe.' }
    Write-Host 'Running executable self-tests...'
    Run $exe @('--self-test')
    # Keep runtime-native dependencies if publish emitted any beside the executable.
    if ($SkipReleaseCopy) { Write-Host "Tested build: $out"; exit 0 }
    $release = Join-Path $root ('dist\STEPEFFECTS-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,6))
    New-Item -ItemType Directory -Force $release | Out-Null
    Copy-Item -Path (Join-Path $out '*') -Destination $release -Recurse -Force
    foreach ($file in @('STEPEFFECTS.ini','README.txt','ME3-profile-entry.txt','List Effects.bat','Verify Effects.bat','Restore Previous Effects.bat','LICENSE.txt','THIRD_PARTY.txt')) { Copy-Item -LiteralPath (Join-Path $root $file) -Destination $release }
    Copy-Item -LiteralPath (Join-Path $root 'mod') -Destination $release -Recurse
    # Include exact buildable corresponding source. Do not copy game assets into source.
    $source = Join-Path $release 'source'
    New-Item -ItemType Directory -Force $source | Out-Null
    $sourceSrc = Join-Path $source 'src'
    New-Item -ItemType Directory -Force $sourceSrc | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $root 'src') -File | Where-Object { $_.Extension -in '.cs','.csproj' } | Copy-Item -Destination $sourceSrc
    foreach ($file in @('Build.ps1','Build EXE.bat','STEPEFFECTS.ini','README.txt','ME3-profile-entry.txt','List Effects.bat','Verify Effects.bat','Restore Previous Effects.bat','LICENSE.txt','THIRD_PARTY.txt','SoulsFormatsNEXT-revision.txt')) { Copy-Item -LiteralPath (Join-Path $root $file) -Destination $source }
    Copy-Item -LiteralPath (Join-Path $root 'docs') -Destination $source -Recurse
    New-Item -ItemType Directory -Force (Join-Path $source 'mod\sfx') | Out-Null
    $archive = Join-Path $source 'SoulsFormatsNEXT-source.zip'
    if (Test-Path (Join-Path $vendor '.git')) { Run 'git' @('-C',$vendor,'archive','--format=zip','-o',$archive,'HEAD') }
    else { Copy-Item -LiteralPath $sourceZip -Destination $archive }
    $size = ((Get-ChildItem -LiteralPath $out -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1MB)
    Write-Host ('Published program and runtime files: {0:N1} MiB' -f $size)
    Write-Host "Validation release folder: $release"
    Write-Host 'Before distribution: test actual DCX archive, verify default effects, review third-party notices and Nexus policy.'
    exit 0
} catch { Write-Error -ErrorAction Continue $_; exit 1 }
