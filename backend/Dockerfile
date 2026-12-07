FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props global.json MafAgentOrchestrator.slnx ./
COPY backend/src/MafOrchestrator.Core/MafOrchestrator.Core.csproj backend/src/MafOrchestrator.Core/
COPY backend/src/MafOrchestrator.Server/MafOrchestrator.Server.csproj backend/src/MafOrchestrator.Server/
RUN dotnet restore backend/src/MafOrchestrator.Server/MafOrchestrator.Server.csproj

COPY backend/src/ backend/src/
RUN dotnet publish backend/src/MafOrchestrator.Server/MafOrchestrator.Server.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "MafOrchestrator.Server.dll"]
