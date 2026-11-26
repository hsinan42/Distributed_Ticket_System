# Build context is the backend/ folder, because every service uses the Shared project.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Shared/Shared.csproj Shared/
COPY ReservationService/ReservationService.csproj ReservationService/
RUN dotnet restore ReservationService/ReservationService.csproj

COPY Shared/ Shared/
COPY ReservationService/ ReservationService/
RUN dotnet publish ReservationService/ReservationService.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ReservationService.dll"]
