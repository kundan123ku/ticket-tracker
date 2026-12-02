FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, so this layer is cached until the project file changes.
COPY TicketTracker.Api/TicketTracker.Api.csproj TicketTracker.Api/
RUN dotnet restore TicketTracker.Api/TicketTracker.Api.csproj

COPY TicketTracker.Api/ TicketTracker.Api/
RUN dotnet publish TicketTracker.Api/TicketTracker.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8000
EXPOSE 8000

# The aspnet image has a non-root user; run as it.
USER $APP_UID
ENTRYPOINT ["dotnet", "TicketTracker.Api.dll"]
