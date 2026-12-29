param(
    [string]$WebsiteRepository = (Join-Path $PSScriptRoot '..\..\..\killer-tools-site')
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$site = (Resolve-Path $WebsiteRepository).Path
if (-not (Test-Path -LiteralPath (Join-Path $site 'node_modules') -PathType Container)) {
    throw "The KillerTools website dependencies are not installed: $site"
}

Push-Location $root
try {
    dotnet build KillerTools.slnx
    if ($LASTEXITCODE -ne 0) { throw 'KillerTools build failed.' }

    dotnet run --project tests\KillerTools.Engine.Checks\KillerTools.Engine.Checks.csproj --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Native engine checks failed.' }

    dotnet run --project tests\KillerTools.Qr.Checks\KillerTools.Qr.Checks.csproj --no-build
    if ($LASTEXITCODE -ne 0) { throw 'QR reader checks failed.' }

    Push-Location $site
    try {
        pnpm -C mcp build:local
        if ($LASTEXITCODE -ne 0) { throw 'JavaScript parity oracle build failed.' }
    }
    finally {
        Pop-Location
    }

    # Node 24 or later runs these two itself.
    node scripts\Sync-SiteCatalogs.mts $site --check
    if ($LASTEXITCODE -ne 0) { throw 'Engine catalogs differ from the KillerTools website.' }

    node scripts\Test-JavaScriptParity.mjs $site
    if ($LASTEXITCODE -ne 0) { throw 'JavaScript parity checks failed.' }

    node scripts\Test-MigrationInventory.mjs $site
    if ($LASTEXITCODE -ne 0) { throw 'Migration inventory check failed.' }
}
finally {
    Pop-Location
}
