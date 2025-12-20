# 🗄️ PostgreSQL Database Setup Guide

This guide will help you set up a free PostgreSQL database for the STOCKR project.

## 🚀 Quick Start Options

### Option 1: Free Cloud Database (Recommended for Quick Start)

#### Neon (Serverless PostgreSQL) - **Recommended**
1. Sign up at https://neon.tech (free tier: 0.5 GB storage)
2. Create a new project
3. Copy your connection string (it looks like: `postgresql://user:password@host/database`)
4. Update `appsettings.json` or `appsettings.Development.json`:
   ```json
   "ConnectionStrings": {
     "DefaultConnection": "YOUR_NEON_CONNECTION_STRING_HERE"
   }
   ```

#### Supabase (Free PostgreSQL)
1. Sign up at https://supabase.com (free tier: 500 MB storage)
2. Create a new project
3. Go to Settings → Database
4. Copy the connection string (Connection Pooling)
5. Update `appsettings.json` or `appsettings.Development.json`

#### Railway (Free Tier)
1. Sign up at https://railway.app
2. Create a new PostgreSQL service
3. Copy the connection string from the service variables
4. Update your `appsettings.json`

### Option 2: Local PostgreSQL

#### macOS (using Homebrew)
```bash
# Install PostgreSQL
brew install postgresql@15

# Start PostgreSQL service
brew services start postgresql@15

# Create database and user
psql postgres
CREATE DATABASE stockr;
CREATE USER postgres WITH PASSWORD 'postgres';
GRANT ALL PRIVILEGES ON DATABASE stockr TO postgres;
\q
```

#### Linux (Ubuntu/Debian)
```bash
# Install PostgreSQL
sudo apt update
sudo apt install postgresql postgresql-contrib

# Start PostgreSQL service
sudo systemctl start postgresql
sudo systemctl enable postgresql

# Create database and user
sudo -u postgres psql
CREATE DATABASE stockr;
CREATE USER postgres WITH PASSWORD 'postgres';
GRANT ALL PRIVILEGES ON DATABASE stockr TO postgres;
\q
```

#### Windows
1. Download PostgreSQL from https://www.postgresql.org/download/windows/
2. Install with default settings
3. Use pgAdmin to create database `stockr`
4. Or use command line:
   ```cmd
   psql -U postgres
   CREATE DATABASE stockr;
   ```

## 📝 Connection String Format

The connection string format for PostgreSQL is:
```
Host=hostname;Database=stockr;Username=your_username;Password=your_password
```

Or for cloud providers (Neon, Supabase):
```
postgresql://user:password@host:port/database?sslmode=require
```

**Note:** For cloud providers, you may need to convert the PostgreSQL URI format to the key-value format used by .NET.

Example conversion:
- Neon URI: `postgresql://user:pass@ep-xxx.us-east-2.aws.neon.tech/neondb`
- .NET format: `Host=ep-xxx.us-east-2.aws.neon.tech;Database=neondb;Username=user;Password=pass;SSL Mode=Require`

## 🔧 Running Migrations

The database will be automatically created and seeded on first run using `EnsureCreatedAsync()`. However, for production, you should use migrations:

### Initial Migration (if needed later)
```bash
cd backend/src/Stockr.Api
dotnet ef migrations add InitialCreate --project ../Stockr.Infrastructure --startup-project .
```

### Apply Migrations
```bash
dotnet ef database update --project ../Stockr.Infrastructure --startup-project .
```

## ✅ Verify Setup

1. Update your connection string in `appsettings.Development.json`
2. Run the backend:
   ```bash
   make run-backend
   ```
3. The database will be automatically created and seeded with a default user:
   - **Username:** `jmrles`
   - **Password:** `123`

4. Test login at: `http://localhost:5100/swagger`

## 🔐 Default User

The application automatically creates a default user on first startup:
- **Username:** `jmrles`
- **Password:** `123`
- **Email:** `jmrles@example.com`

**⚠️ Important:** Change the default password in production!

## 🛠️ Troubleshooting

### Connection Failed
- Verify your connection string is correct
- Check if PostgreSQL is running (local setup)
- Verify firewall rules (cloud setup)
- Check SSL requirements (most cloud providers require SSL)

### Database Already Exists
- The seeder checks if users exist before seeding
- Safe to run multiple times

### Migration Errors
- If using `EnsureCreatedAsync()`, migrations aren't needed for initial setup
- For production, switch to migrations instead of `EnsureCreatedAsync()`

## 🌐 Production Setup

For production, consider:
1. Using environment variables for connection strings (never commit passwords!)
2. Using migrations instead of `EnsureCreatedAsync()`
3. Setting up database backups
4. Using connection pooling
5. Enabling SSL/TLS connections

Example environment variable:
```bash
export ConnectionStrings__DefaultConnection="Host=your-host;Database=stockr;Username=user;Password=pass"
```

