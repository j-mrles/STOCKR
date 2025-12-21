# 🔗 Complete Connection Guide

Connect your frontend → backend → database together.

---

## 📊 Current Architecture

```
┌─────────────────┐
│  Frontend       │  (Netlify/Vercel/Cloudflare)
│  Angular        │  → Calls API
└────────┬────────┘
         │ HTTPS
         ▼
┌─────────────────┐
│  Backend        │  (Render)
│  .NET API       │  → Connects to DB
│  https://       │
│  stockr-sc3a    │
│  .onrender.com  │
└────────┬────────┘
         │ SSL
         ▼
┌─────────────────┐
│  Database       │  (Supabase)
│  PostgreSQL     │
└─────────────────┘
```

---

## 🔧 Step 1: Update Frontend Configuration

### Option A: Use Environment Variable (Recommended)

Update `frontend/src/app/core/config/app.config.ts`:

```typescript
import { InjectionToken } from '@angular/core';

export interface AppConfig {
  apiUrl: string;
}

export const APP_CONFIG = new InjectionToken<AppConfig>('app.config', {
  providedIn: 'root',
  factory: (): AppConfig => {
    // Use environment variable if available (set by hosting platform)
    const apiUrl = (window as any).__API_URL__ || 
                   (import.meta.env?.['NG_APP_API_URL'] as string) ||
                   'https://stockr-sc3a.onrender.com';
    
    return { apiUrl };
  }
});
```

### Option B: Update Directly (Simpler)

Update `frontend/src/app/core/config/app.config.ts`:

```typescript
export const APP_CONFIG = new InjectionToken<AppConfig>('app.config', {
  providedIn: 'root',
  factory: (): AppConfig => {
    // Production API URL
    const apiUrl = 'https://stockr-sc3a.onrender.com';
    
    return { apiUrl };
  }
});
```

---

## 🔧 Step 2: Update Backend CORS

Your backend already has CORS configured, but we need to add your frontend URL.

### In Render Dashboard:

1. Go to your Render service → **Settings** → **Environment**
2. Add environment variable:
   - **Key**: `FrontendUrl`
   - **Value**: Your frontend URL (e.g., `https://your-app.netlify.app`)
3. Save and redeploy

### Or Update Program.cs (if needed):

The backend already reads `FrontendUrl` from configuration and allows:
- ✅ Render domains (`.onrender.com`)
- ✅ Netlify domains (`.netlify.app`)
- ✅ Vercel domains (`.vercel.app`)
- ✅ Cloudflare Pages (`.pages.dev`)
- ✅ Custom frontend URL (via `FrontendUrl` env var)

**So CORS should work automatically!** But adding `FrontendUrl` is recommended.

---

## 🔧 Step 3: Configure Frontend Build

### For Netlify:

Create `frontend/netlify.toml`:

```toml
[build]
  base = "."
  publish = "dist/stockr"
  command = "npm install && npm run build"

[[redirects]]
  from = "/*"
  to = "/index.html"
  status = 200
```

### For Vercel:

Create `frontend/vercel.json`:

```json
{
  "buildCommand": "npm run build",
  "outputDirectory": "dist/stockr",
  "rewrites": [
    {
      "source": "/(.*)",
      "destination": "/index.html"
    }
  ]
}
```

### For Cloudflare Pages:

No special config needed - just set build command and output directory.

---

## ✅ Step 4: Verify Everything Works

### Checklist:

1. **Frontend Deployed**
   - [ ] Frontend is live at your hosting URL
   - [ ] Can access the login page

2. **Backend Connected**
   - [ ] Frontend can call backend API
   - [ ] Check browser console for API calls
   - [ ] No CORS errors

3. **Database Connected**
   - [ ] Login works (username: `jmrles`, password: `123`)
   - [ ] Check Render logs for database connection
   - [ ] Check Supabase dashboard for data

4. **End-to-End Test**
   - [ ] Visit frontend URL
   - [ ] Try to login
   - [ ] Should redirect to dashboard/home
   - [ ] API calls should work

---

## 🐛 Troubleshooting

### CORS Errors

**Error**: `Access to XMLHttpRequest blocked by CORS policy`

**Fix**:
1. Add `FrontendUrl` environment variable in Render
2. Make sure frontend URL is correct
3. Check backend logs for CORS errors
4. Verify CORS policy in `Program.cs`

### API Connection Failed

**Error**: `Failed to fetch` or `Network error`

**Fix**:
1. Check backend is running: https://stockr-sc3a.onrender.com/swagger
2. Verify API URL in frontend config
3. Check browser console for exact error
4. Verify backend URL is correct (no typos)

### Database Connection Issues

**Error**: `Connection string not found` or database errors

**Fix**:
1. Check `ConnectionStrings__DefaultConnection` in Render environment variables
2. Verify Supabase connection string is correct
3. Check Render logs for database errors
4. Verify Supabase IP whitelist (if enabled)

### Frontend Routing Issues (404 on refresh)

**Error**: Page shows 404 when refreshing

**Fix**:
- Netlify: Add `netlify.toml` with redirects (see above)
- Vercel: Add `vercel.json` with rewrites (see above)
- Cloudflare: Should work automatically

---

## 🎯 Quick Test Commands

### Test Backend:
```bash
curl https://stockr-sc3a.onrender.com/swagger
```

### Test API:
```bash
curl -X POST https://stockr-sc3a.onrender.com/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"jmrles","password":"123"}'
```

### Test Frontend:
Just visit your frontend URL in browser!

---

## 📝 Environment Variables Summary

### Frontend (Netlify/Vercel/Cloudflare):
- `API_URL` = `https://stockr-sc3a.onrender.com`

### Backend (Render):
- `ConnectionStrings__DefaultConnection` = Your Supabase connection string
- `ASPNETCORE_ENVIRONMENT` = `Production`
- `FrontendUrl` = Your frontend URL (e.g., `https://your-app.netlify.app`)

---

## 🎉 Success Checklist

- [ ] Frontend deployed and accessible
- [ ] Backend deployed and accessible
- [ ] Frontend can call backend API
- [ ] No CORS errors
- [ ] Login works end-to-end
- [ ] Database connection works
- [ ] All environment variables set

---

**Ready to connect everything?** Follow the steps above! 🚀

