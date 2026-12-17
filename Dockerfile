# syntax=docker/dockerfile:1
# One Dockerfile for every service (no copy-paste). The service is chosen with: --build-arg SERVICE=Carts|Products|Orders

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG SERVICE
WORKDIR /src
COPY . .
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages,sharing=locked \
    dotnet publish "src/Services/${SERVICE}/${SERVICE}.Api/${SERVICE}.Api.csproj" \
        --configuration Release --output /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG SERVICE
ENV SERVICE_ASSEMBLY=${SERVICE}.Api.dll \
    ASPNETCORE_HTTP_PORTS=8080
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet \"$SERVICE_ASSEMBLY\""]
