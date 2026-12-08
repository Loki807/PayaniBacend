# Build context: the backend/ folder.  docker build -f ../infra/docker/ApiGateway.Dockerfile ../backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BuildingBlocks/Payani.BuildingBlocks.Domain/Payani.BuildingBlocks.Domain.csproj src/BuildingBlocks/Payani.BuildingBlocks.Domain/
COPY src/BuildingBlocks/Payani.BuildingBlocks.Contracts/Payani.BuildingBlocks.Contracts.csproj src/BuildingBlocks/Payani.BuildingBlocks.Contracts/
COPY src/BuildingBlocks/Payani.BuildingBlocks.Application/Payani.BuildingBlocks.Application.csproj src/BuildingBlocks/Payani.BuildingBlocks.Application/
COPY src/BuildingBlocks/Payani.ServiceDefaults/Payani.ServiceDefaults.csproj src/BuildingBlocks/Payani.ServiceDefaults/
COPY src/ApiGateway/Payani.ApiGateway/Payani.ApiGateway.csproj src/ApiGateway/Payani.ApiGateway/
RUN dotnet restore src/ApiGateway/Payani.ApiGateway/Payani.ApiGateway.csproj

COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/ApiGateway/ src/ApiGateway/
RUN dotnet publish src/ApiGateway/Payani.ApiGateway/Payani.ApiGateway.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TZ=Etc/UTC
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Payani.ApiGateway.dll"]
