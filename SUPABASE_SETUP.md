# 🗄️ Supabase Database Setup Guide

Step-by-step guide to set up Supabase PostgreSQL database for STOCKR.

## 🚀 Step 1: Create Supabase Account

1. Go to https://supabase.com
2. Click **"Start your project"** or **"Sign up"**
3. Sign up with GitHub, Google, or email
4. Verify your email if needed

## 📦 Step 2: Create a New Project

1. Once logged in, click **"New Project"**
2. Fill in the project details:
   - **Name:** `stockr` (or any name you prefer)
   - **Database Password:** Create a strong password (save this - you'll need it!)
   - **Region:** Choose closest to you (for better performance)
   - **Pricing Plan:** Select **Free** tier
3. Click **"Create new project"**
4. Wait 1-2 minutes for the project to be created

## 🔑 Step 3: Get Your Connection String

1. Once your project is ready, go to your project dashboard
2. Click on **Settings** (gear icon) in the left sidebar
3. Click on **Database** in the settings menu
4. Scroll down to **"Connection string"** section
5. You'll see multiple connection string formats:
   - **Session mode** (for server-side use)
   - **Transaction mode** (for serverless functions)
   - **Connection pooling** (recommended for server applications)

### For .NET/ASP.NET Core, use **"Session mode"** or **"Connection pooling"**:

**Session mode format:**
```
postgresql://postgres:[YOUR-PASSWORD]@db.[PROJECT-REF].supabase.co:5432/postgres
```

**Connection pooling format (recommended):**
```
postgresql://postgres.[PROJECT-REF]:[YOUR-PASSWORD]@aws-0-[REGION].pooler.supabase.com:6543/postgres
```

## 📝 Step 4: Convert to .NET Connection String Format

Supabase provides a PostgreSQL URI, but .NET uses key-value pairs. Here's how to convert:

### Option A: Manual Conversion

Your Supabase connection string looks like:
```
postgresql://postgres.xxxxxxxxxxxxx:your-password@aws-0-us-east-1.pooler.supabase.com:6543/postgres
```

Convert it to .NET format:
```
Host=aws-0-us-east-1.pooler.supabase.com;Port=6543;Database=postgres;Username=postgres.xxxxxxxxxxxxx;Password=your-password;SSL Mode=Require;Pooling=true;
```

**Breaking it down:**
- `Host` = the hostname (e.g., `aws-0-us-east-1.pooler.supabase.com`)
- `Port` = the port (usually `6543` for pooling, `5432` for direct)
- `Database` = usually `postgres`
- `Username` = `postgres.[PROJECT-REF]` (the full username including the project ref)
- `Password` = the password you set when creating the project
- `SSL Mode=Require` = required for Supabase
- `Pooling=true` = if using connection pooling

### Option B: Use the Direct Connection (Session Mode)

For session mode (direct connection):
```
Host=db.[PROJECT-REF].supabase.co;Port=5432;Database=postgres;Username=postgres;Password=your-password;SSL Mode=Require;
```

## 🔧 Step 5: Update Your appsettings

1. Open `backend/src/Stockr.Api/appsettings.Development.json`
2. Replace the connection string with your Supabase connection string:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=aws-0-us-east-1.pooler.supabase.com;Port=6543;Database=postgres;Username=postgres.xxxxxxxxxxxxx;Password=your-password;SSL Mode=Require;Pooling=true;"
  }
}
```

**⚠️ Security Note:** 
- Never commit your actual password to git!
- Consider using environment variables or User Secrets for production
- For now, development is okay, but be careful

## 🔐 Step 6: Use Environment Variables (Recommended)

Instead of putting the password in the file, you can use environment variables:

### On macOS/Linux:
```bash
export ConnectionStrings__DefaultConnection="Host=...;Port=6543;Database=postgres;Username=postgres.xxx;Password=your-password;SSL Mode=Require;Pooling=true;"
```

### Or update appsettings.Development.json to reference environment variable:
The .NET configuration system automatically reads from environment variables, so you can remove it from the file if you set the environment variable.

## ✅ Step 7: Test the Connection

1. Run the backend:
   ```bash
   make run-backend
   ```

2. The database will automatically:
   - Create the `Users` table
   - Seed the default user (jmrles / 123)

3. Check the console for any connection errors

4. Test login at: `http://localhost:5100/swagger`

## 🔍 Step 8: Verify in Supabase Dashboard

1. Go to your Supabase project dashboard
2. Click on **Table Editor** in the left sidebar
3. You should see a `Users` table
4. Click on it to see the seeded user

## 🛠️ Troubleshooting

### Connection Timeout
- Make sure you're using the correct connection string format
- Verify your IP isn't blocked (check Supabase dashboard → Settings → Database → Connection Pooling)

### SSL/TLS Error
- Make sure `SSL Mode=Require` is in your connection string
- Supabase requires SSL connections

### Authentication Failed
- Double-check your password (copy-paste can introduce errors)
- Make sure you're using the full username (including `postgres.` prefix if using pooling)

### Database Already Exists Error
- This is normal - Supabase uses the default `postgres` database
- The application will create the `Users` table automatically

## 📚 Additional Resources

- Supabase Docs: https://supabase.com/docs/guides/database/connecting-to-postgres
- Connection Pooling: https://supabase.com/docs/guides/database/connecting-to-postgres#connection-pooler

## 🎯 Quick Reference

**Connection Pooling (Recommended):**
- Port: `6543`
- Username: `postgres.[PROJECT-REF]`
- Host: `aws-0-[REGION].pooler.supabase.com`

**Direct Connection (Session Mode):**
- Port: `5432`
- Username: `postgres`
- Host: `db.[PROJECT-REF].supabase.co`

