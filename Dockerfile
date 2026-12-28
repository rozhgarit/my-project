FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY StrikeBowling.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends libsqlite3-0 gosu \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /app/data && chown -R app:app /app \
    && printf '#!/bin/sh\nset -e\nDB_DIR="$(dirname "${BOWLING_DB_PATH:-/app/data/bowling.db}")"\nif [ "$(id -u)" = "0" ]; then\n  mkdir -p "$DB_DIR"\n  chown -R app:app "$DB_DIR"\n  exec gosu app dotnet StrikeBowling.dll\nfi\nexec dotnet StrikeBowling.dll\n' > /usr/local/bin/docker-entrypoint.sh \
    && chmod +x /usr/local/bin/docker-entrypoint.sh
ENV PORT=8080
ENV BOWLING_DB_PATH=/app/data/bowling.db
EXPOSE 8080
ENTRYPOINT ["/usr/local/bin/docker-entrypoint.sh"]
