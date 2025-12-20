# 🚀 Render Setup Guide for STOCKR Backend

Step-by-step guide to deploy your .NET backend to Render.

---

## 📋 Prerequisites

- ✅ GitHub account (your code should be in a GitHub repository)
- ✅ Supabase database connection string
- ✅ Render account (we'll create one)

---

## 🎯 Step 1: Sign Up for Render

1. Go to https://render.com
2. Click **"Get Started for Free"** or **"Sign Up"**
3. Sign up with GitHub (recommended - easier integration)

---

## 📦 Step 2: Create a New Web Service

1. Once logged in, click **"New +"** button (top right)
2. Select **"Web Service"**
3. Choose one of these options:
   - **Connect a repository** (recommended - auto-deploys on push)
   - **Public Git repository** (if your repo is public)

---

## ⚙️ Step 3: Configure Your Service

Fill in the service configuration:

### Basic Settings:

- **Name**: `stockr-backend` (or any name you prefer)
- **Region**: Choose closest to you (e.g., `Oregon (US West)`)
- **Branch**: `main` (or your default branch)
- **Root Directory**: `backend`
- **Runtime**: `Docker` or `Dotnet` (we'll use Dotnet)

### Build & Deploy Settings:

- **Build Command**:
  ```
  dotnet restore && dotnet build -c Release
  ```

- **Start Command**:
  ```
  cd src/Stockr.Api && dotnet run --urls http://0.0.0.0:$PORT -c Release
  ```

**Important Notes:**
- Render sets the `$PORT` environment variable automatically
- The app must listen on `0.0.0.0` (not `localhost`)
- Use `Release` configuration for production

### Advanced Settings (Optional):

- **Plan**: 
  - **Free** (spins down after 15 min inactivity - good for testing)
  - **Starter** ($7/month - always on, no cold starts)

---

## 🔐 Step 4: Set Environment Variables

Click on **"Environment"** tab or scroll to **"Environment Variables"** section.

Add these environment variables:

### Required:

1. **ConnectionStrings__DefaultConnection**
   - **Key**: `ConnectionStrings__DefaultConnection`
   - **Value**: Your Supabase connection string
   - Example: `Host=db.xxxxx.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=your-password;SSL Mode=Require;`
   - ⚠️ **Keep this secret!** Don't commit it to git.

2. **ASPNETCORE_ENVIRONMENT**
   - **Key**: `ASPNETCORE_ENVIRONMENT`
   - **Value**: `Production`

### Optional (add later when you deploy frontend):

3. **FrontendUrl**
   - **Key**: `FrontendUrl`
   - **Value**: Your frontend URL (e.g., `https://your-app.netlify.app`)
   - This allows CORS from your frontend domain

### Example Environment Variables:

```
ConnectionStrings__DefaultConnection = Host=db.xxxxx.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=your-password;SSL Mode=Require;
ASPNETCORE_ENVIRONMENT = Production
FrontendUrl = https://your-app.netlify.app
```

---

## 🚀 Step 5: Deploy

1. Click **"Create Web Service"**
2. Render will:
   - Clone your repository
   - Run the build command
   - Start your application
   - Assign a public URL

3. Wait for deployment to complete (usually 2-5 minutes)

4. Once deployed, you'll get a URL like:
   ```
   https://stockr-backend.onrender.com
   ```

---

## ✅ Step 6: Verify Deployment

1. **Check the logs**:
   - Click on your service
   - Go to **"Logs"** tab
   - Look for: `Now listening on: http://0.0.0.0:XXXX`

2. **Test the API**:
   - Visit: `https://your-app.onrender.com/swagger`
   - You should see Swagger UI
   - Try the login endpoint

3. **Health Check**:
   - Visit: `https://your-app.onrender.com/api/auth/login`
   - Should return an error (expected - needs POST body)

---

## 🔧 Step 7: Update CORS (After Frontend Deployment)

Once you deploy your frontend, you'll need to update CORS:

1. Go to your Render service → **Environment** tab
2. Add or update `FrontendUrl` environment variable with your frontend URL
3. Save and redeploy (or Render will auto-redeploy)

The backend is already configured to allow:
- ✅ Render preview deployments (`.onrender.com`)
- ✅ Netlify (`*.netlify.app`)
- ✅ Vercel (`*.vercel.app`)
- ✅ Cloudflare Pages (`*.pages.dev`)
- ✅ Custom frontend URL (via `FrontendUrl` env var)

---

## 🐛 Troubleshooting

### Build Fails

**Error**: `Could not find a part of the path`
- ✅ Check **Root Directory** is set to `backend`
- ✅ Make sure your project structure matches

**Error**: `dotnet command not found`
- ✅ Change **Runtime** to `Docker` (Render has better Docker support)
- ✅ Or make sure you're using the correct .NET version

### Application Won't Start

**Error**: `Failed to bind to address`
- ✅ Make sure Start Command uses `0.0.0.0:$PORT`
- ✅ Check that `$PORT` environment variable is used

**Error**: `Connection string not found`
- ✅ Verify `ConnectionStrings__DefaultConnection` is set in Environment Variables
- ✅ Check the name matches exactly (case-sensitive)

### Database Connection Issues

**Error**: `Timeout` or `Connection refused`
- ✅ Verify your Supabase connection string is correct
- ✅ Check Supabase dashboard → Settings → Database → Connection Pooling
- ✅ Make sure `SSL Mode=Require` is in your connection string
- ✅ Check if your IP is allowed (Supabase has IP restrictions)

### CORS Errors

**Error**: `CORS policy blocked`
- ✅ Add `FrontendUrl` environment variable
- ✅ Check frontend is using correct API URL
- ✅ Verify CORS policy in `Program.cs` allows your domain

---

## 💡 Tips

### Free Tier Limitations:

- ⚠️ **Spins down after 15 minutes of inactivity**
- ⚠️ **Cold start takes 30-60 seconds** (first request after spin-down)
- ⚠️ **Sleeps after inactivity** - not suitable for always-on production

### Upgrade to Starter ($7/month):

- ✅ Always on (no spin-down)
- ✅ No cold starts
- ✅ Better for production

### Monitoring:

- Check **"Metrics"** tab for CPU/Memory usage
- Check **"Logs"** tab for application logs
- Set up **"Alerts"** for errors

---

## 🔄 Auto-Deploy

Render automatically deploys when you:
- Push to your connected branch (usually `main`)
- Merge pull requests (if configured)

To trigger manual deployment:
1. Go to **"Manual Deploy"** tab
2. Click **"Deploy latest commit"**

---

## 🔗 Next Steps

1. ✅ Test your backend API
2. ✅ Save your backend URL (you'll need it for frontend)
3. ✅ Deploy frontend (see frontend hosting guide)
4. ✅ Update CORS with frontend URL
5. ✅ Test end-to-end

---

## 📝 Quick Reference

**Your Render Service URL:**
```
https://stockr-backend.onrender.com
```

**Swagger UI:**
```
https://stockr-backend.onrender.com/swagger
```

**API Endpoints:**
- Login: `POST https://stockr-backend.onrender.com/api/auth/login`
- Swagger: `GET https://stockr-backend.onrender.com/swagger`

---

## 🎉 You're Done!

Your backend is now live! 🚀

Need help with frontend deployment? Check the frontend hosting guide.

