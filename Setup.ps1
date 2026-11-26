<#
.SYNOPSIS
Creates or completes the local .env file with random secrets. Existing values are never changed.
.EXAMPLE
.\Setup.ps1
.EXAMPLE
.\Setup.ps1 -GatewayPort 8090 -PgAdminPort 5051
#>
[CmdletBinding()]
param(
    [ValidateRange(1, 65535)]
    [int]$GatewayPort,

    [ValidateRange(1, 65535)]
    [int]$PgAdminPort
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$envPath = Join-Path $PSScriptRoot '.env'
$examplePath = Join-Path $PSScriptRoot '.env.example'

function New-Secret([int]$Length) {
    $alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Length
    $generator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($bytes) } finally { $generator.Dispose() }
    -join ($bytes | ForEach-Object { $alphabet[$_ % $alphabet.Length] })
}

if (Test-Path -LiteralPath $envPath) {
    $lines = @(Get-Content -LiteralPath $envPath -Encoding UTF8)
}
else {
    $lines = @(Get-Content -LiteralPath $examplePath -Encoding UTF8)
}

$wanted = [ordered]@{
    IDENTITY_DB_PASSWORD     = { New-Secret 24 }
    EVENT_DB_PASSWORD        = { New-Secret 24 }
    RESERVATION_DB_PASSWORD  = { New-Secret 24 }
    ORDER_DB_PASSWORD        = { New-Secret 24 }
    PAYMENT_DB_PASSWORD      = { New-Secret 24 }
    RABBITMQ_PASSWORD        = { New-Secret 24 }
    JWT_SIGNING_KEY          = { New-Secret 64 }
    ADMIN_EMAIL              = { 'admin@example.com' }
    ADMIN_PASSWORD           = { New-Secret 16 }
    PGADMIN_DEFAULT_EMAIL    = { 'admin@example.com' }
    PGADMIN_DEFAULT_PASSWORD = { New-Secret 16 }
}
if ($PSBoundParameters.ContainsKey('GatewayPort')) { $wanted['GATEWAY_PORT'] = { "$GatewayPort" } }
if ($PSBoundParameters.ContainsKey('PgAdminPort')) { $wanted['PGADMIN_PORT'] = { "$PgAdminPort" } }

$added = @()
foreach ($key in $wanted.Keys) {
    $index = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match "^\s*$key\s*=") { $index = $i }
    }

    if ($index -ge 0) {
        if ($lines[$index] -match "^\s*$key\s*=\s*\S") { continue }
        $lines[$index] = "$key=$(& $wanted[$key])"
    }
    else {
        $lines += "$key=$(& $wanted[$key])"
    }
    $added += $key
}

# Docker Compose expects UTF-8 without a byte order mark.
[System.IO.File]::WriteAllLines($envPath, [string[]]$lines, (New-Object System.Text.UTF8Encoding $false))

if ($added.Count) {
    Write-Host "Added to .env: $($added -join ', ')"
}
else {
    Write-Host '.env already has every required value.'
}
Write-Host 'Next: docker compose up --build -d'
Write-Host 'The administrator login is ADMIN_EMAIL / ADMIN_PASSWORD in .env.'
