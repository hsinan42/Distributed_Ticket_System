<#
.SYNOPSIS
Docker üzerinden Event ve Reservation migration işlemlerini çalıştırır.
.EXAMPLE
.\Migrate.ps1 Event Add AddEventDescription
.EXAMPLE
.\Migrate.ps1 Reservation Update
.EXAMPLE
.\Migrate.ps1 Event List
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('Event', 'Reservation')]
    [string]$Service,

    [Parameter(Mandatory = $true, Position = 1)]
    [ValidateSet('Add', 'Update', 'List')]
    [string]$Action,

    [Parameter(Position = 2)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]*$')]
    [string]$Name,

    [string]$DockerCommand = 'docker'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Action -eq 'Add' -and [string]::IsNullOrWhiteSpace($Name)) {
    throw 'Add için migration adı gerekli. Örnek: .\Migrate.ps1 Event Add AddEventDescription'
}
if ($Action -ne 'Add' -and $PSBoundParameters.ContainsKey('Name')) {
    throw 'Migration adı yalnızca Add işleminde kullanılabilir.'
}

$serviceName = if ($Service -eq 'Event') { 'Event' } else { 'Reservation' }
$efService = $serviceName.ToLowerInvariant() + '-ef'
$project = "backend/${serviceName}Service/${serviceName}Service.csproj"
$context = "${serviceName}DbContext"
$composePath = Join-Path $PSScriptRoot 'compose.yaml'

foreach ($file in @($composePath, (Join-Path $PSScriptRoot $project))) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Dosya bulunamadı: $file"
    }
}

# Shell'e eklenen değerler sabit servis eşlemesinden veya doğrulanmış addan gelir.
$efCommand = switch ($Action) {
    'Add' { "migrations add $Name" }
    'Update' { 'database update' }
    'List' { 'migrations list' }
}
$shellCommand = "dotnet restore $project --force && dotnet-ef $efCommand --project $project --startup-project $project --context $context"
if ($Action -eq 'Add') {
    $shellCommand += ' --output-dir Infrastructure/Persistence/Migrations'
}

if (-not $PSCmdlet.ShouldProcess("$serviceName / $context", "$Action migration işlemi (Docker)")) {
    return
}
if (-not (Get-Command $DockerCommand -ErrorAction SilentlyContinue)) {
    throw 'Docker CLI bulunamadı. Docker Desktop kurulumunu/PATH ayarını kontrol edin veya -DockerCommand ile tam yolu belirtin.'
}

Push-Location $PSScriptRoot
try {
    # --build eksik imajı oluşturur; sonraki çağrılarda Docker build cache kullanılır.
    # Compose depends_on üzerinden ilgili veritabanını da başlatır.
    $dockerArguments = @(
        'compose', '--file', $composePath, '--profile', 'tools',
        'run', '--rm', '--build', '--entrypoint', '/bin/sh',
        $efService, '-c', $shellCommand
    )
    & $DockerCommand @dockerArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Migration işlemi başarısız oldu (Docker exit code: $LASTEXITCODE)."
    }

    if ($Action -eq 'Add') {
        Write-Host "Migration oluşturuldu. Up/Down kodunu inceleyip .\Migrate.ps1 $serviceName Update çalıştırın."
    }
}
finally {
    Pop-Location
}
