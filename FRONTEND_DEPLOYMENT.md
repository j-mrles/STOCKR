# 🚀 Frontend Deployment Guide

Complete guide to deploy your Angular frontend and connect it to your backend.

---

## 🎯 Current Setup

- ✅ **Database**: Supabase (PostgreSQL)
- ✅ **Backend**: Render (https://stockr-sc3a.onrender.com)
- ⏳ **Frontend**: Ready to deploy

---

## 📋 Option 1: Netlify (Recommended - Easiest)

### Why Netlify?
- ✅ **FREE** tier (100 GB bandwidth/month)
- ✅ Excellent Angular support
- ✅ Auto-deploys from GitHub
- ✅ Custom domains with free SSL
- ✅ Preview deployments
- ✅ Very easy setup

### Step-by-Step Setup

#### 1. Sign Up
1. Go to https://netlify.com
2. Click **"Sign up"** → **"Sign up with GitHub"**
3. Authorize Netlify to access your repositories

#### 2. Create New Site
1. Click **"Add new site"** → **"Import an existing project"**
2. Select **GitHub** → Choose your **STOCKR** repository
3. Configure build settings:
   - **Base directory**: `frontend`
   - **Build command**: `npm install && npm run build`
   - **Publish directory**: `frontend/dist/stockr`

#### 3. Set Environment Variables
Click **"Site settings"** → **"Environment variables"** → **"Add variable"**

Add:
- **Key**: `API_URL`
- **Value**: `https://stockr-sc3a.onrender.com`

#### 4. Deploy
1. Click **"Deploy site"**
2. Wait 2-3 minutes
3. You'll get a URL like: `https://random-name-123.netlify.app`

#### 5. Update Frontend Configuration
We'll update the frontend to use this environment variable (see Connection Guide below).

---

## 📋 Option 2: Vercel

### Why Vercel?
- ✅ **FREE** tier (generous limits)
- ✅ Excellent performance (global CDN)
- ✅ Auto-deploys from GitHub
- ✅ Great Angular support

### Step-by-Step Setup

#### 1. Sign Up
1. Go to https://vercel.com
2. Click **"Sign up"** → **"Continue with GitHub"**

#### 2. Import Project
1. Click **"Add New"** → **"Project"**
2. Import your **STOCKR** repository
3. Configure:
   - **Framework Preset**: Angular
   - **Root Directory**: `frontend`
   - **Build Command**: `npm run build`
   - **Output Directory**: `dist/stockr`

#### 3. Set Environment Variables
Click **"Environment Variables"**:
- **Key**: `API_URL`
- **Value**: `https://stockr-sc3a.onrender.com`
- **Environment**: Production, Preview, Development

#### 4. Deploy
1. Click **"Deploy"**
2. Wait 2-3 minutes
3. You'll get a URL like: `https://stockr-xxx.vercel.app`

---

## 📋 Option 3: Cloudflare Pages

### Why Cloudflare Pages?
- ✅ **FREE** (unlimited bandwidth!)
- ✅ Fastest CDN
- ✅ Auto-deploys from GitHub

### Step-by-Step Setup

#### 1. Sign Up
1. Go to https://pages.cloudflare.com
2. Sign up with GitHub

#### 2. Create Project
1. Click **"Create a project"**
2. Connect your **STOCKR** repository
3. Configure:
   - **Framework preset**: Angular
   - **Build command**: `cd frontend && npm install && npm run build`
   - **Build output directory**: `frontend/dist/stockr`

#### 3. Set Environment Variables
Go to **Settings** → **Environment variables**:
- **Variable name**: `API_URL`
- **Value**: `https://stockr-sc3a.onrender.com`

#### 4. Deploy
1. Click **"Save and Deploy"**
2. Wait 2-3 minutes
3. You'll get a URL like: `https://stockr.pages.dev`

---

## 📋 Option 4: GitHub Pages (Free but Limited)

### Setup
1. Build your frontend: `cd frontend && npm run build`
2. Push `dist/stockr` folder to `gh-pages` branch
3. Enable GitHub Pages in repository settings
4. **Note**: Requires manual deployment and has routing limitations

---

## 🎯 My Recommendation

**Use Netlify** - It's the easiest and most Angular-friendly option.

---

## ✅ Quick Comparison

| Platform | Free Tier | Ease | Angular Support | Auto-Deploy |
|----------|-----------|------|-----------------|-------------|
| **Netlify** | ✅ Excellent | ⭐⭐⭐⭐⭐ | Excellent | ✅ Yes |
| **Vercel** | ✅ Excellent | ⭐⭐⭐⭐ | Excellent | ✅ Yes |
| **Cloudflare** | ✅ Unlimited | ⭐⭐⭐⭐ | Good | ✅ Yes |
| **GitHub Pages** | ✅ Free | ⭐⭐ | Limited | ❌ Manual |

---

## 🔗 Next: Connect Frontend to Backend

After deploying, see the **CONNECTION_GUIDE.md** to connect everything together!

---

**Ready to deploy?** Choose an option above and follow the steps! 🚀

