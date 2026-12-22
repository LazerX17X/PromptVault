FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY PromptVault.Api/PromptVault.Api.csproj PromptVault.Api/
RUN dotnet restore PromptVault.Api/PromptVault.Api.csproj
COPY . .
RUN dotnet publish PromptVault.Api/PromptVault.Api.csproj -c Release -o /app/publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet","PromptVault.Api.dll"]