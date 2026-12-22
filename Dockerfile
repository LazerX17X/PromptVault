# Build with the .NET 10 SDK.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PromptVault.Api/PromptVault.Api.csproj PromptVault.Api/
RUN dotnet restore PromptVault.Api/PromptVault.Api.csproj

COPY . .
RUN dotnet publish PromptVault.Api/PromptVault.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

# Run with the ASP.NET Core 10 runtime.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Render provides PORT (10000 by default); local Docker uses 8080 via compose.
ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=10000
EXPOSE 10000

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PromptVault.Api.dll"]
