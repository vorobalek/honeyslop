FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS base
ARG COMMIT
ENV ASPNETCORE_HTTP_PORTS= HONEYSLOP_COMMIT=$COMMIT
WORKDIR /app

FROM node:24-alpine AS web
WORKDIR /repo/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
ARG COMMIT
RUN HONEYSLOP_COMMIT=$COMMIT npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
WORKDIR /src
COPY . .
RUN dotnet restore "Honeyslop.sln"

FROM restore AS build
RUN dotnet build "Honeyslop.sln" -c Release --no-restore

FROM build AS tested
RUN dotnet test "Honeyslop.sln" -c Release --no-build --filter "TestCategory!=Integration"

FROM tested AS publish
COPY --from=web /repo/src/Honeyslop.Admin/wwwroot src/Honeyslop.Admin/wwwroot
RUN dotnet publish "src/Honeyslop.Migrator/Honeyslop.Migrator.csproj" -c Release -o /app/migrator /p:UseAppHost=false --no-build
RUN dotnet publish "src/Honeyslop.Trap/Honeyslop.Trap.csproj" -c Release -o /app/trap /p:UseAppHost=false --no-build
RUN dotnet publish "src/Honeyslop.Admin/Honeyslop.Admin.csproj" -c Release -o /app/admin /p:UseAppHost=false --no-build
RUN dotnet publish "src/Honeyslop.Worker/Honeyslop.Worker.csproj" -c Release -o /app/worker /p:UseAppHost=false --no-build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS geoip
ARG USER_AGENT="Honeyslop (+https://github.com/vorobalek/honeyslop)"
WORKDIR /geoip
RUN for month in "$(date -u +%Y-%m)" "$(date -u -d "$(date -u +%Y-%m-01) -1 month" +%Y-%m)"; do \
        curl -fsSL -A "$USER_AGENT" "https://download.db-ip.com/free/dbip-country-lite-$month.mmdb.gz" -o country.mmdb.gz && break; \
    done && \
    gunzip country.mmdb.gz && \
    printf '%s\n' \
        "country.mmdb is the DB-IP IP to Country Lite database by DB-IP (https://db-ip.com)," \
        "licensed under Creative Commons Attribution 4.0 International (https://creativecommons.org/licenses/by/4.0/)." \
        "It is redistributed here unmodified; only decompressed." > NOTICE

FROM alpine:3.22 AS noise
WORKDIR /noise
RUN dd if=/dev/zero bs=1M count=10240 | gzip > noise1 && \
    dd if=/dev/zero bs=1M count=20480 | gzip > noise2 && \
    dd if=/dev/zero bs=1M count=40960 | gzip > noise3
CMD ["sh", "-c", "cp -n /noise/noise* /out/"]

### migrator
FROM base AS migrator
WORKDIR /app
COPY --from=publish /app/migrator .
ENTRYPOINT ["dotnet", "Honeyslop.Migrator.dll"]

### trap
FROM base AS trap
WORKDIR /app
COPY --from=publish /app/trap .
COPY --from=noise /noise /app/noise
ENTRYPOINT ["dotnet", "Honeyslop.Trap.dll"]

### admin
FROM base AS admin
WORKDIR /app
COPY --from=publish /app/admin .
COPY --from=geoip /geoip/country.mmdb /geoip/NOTICE /app/geoip/
ENTRYPOINT ["dotnet", "Honeyslop.Admin.dll"]

### worker
FROM base AS worker
WORKDIR /app
COPY --from=publish /app/worker .
ENTRYPOINT ["dotnet", "Honeyslop.Worker.dll"]
