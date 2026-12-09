# One Dockerfile for every Payani .NET service and tool.
# Build context: the backend/ folder. Pass the project path and its assembly name, for example:
#   docker build -f ../infra/docker/Service.Dockerfile \
#     --build-arg PROJECT=src/Services/Identity/Payani.Identity.Api/Payani.Identity.Api.csproj \
#     --build-arg ASSEMBLY=Payani.Identity.Api ../backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN test -n "$PROJECT" || (echo "Pass --build-arg PROJECT=<path to .csproj>" && exit 1)
RUN dotnet publish "$PROJECT" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG ASSEMBLY
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    TZ=Etc/UTC \
    APP_ASSEMBLY=${ASSEMBLY}.dll
COPY --from=build /app/publish .
# Writable data folder for the non-root user (Fleet keeps uploaded documents in /app/data/documents; mount a volume there).
RUN mkdir -p /app/data/documents && chown -R $APP_UID /app/data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["/bin/sh", "-c", "exec dotnet \"$APP_ASSEMBLY\""]
