FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update \
    && apt-get install -y --no-install-recommends wget \
    && rm -rf /var/lib/apt/lists/*
RUN groupadd --system appgroup && useradd --system --gid appgroup --create-home --home-dir /home/appuser appuser
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj src/Alarm112.AdminWeb/
COPY src/Alarm112.Contracts/Alarm112.Contracts.csproj src/Alarm112.Contracts/
COPY client-stride/Alarm112.Web/Alarm112.Web.csproj client-stride/Alarm112.Web/
RUN dotnet restore src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj
COPY src/ src/
COPY client-stride/Alarm112.Web/ client-stride/Alarm112.Web/
RUN dotnet publish src/Alarm112.AdminWeb/Alarm112.AdminWeb.csproj -c Release -o /app/out --no-restore
RUN dotnet publish client-stride/Alarm112.Web/Alarm112.Web.csproj -c Release -o /app/web-out --no-restore \
    && mkdir -p /app/out/wwwroot/game \
    && cp -a /app/web-out/wwwroot/. /app/out/wwwroot/game/

FROM base AS final
WORKDIR /app
COPY --from=build /app/out .
# Keep the controlled advertising configuration private to the server process;
# it is not copied into wwwroot or exposed as a static file.
COPY data/ /app/data/
# Ensure writable artifacts directory for DataProtection keys
RUN mkdir -p /app/artifacts && chown -R appuser:appgroup /app
# Run as non-root
USER appuser
ENTRYPOINT ["dotnet", "Alarm112.AdminWeb.dll"]
