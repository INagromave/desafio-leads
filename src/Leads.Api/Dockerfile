# Build context: repository root (see docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the layer is cached until a dependency changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Leads.Domain/Leads.Domain.csproj src/Leads.Domain/
COPY src/Leads.Application/Leads.Application.csproj src/Leads.Application/
COPY src/Leads.Infrastructure/Leads.Infrastructure.csproj src/Leads.Infrastructure/
COPY src/Leads.Api/Leads.Api.csproj src/Leads.Api/
RUN dotnet restore src/Leads.Api/Leads.Api.csproj

COPY src/ src/
RUN dotnet publish src/Leads.Api/Leads.Api.csproj --configuration Release --output /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# The fake e-mail sender writes here; owned by the non-root user the app runs as.
RUN mkdir -p /app/emails && chown "$APP_UID" /app/emails

COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Leads.Api.dll"]
