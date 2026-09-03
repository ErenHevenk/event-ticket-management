# Builds the API for local Docker Compose. The default dev workflow still uses
# `dotnet run` on the host; this image is for `docker compose --profile api up`.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props EventTicket.sln ./
COPY src/EventTicket.Domain/EventTicket.Domain.csproj src/EventTicket.Domain/
COPY src/EventTicket.Application/EventTicket.Application.csproj src/EventTicket.Application/
COPY src/EventTicket.Infrastructure/EventTicket.Infrastructure.csproj src/EventTicket.Infrastructure/
COPY src/EventTicket.API/EventTicket.API.csproj src/EventTicket.API/

RUN dotnet restore src/EventTicket.API/EventTicket.API.csproj

COPY src/ src/
RUN dotnet publish src/EventTicket.API/EventTicket.API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5080
ENV ASPNETCORE_URLS=http://+:5080
ENTRYPOINT ["dotnet", "EventTicket.API.dll"]
