# syntax=docker/dockerfile:1

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS source
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/DayWell.Planning/DayWell.Planning.csproj src/DayWell.Planning/
COPY src/DayWell.Core/DayWell.Core.csproj src/DayWell.Core/

# The calendar as WebAssembly, for the apps that work without a connection.
FROM source AS engine
COPY src/DayWell.Device/DayWell.Device.csproj src/DayWell.Device/
RUN dotnet restore src/DayWell.Device
COPY src/ src/
RUN dotnet publish src/DayWell.Device --no-restore -o /engine

FROM --platform=$BUILDPLATFORM node:24-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
COPY --from=engine /engine engine
RUN npm run build

FROM source AS api
ARG TARGETARCH
COPY src/DayWell.Api/DayWell.Api.csproj src/DayWell.Api/
RUN dotnet restore src/DayWell.Api -a $TARGETARCH -p:PublishReadyToRun=true
COPY src/ src/
# The API serves the web app too, so there is one address for both.
COPY --from=web /web/dist src/DayWell.Api/wwwroot
# ReadyToRun compiles ahead of time. On a small server that saves most of the start-up time.
RUN dotnet publish src/DayWell.Api -a $TARGETARCH -p:PublishReadyToRun=true --no-restore -o /app

# No shell and no package manager, and it does not run as root. "extra" has time zones and languages.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=api /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "DayWell.Api.dll"]
