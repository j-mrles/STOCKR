# Use the official .NET SDK image for building
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ["src/Stockr.Api/Stockr.Api.csproj", "src/Stockr.Api/"]
COPY ["src/Stockr.Application/Stockr.Application.csproj", "src/Stockr.Application/"]
COPY ["src/Stockr.Domain/Stockr.Domain.csproj", "src/Stockr.Domain/"]
COPY ["src/Stockr.Infrastructure/Stockr.Infrastructure.csproj", "src/Stockr.Infrastructure/"]

# Restore dependencies
RUN dotnet restore "src/Stockr.Api/Stockr.Api.csproj"

# Copy everything else and build
COPY . .
WORKDIR "/src/src/Stockr.Api"
RUN dotnet build "Stockr.Api.csproj" -c Release -o /app/build

# Publish
FROM build AS publish
RUN dotnet publish "Stockr.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# Copy published app
COPY --from=publish /app/publish .

# Expose port - Render will map PORT env var to this
EXPOSE 8080

# Set URL to listen on all interfaces - Render sets PORT env var
ENV ASPNETCORE_URLS=http://0.0.0.0:8080

ENTRYPOINT ["dotnet", "Stockr.Api.dll"]

