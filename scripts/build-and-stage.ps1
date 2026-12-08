param(
  [string]$Configuration = "Release",
  [string]$ReferencesPath = "C:\Program Files\Autodesk\AutoCAD 2026\C3D",
  [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "Civil3D-MCP-Plugin\Civil3DMcpPlugin.csproj"
$output = Join-Path $root "Civil3D-MCP-Plugin\bin\$Configuration\net8.0-windows\Civil3DMcpPlugin.dll"

Push-Location $root
try {
  Write-Host "== Plugin =="
  dotnet build $project -c $Configuration "-p:Civil3DReferencesPath=$ReferencesPath"
  if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

  Write-Host "== MCP server =="
  npm run build
  if ($LASTEXITCODE -ne 0) { throw "npm run build failed" }

  if (-not $SkipTests) {
    Write-Host "== Tests =="
    npx vitest run
    if ($LASTEXITCODE -ne 0) { throw "vitest failed" }
  }

  Write-Host ""
  Write-Host "Plugin DLL: $output"
  $acad = Get-Process acad -ErrorAction SilentlyContinue
  if ($acad) {
    Write-Warning "Civil 3D is running (pid $($acad.Id -join ', ')). The loaded build stays in memory: NETLOAD the DLL again in a fresh session, or restart Civil 3D. Restart MultiTool so it reloads the MCP server."
  }
  else {
    Write-Host "Civil 3D is not running. Start it, NETLOAD the DLL, then restart MultiTool."
  }
}
finally {
  Pop-Location
}
