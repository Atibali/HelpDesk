# Build from the repository root: docker build -f backend/src/HelpDesk.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY backend/src/HelpDesk.Domain/HelpDesk.Domain.csproj backend/src/HelpDesk.Domain/
COPY backend/src/HelpDesk.Application/HelpDesk.Application.csproj backend/src/HelpDesk.Application/
COPY backend/src/HelpDesk.Infrastructure/HelpDesk.Infrastructure.csproj backend/src/HelpDesk.Infrastructure/
COPY backend/src/HelpDesk.Api/HelpDesk.Api.csproj backend/src/HelpDesk.Api/
RUN dotnet restore backend/src/HelpDesk.Api/HelpDesk.Api.csproj

COPY backend/src/ backend/src/
RUN dotnet publish backend/src/HelpDesk.Api/HelpDesk.Api.csproj \
    --configuration Release --no-restore --output /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
USER root
RUN apt-get update \
    && apt-get install --no-install-recommends -y curl \
    && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /var/lib/helpdesk/keys /var/lib/helpdesk/attachments \
    && chown -R $APP_UID:$APP_UID /var/lib/helpdesk
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
COPY --from=build /out .
USER $APP_UID
ENTRYPOINT ["dotnet", "HelpDesk.Api.dll"]
