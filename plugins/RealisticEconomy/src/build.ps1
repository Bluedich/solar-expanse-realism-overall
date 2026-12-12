# Builds RealisticEconomy.dll with the .NET Framework C# compiler built into Windows (C# 5).
# Run from anywhere:  powershell -ExecutionPolicy Bypass -File build.ps1 [output path]
$ErrorActionPreference = "Stop"
$src     = $PSScriptRoot
$game    = (Resolve-Path "$src\..\..\..\..").Path
$managed = "$game\Solar Expanse_Data\Managed"
$core    = "$game\BepInEx\core"
$out     = (Resolve-Path "$src\..").Path + "\RealisticEconomy.dll"
if ($args.Count -gt 0) { $out = $args[0] }   # e.g. a scratch path while the game locks the installed DLL
$csc     = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

& $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /warn:4 "/out:$out" `
    "/reference:$managed\mscorlib.dll" `
    "/reference:$managed\System.dll" `
    "/reference:$managed\System.Core.dll" `
    "/reference:$managed\netstandard.dll" `
    "/reference:$managed\UnityEngine.dll" `
    "/reference:$managed\UnityEngine.CoreModule.dll" `
    "/reference:$managed\UnityEngine.AnimationModule.dll" `
    "/reference:$managed\UnityEngine.UI.dll" `
    "/reference:$managed\Assembly-CSharp.dll" `
    "/reference:$managed\Sirenix.Serialization.dll" `
    "/reference:$managed\Sirenix.OdinInspector.Attributes.dll" `
    "/reference:$core\BepInEx.dll" `
    "/reference:$core\0Harmony.dll" `
    "$src\Plugin.cs" "$src\VanillaValues.cs" "$src\FeeUi.cs" "$src\Research.cs" "$src\CompanyScreen.cs" "$src\Market.cs" "$src\ServiceSats.cs" "$src\Colonists.cs" "$src\Production.cs" "$src\BuildRules.cs" "$src\..\..\..\shared\LeaveFix.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
Write-Host "Built $out"
