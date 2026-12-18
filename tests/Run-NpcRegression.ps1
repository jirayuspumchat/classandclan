# Run from PowerShell with a Unity 6 installation that includes Roslyn and Mono.
param([string]$UnityData = 'C:\Program Files\Unity\Hub\Editor\6000.6.3f1\Editor\Data')
$ErrorActionPreference = 'Stop'
$compiler = Get-ChildItem "$UnityData/DotNetSdk/sdk" -Directory |
    Sort-Object Name -Descending | Select-Object -First 1
$work = Join-Path ([IO.Path]::GetTempPath()) ("npc-check-" + [guid]::NewGuid().ToString('N'))
$oldMono = $env:MONO_PATH
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    New-Item -ItemType Directory -Path $work | Out-Null
    $refs = 'mscorlib','System','System.Core','System.Xml','System.Runtime.Serialization','System.Numerics','Facades/netstandard' |
        ForEach-Object { '/r:"' + $UnityData + '/MonoBleedingEdge/lib/mono/4.5/' + $_ + '.dll"' }
    $refs += Get-ChildItem "$UnityData/Managed/UnityEngine" -Filter '*.dll' |
        ForEach-Object { '/r:"' + $_.FullName + '"' }
    $src = rg --files unity/Assets/Scripts -g '*.cs' -g '!**/Dev/**'
    if ($LASTEXITCODE) { throw 'Runtime scripts not found' }
    $options = @('/nologo','/langversion:9','/nostdlib+','/target:exe','/main:NpcRegression',('/out:"'+$work+'/Test.exe"'))
    ($options + $refs + $src + 'tests/NpcRegression.cs') | Set-Content -Encoding UTF8 "$work/sources.rsp"
    & "$UnityData/NetCoreRuntime/dotnet.exe" "$($compiler.FullName)/Roslyn/bincore/csc.dll" "@$work/sources.rsp"
    if ($LASTEXITCODE) { throw 'C# compilation failed' }
    $env:MONO_PATH = "$UnityData/Managed/UnityEngine"
    & "$UnityData/MonoBleedingEdge/bin/mono.exe" "$work/Test.exe"
    if ($LASTEXITCODE) { throw 'NPC regression failed' }
}
finally {
    $env:MONO_PATH = $oldMono
    Pop-Location
    foreach ($name in 'Test.exe','sources.rsp') {
        $file = Join-Path $work $name
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    if ([IO.Directory]::Exists($work)) { [IO.Directory]::Delete($work, $false) }
}
