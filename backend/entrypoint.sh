#!/bin/sh
# Render sets PORT environment variable
# Default to 8080 if not set
PORT=${PORT:-8080}
export ASPNETCORE_URLS=http://0.0.0.0:${PORT}
exec dotnet Stockr.Api.dll

