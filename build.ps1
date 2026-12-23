param(
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option',
    [string]$Out = (Join-Path $PSScriptRoot 'dist'),
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $Game 'NuclearOption_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$null = New-Item -ItemType Directory -Force -Path $Out
$Out = (Resolve-Path -LiteralPath $Out).Path
$opts = @('/nologo','/optimize+','/codepage:65001','/noconfig','/nostdlib+','/warn:4')
foreach ($name in 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.UI',
    'UnityEngine.CoreModule','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.IMGUIModule',
    'UnityEngine.TextCoreFontEngineModule','UnityEngine.TextCoreTextEngineModule','Unity.TextMeshPro',
    'UnityEngine.InputLegacyModule','UnityEngine.PhysicsModule','Assembly-CSharp','Rewired_Core',
    'Mirage','Mirage.SocketLayer','UniTask','com.rlabrecque.steamworks.net') {
    $opts += "/reference:$managed\$name.dll"
}
$opts += @("/reference:$core\BepInEx.dll","/reference:$core\0Harmony.dll")
$sources = (Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name).FullName
$dll = Join-Path $Out 'GOverride.dll'
& $csc @opts /target:library "/out:$dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed' }
Get-FileHash -LiteralPath $dll -Algorithm SHA256
if ($Test) {
    $tests = (Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File | Sort-Object Name).FullName
    $runner = Join-Path $Out 'Tests.exe'
    & $csc @opts /target:exe "/out:$runner" "/reference:$dll" @tests
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
    '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' | Set-Content -LiteralPath (Join-Path $Out 'Tests.runtimeconfig.json') -Encoding ASCII
    & dotnet $runner $managed $core
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
    foreach ($pair in @(@('Bindings','BindingSim'),@('HostPolicy','Mock'))) {
        $check = Join-Path $Out ($pair[1]+'.exe')
        & $csc /nologo /codepage:65001 "/out:$check" (Join-Path $PSScriptRoot 'src\OverrideState.cs') (Join-Path $PSScriptRoot ('src\'+$pair[0]+'.cs')) (Join-Path $PSScriptRoot ('tests\sim\'+$pair[1]+'.cs'))
        if ($LASTEXITCODE -ne 0) { throw 'Simulation build failed' }
        & $check
        if ($LASTEXITCODE -ne 0) { throw 'Simulation failed' }
    }
}
