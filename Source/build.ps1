$ErrorActionPreference = 'Stop'

$sourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Resolve-Path (Join-Path $sourceDir '..')
$outDll = Join-Path $outDir 'AICharacterMemoryDialogue.dll'
$tempDll = Join-Path $env:TEMP 'AICharacterMemoryDialogue.dll'
$roslynCsc = Join-Path $env:TEMP 'roslyn-compilers\pkg\tasks\net472\csc.exe'
$csc = if (Test-Path $roslynCsc) { $roslynCsc } else { 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }

$dir = $outDir
$managed = $null
while ($dir -and -not $managed) {
    $candidate = Join-Path $dir 'Amazing Cultivation Simulator_Data\Managed'
    if (Test-Path $candidate) {
        $managed = $candidate
        break
    }
    $parent = Split-Path -Parent $dir
    if ($parent -eq $dir) {
        break
    }
    $dir = $parent
}

if (-not $managed) {
    throw 'Could not locate Amazing Cultivation Simulator_Data\Managed from the mod directory.'
}

$mscorlib = Join-Path $managed 'mscorlib.dll'
$system = Join-Path $managed 'System.dll'
$systemCore = Join-Path $managed 'System.Core.dll'
$unityEngine = Join-Path $managed 'UnityEngine.dll'
$unityCore = Join-Path $managed 'UnityEngine.CoreModule.dll'
$unityImgui = Join-Path $managed 'UnityEngine.IMGUIModule.dll'
$unityTextRendering = Join-Path $managed 'UnityEngine.TextRenderingModule.dll'
$unityWebRequest = Join-Path $managed 'UnityEngine.UnityWebRequestModule.dll'
$assemblyCSharp = Join-Path $managed 'Assembly-CSharp.dll'
$assemblyFirstpass = Join-Path $managed 'Assembly-CSharp-firstpass.dll'
$source = Join-Path $sourceDir 'AICharacterMemoryDialogue.cs'
$compileSource = $source
if ($csc -eq $roslynCsc) {
    $compileSource = Join-Path $env:TEMP 'AICharacterMemoryDialogue.compile.cs'
    Copy-Item -Force -Path $source -Destination $compileSource
}

$commonArgs = @(
    '/nologo',
    '/target:library',
    '/optimize+',
    '/codepage:65001',
    '/noconfig',
    '/nostdlib+',
    "/reference:$mscorlib",
    "/reference:$system",
    "/reference:$systemCore",
    "/reference:$unityEngine",
    "/reference:$unityCore",
    "/reference:$unityImgui",
    "/reference:$unityTextRendering",
    "/reference:$unityWebRequest",
    "/reference:$assemblyCSharp",
    "/reference:$assemblyFirstpass",
    "/out:$tempDll",
    $compileSource
)

if ($csc -eq $roslynCsc) {
    $commonArgs = @('/langversion:latest') + $commonArgs
}

& $csc @commonArgs

if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}

Copy-Item -Force -Path $tempDll -Destination $outDll
Write-Host "Built $outDll"
