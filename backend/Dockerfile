# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution file
COPY Stockr.sln ./

# Copy project files
COPY ["src/Stockr.Api/Stockr.Api.csproj", "src/Stockr.Api/"]
COPY ["src/Stockr.Application/Stockr.Application.csproj", "src/Stockr.Application/"]
COPY ["src/Stockr.Domain/Stockr.Domain.csproj", "src/Stockr.Domain/"]
COPY ["src/Stockr.Infrastructure/Stockr.Infrastructure.csproj", "src/Stockr.Infrastructure/"]
COPY ["tests/Stockr.Tests/Stockr.Tests.csproj", "tests/Stockr.Tests/"]

# Restore dependencies
RUN dotnet restore "Stockr.sln"

# Copy everything else
COPY . .

# Build and publish
WORKDIR "/src/src/Stockr.Api"
RUN dotnet build "Stockr.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Stockr.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Copy published app
COPY --from=publish /app/publish .

# Copy startup script
COPY start.sh /app/
RUN chmod +x /app/start.sh

# Expose port (Render will map PORT env var)
EXPOSE 8080

ENTRYPOINT ["/app/start.sh"]
