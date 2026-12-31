# syntax=docker/dockerfile:1

# ---------- 1. Сборка ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Сначала только .csproj: пока они не менялись, restore берётся из кэша Docker
COPY Directory.Build.props ./
COPY src/StroyPro.Domain/StroyPro.Domain.csproj src/StroyPro.Domain/
COPY src/StroyPro.Application/StroyPro.Application.csproj src/StroyPro.Application/
COPY src/StroyPro.Infrastructure/StroyPro.Infrastructure.csproj src/StroyPro.Infrastructure/
COPY src/StroyPro.WebApi/StroyPro.WebApi.csproj src/StroyPro.WebApi/
RUN dotnet restore src/StroyPro.WebApi/StroyPro.WebApi.csproj

COPY src/ src/
RUN dotnet publish src/StroyPro.WebApi/StroyPro.WebApi.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- 2. Запуск ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "StroyPro.WebApi.dll"]
