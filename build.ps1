param(
    [Parameter(Mandatory = $true)][string]$KeePassDir,
    [string]$Output,
    [string]$Compiler,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$name = 'KeePassLinkedEntries'
$config = Get-Content "$project\config\build.json" -Raw | ConvertFrom-Json
if (-not $Output) { $Output = "$project\out" }
$KeePassDir = (Resolve-Path -LiteralPath $KeePassDir).ProviderPath.TrimEnd('\')
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output).TrimEnd('\')
if ("$Output\".StartsWith("$KeePassDir\", [StringComparison]::OrdinalIgnoreCase)) { throw 'The output folder must be outside the KeePass folder.' }

$keepass = "$KeePassDir\KeePass.exe"
if (-not (Test-Path "$keepass") -or -not (Test-Path "$keepass.config")) { throw "No portable KeePass in: $KeePassDir" }
$found = (Get-Item $keepass).VersionInfo
$found = "$($found.FileMajorPart).$($found.FileMinorPart)"
if ($found -ne $config.keepassVersion) { throw "KeePass $($config.keepassVersion) is required, found $found." }

if (-not $Compiler) {
    $Compiler = @(Get-ChildItem "$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe", "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -ErrorAction SilentlyContinue)[0].FullName
}
$framework = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
if (-not $Compiler) { throw 'The Visual Studio C# compiler was not found. Install the Visual Studio Build Tools or give -Compiler.' }
if (-not (Test-Path "$framework\mscorlib.dll")) { throw 'The .NET Framework 4.8 targeting pack was not found.' }

New-Item -ItemType Directory -Force $Output | Out-Null
$common = @('/nologo', '/noconfig', '/nostdlib+', '/langversion:5', '/warnaserror+', '/deterministic+', '/optimize+', '/debug-', "/pathmap:$project=.", "/r:$framework\mscorlib.dll", "/r:$framework\System.dll", "/r:$framework\System.Core.dll", "/r:$framework\System.Drawing.dll", "/r:$framework\System.Windows.Forms.dll", "/r:$keepass")
$sources = @(Get-ChildItem "$project\src\$name" -Recurse -Filter *.cs | Sort-Object FullName | ForEach-Object FullName)
$dll = "$Output\$name.dll"
& $Compiler @common /target:library "/out:$dll" "/resource:$project\THIRD-PARTY-NOTICES.txt,$name.THIRD-PARTY-NOTICES.txt" "/resource:$project\LICENSE,$name.LICENSE" $sources
if ($LASTEXITCODE) { throw 'The plugin did not compile.' }

if ($SkipTests) {
    'Unit tests: not run'
} else {
    $run = "$Output\unit"
    New-Item -ItemType Directory -Force $run | Out-Null
    Copy-Item -Force $keepass, "$keepass.config" $run
    & $Compiler @common /target:exe "/out:$run\$name.Tests.exe" "/resource:$project\THIRD-PARTY-NOTICES.txt,$name.THIRD-PARTY-NOTICES.txt" "/resource:$project\LICENSE,$name.LICENSE" $sources @(Get-ChildItem "$project\tests\Unit" -Filter *.cs | ForEach-Object FullName)
    if ($LASTEXITCODE) { throw 'The unit tests did not compile.' }
    Copy-Item -Force "$keepass.config" "$run\$name.Tests.exe.config"
    & "$run\$name.Tests.exe" "$run"
    if ($LASTEXITCODE) { throw 'Unit tests failed.' }
}

"Plugin:  $dll"
"SHA-256: $((Get-FileHash $dll -Algorithm SHA256).Hash.ToLowerInvariant())"
