param([string]$Destination = "evidence")
$ErrorActionPreference = 'Stop'
$suiteRoot = $PSScriptRoot
$archiveRoot = Join-Path $suiteRoot $Destination
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$archivePath = Join-Path $archiveRoot $stamp
New-Item -ItemType Directory -Path $archivePath -Force | Out-Null
foreach ($name in @('playwright-report', 'test-results')) {
  $source = Join-Path $suiteRoot $name
  if (Test-Path -LiteralPath $source) {
    Copy-Item -LiteralPath $source -Destination $archivePath -Recurse
  }
}
Write-Output "Evidence archived to $archivePath"
