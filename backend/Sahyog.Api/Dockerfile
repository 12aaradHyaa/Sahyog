# Docker image for the Sahyog ASP.NET Core API.
# Two stages: build with the .NET SDK, then run with the smaller ASP.NET runtime image.

# ---- Stage 1: build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore packages first so Docker can cache this layer when only code changes.
COPY Sahyog.Api.csproj ./
RUN dotnet restore Sahyog.Api.csproj

COPY . ./
RUN dotnet publish Sahyog.Api.csproj -c Release -o /app/publish --no-restore

# ---- Stage 2: run ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

# The API listens on port 8080 inside the container (the .NET default for containers).
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Run as the non-root user that ships with the .NET images.
USER $APP_UID

ENTRYPOINT ["dotnet", "Sahyog.Api.dll"]
