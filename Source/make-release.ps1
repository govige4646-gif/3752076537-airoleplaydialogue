$ErrorActionPreference = 'Stop'

$sourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$modDir = Resolve-Path (Join-Path $sourceDir '..')

$sourcePath = Join-Path $sourceDir 'AICharacterMemoryDialogue.cs'
$sourceText = Get-Content -LiteralPath $sourcePath -Raw
if ($sourceText -match 'private static readonly bool EnableRuntimeFileLog = true;') {
    $sourceText = $sourceText.Replace('private static readonly bool EnableRuntimeFileLog = true;', 'private static readonly bool EnableRuntimeFileLog = false;')
    Set-Content -LiteralPath $sourcePath -Value $sourceText -Encoding UTF8
}

& (Join-Path $sourceDir 'build.ps1')

$configPath = Join-Path $modDir 'AICharacterMemoryDialogue.config.json'
if (Test-Path $configPath) {
    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    if ($config.Providers.DeepSeek) {
        $config.Providers.DeepSeek.ApiKey = ''
    }
    if ($config.Providers.MIMO_PLAN) {
        $config.Providers.MIMO_PLAN.ApiKey = ''
    }
    if ($config.Providers.MIMO_TOKEN) {
        $config.Providers.MIMO_TOKEN.ApiKey = ''
    }
    $config | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath $configPath -Encoding UTF8
}

Remove-Item -LiteralPath (Join-Path $modDir 'AICharacterMemoryDialogue.runtime.log') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $modDir 'AI角色记忆对话_发布包.zip') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $modDir 'AI角色记忆对话--初代内测.zip') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $modDir 'Release') -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Prepared current mod folder for release: $modDir"
