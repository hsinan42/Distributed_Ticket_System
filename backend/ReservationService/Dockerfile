FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["ReservationService.csproj", "./"]
RUN dotnet restore "ReservationService.csproj"

COPY . .
RUN dotnet publish "ReservationService.csproj" -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM build AS ef-tools
RUN dotnet tool install --global dotnet-ef --version 10.0.12 --source https://api.nuget.org/v3/index.json
ENV PATH="/root/.dotnet/tools:${PATH}"
WORKDIR /workspace
ENTRYPOINT ["dotnet-ef"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ReservationService.dll"]
