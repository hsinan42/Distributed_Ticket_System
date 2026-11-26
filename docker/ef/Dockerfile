# SDK image with the EF Core command line tool, used by Migrate.ps1.
FROM mcr.microsoft.com/dotnet/sdk:10.0
RUN dotnet tool install --global dotnet-ef --version 10.0.12 --source https://api.nuget.org/v3/index.json
ENV PATH="/root/.dotnet/tools:${PATH}"
WORKDIR /workspace
