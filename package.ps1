param(
    [string]$Out = (Join-Path $PSScriptRoot 'release'),
    [string]$Dll = (Join-Path $PSScriptRoot 'dist\GOverride.dll'),
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9-]{0,38}$')][string]$Owner = 'kor1chW',
    [ValidatePattern('^[a-zA-Z0-9_-][a-zA-Z0-9_.-]*$')][string]$Repo = 'RuWing-GOverride'
)
# Creates local drafts only. Publishing / submitting to NOMNOM is a separate step.
$ErrorActionPreference = 'Stop'
$file = Get-Item -LiteralPath $Dll
$assembly = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
if ($file.Name -cne 'GOverride.dll' -or $assembly.Name -cne 'GOverride') { throw 'Expected GOverride.dll' }
$version = $assembly.Version.ToString(3)
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$base = "https://github.com/$Owner/$Repo"
$artifact = [ordered]@{
    fileName = $file.Name
    version = $version
    category = 'release'
    type = 'plugin'
    gameVersion = '0.35'
    downloadUrl = "$base/releases/download/v$version/GOverride.dll"
    hash = "sha256:$hash"
    dependencies = @()
    incompatibilities = @([ordered]@{ id = 'NOCobra'; version = '1.1.0' })
}
$manifest = [ordered]@{
    id = 'com.ruwing.goverride'
    displayName = 'RuWing-GOverride'
    description = 'Override G and angle-of-attack limits with one button. Keep stability assist, get pilot and wing load warnings, and choose which limits to override. Multiplayer requires host permission. Optional wing fatigue is single-player only.'
    tags = @('mod', 'Flight Controls')
    urls = @([ordered]@{name = 'info'; url = $base})
    authors = @($Owner)
    githubOwner = $Owner
    githubRepoName = $Repo
    autoUpdateArtifacts = 'True'
    isClientOrServer = 'Both'
    isAiAssisted = 'True'
    releaseAssetName = 'GOverride.dll'
    artifacts = @($artifact)
}
$null = New-Item -ItemType Directory -Force -Path $Out
$Out = (Resolve-Path -LiteralPath $Out).Path
if ($file.FullName -ne (Join-Path $Out 'GOverride.dll')) {
    Copy-Item -LiteralPath $file.FullName -Destination $Out -Force
}
$json = ConvertTo-Json -InputObject $manifest -Depth 10
[IO.File]::WriteAllText((Join-Path $Out ($manifest.id+'.json')), $json + [Environment]::NewLine)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Write-OverrideBundle([string]$Target, [System.Collections.IDictionary]$Files) {
    $stream = [IO.File]::Open($Target, 'Create', 'Write', 'None')
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entry in $Files.GetEnumerator()) {
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
}
$pack = [ordered]@{
    'BepInEx/plugins/GOverride/GOverride.dll' = $file.FullName
    'RuWing-GOverride-README.md' = (Join-Path $PSScriptRoot 'README.md')
}
$archive = "RuWing-GOverride-$version.zip"
Write-OverrideBundle (Join-Path $Out $archive) $pack
$zipHash = (Get-FileHash -LiteralPath (Join-Path $Out $archive) -Algorithm SHA256).Hash.ToLowerInvariant()
@("$hash  GOverride.dll", "$zipHash  $archive") | Set-Content -Encoding ASCII -LiteralPath (Join-Path $Out 'SHA256SUMS.txt')
Write-Output "Release files and local NOMNOM manifest in $Out"
