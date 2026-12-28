#!/usr/bin/env sh
set -eu

export ASPNETCORE_URLS="${ASPNETCORE_URLS:-http://0.0.0.0:5055}"
exec dotnet run --urls "$ASPNETCORE_URLS"
