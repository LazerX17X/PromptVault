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

# Run with the smaller ASP.NET Core 10 runtime image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Koyeb will route HTTP traffic to this container port.
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PromptVault.Api.dll"]
