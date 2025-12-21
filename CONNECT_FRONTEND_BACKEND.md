# 🔗 Connect Frontend to Backend

Your frontend is deployed but can't connect to the backend. Here's how to fix it.

---

## 🎯 Problem

- ✅ Frontend: https://stockr-gl-labs.netlify.app
- ✅ Backend: https://stockr-sc3a.onrender.com
- ❌ Login fails - CORS or connection issue

---

## ✅ Fix: Update Backend CORS

### Step 1: Add Frontend URL to Render Environment Variables

1. Go to **Render Dashboard**: https://render.com
2. Click on your **backend service** (STOCKR)
3. Go to **"Settings"** → **"Environment"**
4. Click **"Add Environment Variable"**
5. Add:
   - **Key**: `FrontendUrl`
   - **Value**: `https://stockr-gl-labs.netlify.app`
6. Click **"Save Changes"**
7. Render will auto-redeploy

---

## ✅ Step 2: Verify Backend CORS Configuration

The backend already allows `.netlify.app` domains, but adding the `FrontendUrl` ensures your specific domain is allowed.

Your backend CORS policy already includes:
- ✅ `*.netlify.app` domains
- ✅ `*.vercel.app` domains
- ✅ `*.pages.dev` domains
- ✅ Custom `FrontendUrl` from environment variable

---

## ✅ Step 3: Test the Connection

### Test Backend Directly:

1. Open: https://stockr-sc3a.onrender.com/swagger
2. Try the login endpoint:
   - POST `/api/auth/login`
   - Body: `{"username": "jmrles", "password": "123"}`
   - Should return a token

### Test from Frontend:

1. Open: https://stockr-gl-labs.netlify.app/login
2. Open browser **Developer Tools** (F12)
3. Go to **"Console"** tab
4. Try to login
5. Check for errors:
   - CORS errors?
   - Network errors?
   - API connection errors?

---

## 🐛 Common Issues

### CORS Error in Console

**Error**: `Access to XMLHttpRequest blocked by CORS policy`

**Fix**:
1. ✅ Add `FrontendUrl` environment variable in Render
2. ✅ Wait for Render to redeploy (1-2 minutes)
3. ✅ Try login again

### Network Error / Failed to Fetch

**Error**: `Failed to fetch` or `Network error`

**Possible causes**:
1. Backend is sleeping (free tier spins down)
   - **Fix**: Wait 30-60 seconds for cold start, try again
2. Backend URL is wrong
   - **Check**: Frontend config uses `https://stockr-sc3a.onrender.com`
3. Backend is down
   - **Check**: Visit https://stockr-sc3a.onrender.com/swagger

### 401 Unauthorized

**Error**: `401 Unauthorized` or "Invalid credentials"

**Check**:
- Username: `jmrles`
- Password: `123`
- Database is connected and seeded

---

## ✅ Quick Checklist

- [ ] `FrontendUrl` environment variable added in Render
- [ ] Render has redeployed (check Render dashboard)
- [ ] Backend is accessible: https://stockr-sc3a.onrender.com/swagger
- [ ] Frontend is accessible: https://stockr-gl-labs.netlify.app
- [ ] Browser console shows no CORS errors
- [ ] Login works

---

## 🎯 Next Steps

1. **Add `FrontendUrl` in Render** (most important!)
2. **Wait for redeploy** (1-2 minutes)
3. **Test login** again
4. **Check browser console** for any errors

---

**Add the FrontendUrl environment variable in Render and wait for redeploy!** 🚀

