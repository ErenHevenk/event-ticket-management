# ---------------------------------------------------------------------------
# The API, built and published into a runtime-only image.
#
# Build context is the repository root, because Directory.Build.props and
# Directory.Packages.props sit there and decide the target framework and every
# package version. Building from src/ would restore against neither.
#
# Two stages: the SDK image compiles, the much smaller aspnet image runs. The
# SDK never reaches the final image, so the source and the compiler are not
# shipped with the thing that serves requests.
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore before copying the source. Only the files that decide *what* is
# restored are copied first, so editing a handler reuses the cached package
# layer instead of pulling every NuGet package again.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/EventTicket.Domain/EventTicket.Domain.csproj src/EventTicket.Domain/
COPY src/EventTicket.Application/EventTicket.Application.csproj src/EventTicket.Application/
COPY src/EventTicket.Infrastructure/EventTicket.Infrastructure.csproj src/EventTicket.Infrastructure/
COPY src/EventTicket.API/EventTicket.API.csproj src/EventTicket.API/
RUN dotnet restore src/EventTicket.API/EventTicket.API.csproj

COPY src/ src/
RUN dotnet publish src/EventTicket.API/EventTicket.API.csproj \
    --configuration Release \
    --no-restore \
    --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Npgsql probes for Kerberos support while opening a connection, and the runtime image does
# not ship it. The connection succeeds on password authentication either way, but the failed
# probe prints "Cannot load library libgssapi_krb5.so.2" as the first line of the log - which
# on a stack whose whole point is "clone it and it works" reads as a broken start. A few
# megabytes to have the log say nothing alarming is the right trade here.
USER root
RUN apt-get update \
    && apt-get install --yes --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app ./

# The .NET images ship a non-root account and expose its id as APP_UID. Running
# as root inside a container that only needs to read its own files buys nothing.
USER $APP_UID

# The default for the aspnet images since .NET 8. Compose maps it to 5080 on the
# host, so every URL in the README stays the same whichever way the API is run.
EXPOSE 8080

ENTRYPOINT ["dotnet", "EventTicket.API.dll"]
