# syntax=docker/dockerfile:1

# --- Build ---
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY global.json ./
COPY StallToChain/StallToChain.csproj StallToChain/
RUN dotnet restore StallToChain/StallToChain.csproj

COPY StallToChain/ StallToChain/
RUN dotnet publish StallToChain/StallToChain.csproj -c Release -o /app/publish /p:UseAppHost=false

# --- Runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

# Render задаёт PORT; локально контейнер слушает 8080
CMD ["sh", "-c", "exec dotnet StallToChain.dll --urls http://0.0.0.0:${PORT:-8080}"]
