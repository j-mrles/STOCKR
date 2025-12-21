# 🔗 Fix Frontend-Backend Connection

Your frontend is live but login fails. Here's how to fix it.

---

## 🎯 Current Status

- ✅ Frontend: https://stockr-gl-labs.netlify.app
- ✅ Backend: https://stockr-sc3a.onrender.com
- ❌ Login fails

---

## ✅ Step 1: Update Backend CORS (Important!)

Even though the backend allows `.netlify.app` domains, let's explicitly add your frontend URL:

1. **Go to Render Dashboard**: https://render.com
2. **Click on your backend service** (STOCKR)
3. **Settings** → **"Environment"**
4. **Add Environment Variable**:
   - **Key**: `FrontendUrl`
   - **Value**: `https://stockr-gl-labs.netlify.app`
5. **Save Changes**
6. **Wait 1-2 minutes** for Render to redeploy

---

## ✅ Step 2: Check Backend Status

### Test if Backend is Running:

1. Visit: https://stockr-sc3a.onrender.com/swagger
2. If it loads → Backend is running ✅
3. If it times out → Backend is sleeping (free tier) ⏳
   - Wait 30-60 seconds for cold start
   - Try again

### Test Login Endpoint:

1. Go to: https://stockr-sc3a.onrender.com/swagger
2. Find `POST /api/auth/login`
3. Click "Try it out"
4. Enter:
   ```json
   {
     "username": "jmrles",
     "password": "123"
   }
   ```
5. Click "Execute"
6. Should return a token if working ✅

---

## ✅ Step 3: Check Browser Console

### In Your Frontend:

1. Open: https://stockr-gl-labs.netlify.app/login
2. Press **F12** (Developer Tools)
3. Go to **"Console"** tab
4. Try to login
5. **Look for errors**:
   - CORS errors?
   - Network errors?
   - API errors?

### Common Errors:

**CORS Error:**
```
Access to XMLHttpRequest at 'https://stockr-sc3a.onrender.com/api/auth/login' 
from origin 'https://stockr-gl-labs.netlify.app' has been blocked by CORS policy
```
→ Fix: Add `FrontendUrl` in Render (Step 1)

**Network Error:**
```
Failed to fetch
NetworkError when attempting to fetch resource
```
→ Backend might be sleeping - wait and retry

**404 Not Found:**
```
POST https://stockr-sc3a.onrender.com/api/auth/login 404
```
→ Check backend URL is correct

---

## ✅ Step 4: Verify Frontend Config

The frontend should automatically use the production API URL when running on Netlify. 

Check:
1. Frontend is on `stockr-gl-labs.netlify.app` ✅
2. Config automatically uses `https://stockr-sc3a.onrender.com` ✅

---

## 🐛 Troubleshooting Steps

### 1. Backend Sleeping (Free Tier)

**Symptom**: First request fails, second works

**Fix**: 
- Wait 30-60 seconds after first request
- Try again
- Consider upgrading to Starter plan ($7/month) for always-on

### 2. CORS Error

**Symptom**: Console shows CORS error

**Fix**:
1. Add `FrontendUrl` environment variable in Render
2. Wait for redeploy
3. Clear browser cache
4. Try again

### 3. Wrong API URL

**Symptom**: 404 or connection refused

**Fix**: Check frontend config is using correct backend URL

### 4. Database Connection Issue

**Symptom**: Login fails even with correct credentials

**Fix**: Check Render logs for database errors

---

## ✅ Quick Test Checklist

- [ ] Backend is accessible: https://stockr-sc3a.onrender.com/swagger
- [ ] Backend login works in Swagger
- [ ] `FrontendUrl` environment variable added in Render
- [ ] Render has redeployed (check dashboard)
- [ ] Browser console shows no CORS errors
- [ ] Network tab shows API call to backend
- [ ] Login credentials are correct: `jmrles` / `123`

---

## 🎯 Most Likely Fix

**Add `FrontendUrl` environment variable in Render:**
1. Render → Your service → Settings → Environment
2. Add: `FrontendUrl` = `https://stockr-gl-labs.netlify.app`
3. Save and wait for redeploy

The backend already allows `.netlify.app` domains, but adding this explicitly ensures your domain is definitely allowed.

---

**Add the FrontendUrl in Render and test again!** 🚀

