#!/bin/sh
# Use PORT from environment variable or default to 8080
PORT=${PORT:-8080}
export ASPNETCORE_URLS=http://0.0.0.0:${PORT}
exec dotnet Stockr.Api.dll


