[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*Service$')]
    [string]$Name,

    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*$')]
    [string]$ConnectionStringName,

    [ValidateRange(0, 65535)]
    [int]$HttpPort = 0
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = $PSScriptRoot
$backendRoot = Join-Path $repoRoot 'backend'
$solutionPath = Join-Path $backendRoot 'DistributedTicketSystem.sln'
$serviceRoot = Join-Path $backendRoot $Name

if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
    throw "Solution bulunamadı: $solutionPath"
}
if (Test-Path -LiteralPath $serviceRoot) {
    throw "Hedef klasör zaten var; mevcut dosyalara dokunulmadı: $serviceRoot"
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet CLI bulunamadı.'
}
if ($HttpPort -ne 0 -and $HttpPort -lt 1024) {
    throw 'HTTP portu 1024-65535 aralığında olmalı; otomatik seçim için 0 kullanın.'
}

$baseName = $Name.Substring(0, $Name.Length - 'Service'.Length)
if (-not $ConnectionStringName) {
    $ConnectionStringName = "${baseName}Db"
}
$dbContextName = "${baseName}DbContext"

if ($HttpPort -eq 0) {
    $usedPorts = [System.Collections.Generic.HashSet[int]]::new()
    Get-ChildItem -LiteralPath $backendRoot -Filter launchSettings.json -Recurse -File | ForEach-Object {
        $settings = Get-Content -LiteralPath $_.FullName -Raw
        foreach ($match in [regex]::Matches($settings, 'http://localhost:(\d+)')) {
            [void]$usedPorts.Add([int]$match.Groups[1].Value)
        }
    }
    $HttpPort = 5100
    while ($usedPorts.Contains($HttpPort) -and $HttpPort -le 5999) {
        $HttpPort++
    }
    if ($HttpPort -gt 5999) {
        throw '5100-5999 aralığında boş bir launchSettings portu bulunamadı. -HttpPort belirtin.'
    }
}

$userSecretsId = [guid]::NewGuid().ToString()
$folders = @(
    'Domain/Entities', 'Domain/ValueObjects', 'Domain/Enums', 'Domain/Exceptions',
    'Domain/Events', 'Domain/Interfaces',
    'Business/Abstractions', 'Business/DTOs', 'Business/Features',
    'Business/Services', 'Business/Validators', 'Business/Mappings', 'Business/Exceptions',
    'Infrastructure/Persistence/Configurations', 'Infrastructure/Persistence/Migrations',
    'Infrastructure/Repositories', 'Infrastructure/Messaging', 'Infrastructure/ExternalServices',
    'Infrastructure/Configuration', 'Infrastructure/Security',
    'Api/Controllers', 'Api/Endpoints', 'Api/Middleware', 'Api/Filters', 'Api/Contracts',
    'Properties'
)

$files = [ordered]@{
    '__SERVICE__.csproj' = @'
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UserSecretsId>__USER_SECRETS_ID__</UserSecretsId>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.12" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.3" />
    <PackageReference Include="Swashbuckle.AspNetCore" Version="10.2.3" />
  </ItemGroup>
</Project>
'@
    'Program.cs' = @'
using __SERVICE__.Api.Middleware;
using __SERVICE__.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
'@
    'Domain/Entities/BaseEntity.cs' = @'
namespace __SERVICE__.Domain.Entities;

public abstract class BaseEntity
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public bool IsDeleted { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; private set; }

    public void MarkAsDeleted() => IsDeleted = true;
    public void CreateTimestamp() => CreatedAt = DateTimeOffset.UtcNow;
    public void UpdateTimestamp() => UpdatedAt = DateTimeOffset.UtcNow;
}
'@
    'Business/Abstractions/IRepository.cs' = @'
using System.Linq.Expressions;
using __SERVICE__.Domain.Entities;

namespace __SERVICE__.Business.Abstractions;

public interface IRepository<TEntity> where TEntity : BaseEntity
{
    Task<TEntity?> GetByIdAsync(
        Guid id,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> GetAllAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    IQueryable<TEntity> Query(bool asNoTracking = true);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    void Update(TEntity entity);
    void Delete(TEntity entity);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
'@
    'Infrastructure/Persistence/__DB_CONTEXT__.cs' = @'
using Microsoft.EntityFrameworkCore;

namespace __SERVICE__.Infrastructure.Persistence;

public sealed class __DB_CONTEXT__(DbContextOptions<__DB_CONTEXT__> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(__DB_CONTEXT__).Assembly);
    }
}
'@
    'Infrastructure/Repositories/Repository.cs' = @'
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using __SERVICE__.Business.Abstractions;
using __SERVICE__.Domain.Entities;
using __SERVICE__.Infrastructure.Persistence;

namespace __SERVICE__.Infrastructure.Repositories;

public class Repository<TEntity>(__DB_CONTEXT__ context) : IRepository<TEntity>
    where TEntity : BaseEntity
{
    protected readonly __DB_CONTEXT__ Context = context;
    protected readonly DbSet<TEntity> DbSet = context.Set<TEntity>();

    public Task<TEntity?> GetByIdAsync(
        Guid id,
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        var query = Query();
        if (predicate is not null)
        {
            query = query.Where(predicate);
        }
        return query.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<TEntity>> GetAllAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        var query = Query();
        if (predicate is not null)
        {
            query = query.Where(predicate);
        }
        return await query.ToListAsync(cancellationToken);
    }

    public IQueryable<TEntity> Query(bool asNoTracking = true)
    {
        var query = DbSet.Where(entity => !entity.IsDeleted);
        return asNoTracking ? query.AsNoTracking() : query;
    }

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        entity.CreateTimestamp();
        await DbSet.AddAsync(entity, cancellationToken);
    }

    public void Update(TEntity entity)
    {
        entity.UpdateTimestamp();
        DbSet.Update(entity);
    }

    public void Delete(TEntity entity)
    {
        entity.MarkAsDeleted();
        entity.UpdateTimestamp();
        DbSet.Update(entity);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Context.SaveChangesAsync(cancellationToken);
}
'@
    'Infrastructure/DependencyInjection.cs' = @'
using Microsoft.EntityFrameworkCore;
using __SERVICE__.Business.Abstractions;
using __SERVICE__.Infrastructure.Persistence;
using __SERVICE__.Infrastructure.Repositories;

namespace __SERVICE__.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("__CONNECTION_STRING__")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:__CONNECTION_STRING__ ayarı eksik.");

        services.AddDbContext<__DB_CONTEXT__>(options => options.UseNpgsql(connectionString));
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        return services;
    }
}
'@
    'Business/Exceptions/BaseException.cs' = @'
namespace __SERVICE__.Business.Exceptions;

public abstract class BaseException(string message) : Exception(message) { }

public sealed class NotFoundException(string message) : BaseException(message) { }
public sealed class ConflictException(string message) : BaseException(message) { }
public sealed class BusinessValidationException(string message) : BaseException(message) { }
'@
    'Api/Middleware/ExceptionHandlingMiddleware.cs' = @'
using Microsoft.AspNetCore.Mvc;
using __SERVICE__.Business.Exceptions;

namespace __SERVICE__.Api.Middleware;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // İstemci bağlantıyı kapattı; artık yanıt yazılamaz.
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (statusCode, title) = exception switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, "Kaynak bulunamadı"),
                ConflictException => (StatusCodes.Status409Conflict, "İşlem çakışması"),
                BusinessValidationException => (StatusCodes.Status422UnprocessableEntity, "İş kuralı sağlanmadı"),
                _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası")
            };

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Beklenmeyen hata. TraceId: {TraceId}", context.TraceIdentifier);
            }

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = statusCode == StatusCodes.Status500InternalServerError
                    ? "Beklenmeyen bir hata oluştu."
                    : exception.Message,
                Instance = context.Request.Path.Value
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            await Results.Problem(problem).ExecuteAsync(context);
        }
    }
}
'@
    'Dockerfile' = @'
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["__SERVICE__.csproj", "./"]
RUN dotnet restore "__SERVICE__.csproj"
COPY . .
RUN dotnet publish "__SERVICE__.csproj" -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "__SERVICE__.dll"]
'@
    '.dockerignore' = @'
bin/
obj/
.git/
*.user
'@
    'appsettings.json' = @'
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
'@
    'appsettings.Development.json' = @'
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
'@
    'Properties/launchSettings.json' = @'
{
  "$schema": "https://json.schemastore.org/launchsettings.json",
  "profiles": {
    "http": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": false,
      "applicationUrl": "http://localhost:__HTTP_PORT__",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
'@
}

New-Item -ItemType Directory -Path $serviceRoot -ErrorAction Stop | Out-Null
foreach ($folder in $folders) {
    $path = Join-Path $serviceRoot $folder
    New-Item -ItemType Directory -Path $path -Force | Out-Null
}

$encoding = [System.Text.UTF8Encoding]::new($false)
foreach ($entry in $files.GetEnumerator()) {
    $relativePath = $entry.Key.Replace('__SERVICE__', $Name).Replace('__DB_CONTEXT__', $dbContextName)
    $content = $entry.Value.Replace('__SERVICE__', $Name).
        Replace('__DB_CONTEXT__', $dbContextName).
        Replace('__CONNECTION_STRING__', $ConnectionStringName).
        Replace('__USER_SECRETS_ID__', $userSecretsId).
        Replace('__HTTP_PORT__', [string]$HttpPort)
    $path = Join-Path $serviceRoot $relativePath
    [System.IO.File]::WriteAllText($path, $content.TrimStart("`r", "`n") + "`n", $encoding)
}

foreach ($folder in $folders) {
    $path = Join-Path $serviceRoot $folder
    if (-not (Get-ChildItem -LiteralPath $path -Force | Select-Object -First 1)) {
        [System.IO.File]::WriteAllText((Join-Path $path '.gitkeep'), '', $encoding)
    }
}

& dotnet sln $solutionPath add (Join-Path $serviceRoot "$Name.csproj")
if ($LASTEXITCODE -ne 0) {
    throw "Servis dosyaları oluşturuldu ancak solution'a eklenemedi: $serviceRoot"
}

Write-Host "Servis oluşturuldu: $serviceRoot"
Write-Host "Yerel HTTP portu: $HttpPort"
Write-Host "Gerekli bağlantı ayarı: ConnectionStrings:$ConnectionStringName"
Write-Host "Sonraki adım: bağlantı ayarını user-secrets veya environment variable ile ekleyip dotnet build $solutionPath çalıştırın."
