# Publish Release: bump the patch version in src\GetUp.csproj by 0.0.1
# (1.0.0 -> 1.0.1 -> 1.0.2 ...), then publish framework-dependent to ..\release\.
# Invoked by the VS Code "Publish Release" task (see .vscode\tasks.json).
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$srcDir = Join-Path $repoRoot 'src'
$csproj = Join-Path $srcDir 'GetUp.csproj'

$text = Get-Content $csproj -Raw
$m = [regex]::Match($text, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (-not $m.Success) { throw 'Version element not found in GetUp.csproj' }

$newVersion = '{0}.{1}.{2}' -f [int]$m.Groups[1].Value, [int]$m.Groups[2].Value, ([int]$m.Groups[3].Value + 1)
$text = [regex]::Replace($text, '<Version>\d+\.\d+\.\d+</Version>', "<Version>$newVersion</Version>", 1)
Set-Content -Path $csproj -Value $text -NoNewline
Write-Host "Bumped version to $newVersion"

Push-Location $srcDir
try {
    dotnet publish -c Release
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
}
finally {
    Pop-Location
}
