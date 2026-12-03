# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore first so the layer is cached until the project file changes.
COPY AryPlus.sln ./
COPY AryPlus.Api/AryPlus.Api.csproj AryPlus.Api/
RUN dotnet restore AryPlus.Api/AryPlus.Api.csproj

COPY AryPlus.Api/ AryPlus.Api/
RUN dotnet publish AryPlus.Api/AryPlus.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
COPY --from=build /app/publish .
# Non-root user provided by the official .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "AryPlus.Api.dll"]
