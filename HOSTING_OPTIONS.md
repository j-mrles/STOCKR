# 🚀 Hosting Options for STOCKR

Since you're already using Supabase for the database, here are the best hosting options for your **.NET Backend** and **Angular Frontend**.

---

## 🎯 Recommended Approach

**Best combination for free/cheap:**
- **Backend (.NET)**: Railway or Render
- **Frontend (Angular)**: Netlify or Vercel (separate deployment, easier management)

**All-in-one platforms:**
- Railway or Render can host both (simpler but less flexible)

---

## 🔷 BACKEND HOSTING OPTIONS (.NET Core)

### 1. 🚂 Railway (Recommended - Easiest)

**Pros:**
- ✅ Free tier: $5 credit/month (usually enough for small apps)
- ✅ Auto-deploys from GitHub
- ✅ Built-in PostgreSQL support (but you're using Supabase)
- ✅ Very easy setup
- ✅ Supports .NET Core natively
- ✅ Environment variables management

**Cons:**
- ❌ Free tier limited (but generous)
- ❌ $5/month credit can run out with heavy usage

**Pricing:** Free tier ($5 credit/month), then pay-as-you-go (~$5-20/month)

**Setup:**
1. Connect GitHub repo
2. Create new service
3. Set root directory: `backend/src/Stockr.Api`
4. Set build command: `dotnet restore && dotnet build`
5. Set start command: `dotnet run --urls http://0.0.0.0:$PORT`
6. Add environment variable: `ConnectionStrings__DefaultConnection=your-supabase-connection-string`

---

### 2. 🎨 Render

**Pros:**
- ✅ Free tier available (with limitations)
- ✅ Auto-deploys from GitHub
- ✅ Good .NET support
- ✅ Environment variables
- ✅ SSL included

**Cons:**
- ❌ Free tier spins down after 15 min inactivity
- ❌ Cold starts can be slow on free tier

**Pricing:** Free tier (with spin-down), then $7/month for always-on

**Setup:**
1. Create new Web Service
2. Connect GitHub repo
3. Root directory: `backend/src/Stockr.Api`
4. Build command: `dotnet restore && dotnet build -c Release`
5. Start command: `dotnet run --urls http://0.0.0.0:$PORT -c Release`
6. Add environment variable: `ConnectionStrings__DefaultConnection`

---

### 3. 🪰 Fly.io

**Pros:**
- ✅ Good free tier
- ✅ Global edge network
- ✅ Great for Docker deployments
- ✅ Scales easily

**Cons:**
- ❌ Requires Dockerfile setup
- ❌ More complex than Railway/Render

**Pricing:** Free tier (generous), then pay-as-you-go

**Setup:**
- Need to create Dockerfile
- More setup required

---

### 4. ☁️ Azure App Service

**Pros:**
- ✅ Native .NET support (Microsoft product)
- ✅ Great integration with Azure services
- ✅ Free tier available
- ✅ Auto-scaling

**Cons:**
- ❌ More complex setup
- ❌ Free tier limited (F1 tier)
- ❌ Can get expensive

**Pricing:** Free tier (limited), then ~$13-50/month

---

### 5. 🌊 DigitalOcean App Platform

**Pros:**
- ✅ Simple setup
- ✅ Good pricing
- ✅ Auto-deploys from GitHub
- ✅ .NET support

**Cons:**
- ❌ No free tier
- ❌ Minimum $5/month

**Pricing:** $5/month minimum

---

## 🟢 FRONTEND HOSTING OPTIONS (Angular Static Files)

### 1. 🟢 Netlify (Recommended - Best for Angular)

**Pros:**
- ✅ **Free tier is excellent** (100 GB bandwidth/month)
- ✅ Auto-deploys from GitHub
- ✅ Built-in CI/CD
- ✅ Custom domains (free SSL)
- ✅ Angular-specific optimizations
- ✅ Preview deployments
- ✅ Form handling (if needed later)

**Cons:**
- ❌ None for small-medium projects!

**Pricing:** **FREE** (generous tier), Pro at $19/month

**Setup:**
1. Connect GitHub repo
2. Base directory: `frontend`
3. Build command: `npm install && npm run build`
4. Publish directory: `dist/stockr`
5. Add environment variable: `API_URL=https://your-backend-url.com`

---

### 2. ▲ Vercel

**Pros:**
- ✅ Excellent free tier
- ✅ Great performance (global CDN)
- ✅ Auto-deploys from GitHub
- ✅ Built-in CI/CD
- ✅ Custom domains (free SSL)
- ✅ Preview deployments

**Cons:**
- ❌ Slightly more complex config than Netlify

**Pricing:** **FREE** (generous tier), Pro at $20/month

**Setup:**
1. Connect GitHub repo
2. Framework: Angular
3. Root directory: `frontend`
4. Build command: `npm run build`
5. Output directory: `dist/stockr`

---

### 3. 🌐 Cloudflare Pages

**Pros:**
- ✅ **FREE** (unlimited bandwidth on free tier!)
- ✅ Excellent CDN performance
- ✅ Auto-deploys from GitHub
- ✅ Custom domains
- ✅ DDoS protection included

**Cons:**
- ❌ Less Angular-specific features
- ❌ Slightly more setup

**Pricing:** **FREE** (unlimited bandwidth!), Pro at $20/month

**Setup:**
1. Connect GitHub repo
2. Framework: Angular
3. Build command: `npm run build`
4. Output directory: `dist/stockr`

---

### 4. 📦 GitHub Pages

**Pros:**
- ✅ FREE
- ✅ Simple
- ✅ Integrated with GitHub

**Cons:**
- ❌ No server-side redirects (SPA routing issues)
- ❌ Limited features
- ❌ Slower CDN

**Pricing:** **FREE**

**Setup:**
- Requires GitHub Actions or manual deployment
- Need to handle Angular routing

---

### 5. 🚀 Surge.sh

**Pros:**
- ✅ FREE
- ✅ Super simple CLI deployment
- ✅ Fast CDN

**Cons:**
- ❌ No auto-deploy from GitHub (manual)
- ❌ Less features

**Pricing:** **FREE**

---

## 🎯 My Recommendation

### Option 1: Separate Hosting (Recommended)
- **Backend**: Railway ($5 credit/month, usually free)
- **Frontend**: Netlify (FREE, excellent for Angular)

**Why:** 
- Frontend and backend can scale independently
- Netlify is optimized for static sites
- Easier to manage and update separately
- Better performance (CDN for frontend)

### Option 2: All-in-One
- **Both**: Railway (simpler, but frontend not optimized as much)

**Why:**
- Single platform
- Easier to manage environment variables
- Less setup

---

## 🔧 Configuration Needed

### Backend Configuration:
1. **Connection String** (environment variable):
   ```
   ConnectionStrings__DefaultConnection=your-supabase-connection-string
   ```

2. **CORS** - Update to allow your frontend domain:
   ```csharp
   // In Program.cs, update CORS policy to include:
   "https://your-frontend-domain.netlify.app"
   ```

3. **Port** - Use `$PORT` environment variable (hosting platforms set this)

### Frontend Configuration:
1. **API URL** - Update `app.config.ts` or use environment variable:
   ```typescript
   apiUrl: 'https://your-backend-url.railway.app'
   ```

2. **Build** - Make sure production build works:
   ```bash
   cd frontend
   npm run build
   ```

---

## 📝 Quick Comparison Table

| Platform | Backend | Frontend | Free Tier | Ease of Setup |
|----------|---------|----------|-----------|---------------|
| Railway | ✅ Excellent | ⚠️ OK | $5 credit | ⭐⭐⭐⭐⭐ |
| Render | ✅ Good | ⚠️ OK | Yes (spins down) | ⭐⭐⭐⭐ |
| Netlify | ❌ No | ✅ Excellent | Yes (generous) | ⭐⭐⭐⭐⭐ |
| Vercel | ❌ No | ✅ Excellent | Yes (generous) | ⭐⭐⭐⭐ |
| Cloudflare Pages | ❌ No | ✅ Excellent | Yes (unlimited) | ⭐⭐⭐⭐ |

---

## 🚀 Next Steps

Would you like me to:
1. **Set up Railway for backend** - Create configuration files
2. **Set up Netlify for frontend** - Create configuration files
3. **Update CORS settings** - Allow your frontend domain
4. **Create deployment scripts** - Automate deployments
5. **Set up environment variables** - Secure configuration

Tell me which option you prefer, and I'll help you set it up! 🎉

