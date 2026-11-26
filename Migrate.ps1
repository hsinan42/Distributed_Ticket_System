<#
.SYNOPSIS
Docker üzerinden servislerin migration işlemlerini çalıştırır.
.EXAMPLE
.\Migrate.ps1 Event Add AddEventDescription
.EXAMPLE
.\Migrate.ps1 Reservation Update
.EXAMPLE
.\Migrate.ps1 Order List
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('Identity', 'Event', 'Reservation', 'Order', 'Payment')]
    [string]$Service,

    [Parameter(Mandatory = $true, Position = 1)]
    [ValidateSet('Add', 'Update', 'List')]
    [string]$Action,

    [Parameter(Position = 2)]
    # Büyük/küçük harfe duyarlı eşleştirme: Türkçe Windows'ta duyarsız [A-Z] "I" harfini kabul etmez.
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]*$', Options = 'None')]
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

# ValidateSet büyük/küçük harf duyarsızdır; klasör adı için standart yazıma çevir.
$serviceName = @('Identity', 'Event', 'Reservation', 'Order', 'Payment') | Where-Object { $_ -ieq $Service }
$database = $serviceName.ToLowerInvariant() + '-db'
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

function Invoke-Docker([string[]]$Arguments) {
    & $DockerCommand @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Migration işlemi başarısız oldu (Docker exit code: $LASTEXITCODE)."
    }
}

Push-Location $PSScriptRoot
try {
    Invoke-Docker @('compose', '--file', $composePath, 'up', '-d', '--wait', $database)

    # --build eksik imajı oluşturur; sonraki çağrılarda Docker build cache kullanılır.
    Invoke-Docker @(
        'compose', '--file', $composePath, '--profile', 'tools',
        'run', '--rm', '--build', '--no-deps', 'ef-tools', '/bin/sh', '-c', $shellCommand
    )

    if ($Action -eq 'Add') {
        Write-Host "Migration oluşturuldu. Up/Down kodunu inceleyip .\Migrate.ps1 $serviceName Update çalıştırın."
    }
}
finally {
    Pop-Location
}
