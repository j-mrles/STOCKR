# ⚡ Netlify Quick Start - Copy & Paste

Fastest way to deploy to Netlify.

---

## 🚀 5-Minute Setup

### Step 1: Sign Up
1. Go to **https://netlify.com**
2. Click **"Sign up"** → **"Sign up with GitHub"**
3. Authorize Netlify

### Step 2: Create Site
1. Click **"Add new site"** → **"Import an existing project"**
2. Select **GitHub** → Choose **STOCKR** repository

### Step 3: Configure (Copy These Exactly)

**Branch to deploy:**
```
main
```

**Base directory:**
```
frontend
```

**Build command:**
```
npm install && npm run build
```

**Publish directory:**
```
dist/stockr
```

### Step 4: Add Environment Variable

Click **"New variable"**:
- **Key**: `API_URL`
- **Value**: `https://stockr-sc3a.onrender.com`

### Step 5: Deploy

Click **"Deploy site"** and wait 2-5 minutes!

---

## ✅ After Deployment

1. **Copy your Netlify URL** (e.g., `https://your-app-123.netlify.app`)

2. **Update Render CORS**:
   - Go to Render → Your service → Settings → Environment
   - Add: `FrontendUrl` = `https://your-app-123.netlify.app`
   - Save (auto-redeploys)

3. **Test**:
   - Visit your Netlify URL
   - Login with `jmrles` / `123`
   - Should work! 🎉

---

## 🎯 That's It!

Your app is now live! 🚀

For detailed instructions, see `NETLIFY_SETUP_GUIDE.md`

