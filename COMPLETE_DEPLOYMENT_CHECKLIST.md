# ✅ Complete Deployment Checklist

Step-by-step checklist to deploy and connect everything.

---

## 📊 Current Status

- ✅ **Database**: Supabase PostgreSQL (configured)
- ✅ **Backend**: Render (https://stockr-sc3a.onrender.com)
- ⏳ **Frontend**: Ready to deploy

---

## 🎯 Step 1: Choose Frontend Hosting

**Recommended**: Netlify (easiest)

Choose one:
- [ ] Netlify (recommended)
- [ ] Vercel
- [ ] Cloudflare Pages
- [ ] Other

---

## 🚀 Step 2: Deploy Frontend

### If Using Netlify:

- [ ] Sign up at https://netlify.com
- [ ] Connect GitHub repository
- [ ] Set **Base directory**: `frontend`
- [ ] Set **Build command**: `npm install && npm run build`
- [ ] Set **Publish directory**: `dist/stockr`
- [ ] Add environment variable: `API_URL` = `https://stockr-sc3a.onrender.com`
- [ ] Deploy
- [ ] Save your frontend URL: `https://your-app.netlify.app`

### If Using Vercel:

- [ ] Sign up at https://vercel.com
- [ ] Import repository
- [ ] Set **Root Directory**: `frontend`
- [ ] Set **Build Command**: `npm run build`
- [ ] Set **Output Directory**: `dist/stockr`
- [ ] Add environment variable: `API_URL` = `https://stockr-sc3a.onrender.com`
- [ ] Deploy
- [ ] Save your frontend URL: `https://your-app.vercel.app`

### If Using Cloudflare Pages:

- [ ] Sign up at https://pages.cloudflare.com
- [ ] Connect repository
- [ ] Set **Build command**: `cd frontend && npm install && npm run build`
- [ ] Set **Build output directory**: `frontend/dist/stockr`
- [ ] Add environment variable: `API_URL` = `https://stockr-sc3a.onrender.com`
- [ ] Deploy
- [ ] Save your frontend URL: `https://your-app.pages.dev`

---

## 🔗 Step 3: Connect Frontend to Backend

### Update Backend CORS:

- [ ] Go to Render dashboard → Your service → Settings → Environment
- [ ] Add environment variable:
  - **Key**: `FrontendUrl`
  - **Value**: Your frontend URL (e.g., `https://your-app.netlify.app`)
- [ ] Save (Render will auto-redeploy)

### Verify Frontend Config:

- [ ] Frontend config updated (already done - uses production API URL)
- [ ] Frontend can call backend (test in browser console)

---

## ✅ Step 4: Test Everything

### Test Backend:

- [ ] Visit: https://stockr-sc3a.onrender.com/swagger
- [ ] Swagger UI loads
- [ ] Test login endpoint:
  - Username: `jmrles`
  - Password: `123`
- [ ] Should return token

### Test Frontend:

- [ ] Visit your frontend URL
- [ ] Login page loads
- [ ] Try to login:
  - Username: `jmrles`
  - Password: `123`
- [ ] Should redirect to dashboard/home
- [ ] Check browser console - no CORS errors
- [ ] Check Network tab - API calls succeed

### Test Database:

- [ ] Login works (proves database connection)
- [ ] Check Supabase dashboard - see Users table
- [ ] Check Render logs - no database errors

---

## 🐛 Step 5: Troubleshooting

### If CORS Errors:

- [ ] Verify `FrontendUrl` environment variable in Render
- [ ] Check frontend URL is correct (no typos)
- [ ] Verify CORS policy allows your frontend domain
- [ ] Check backend logs for CORS errors

### If API Connection Fails:

- [ ] Verify backend is running: https://stockr-sc3a.onrender.com/swagger
- [ ] Check API URL in frontend config
- [ ] Check browser console for exact error
- [ ] Verify no typos in backend URL

### If Database Errors:

- [ ] Check `ConnectionStrings__DefaultConnection` in Render
- [ ] Verify Supabase connection string is correct
- [ ] Check Render logs for database errors
- [ ] Verify Supabase IP whitelist (if enabled)

### If Frontend Routing Issues (404 on refresh):

- [ ] Netlify: Verify `netlify.toml` exists (already created)
- [ ] Vercel: Verify `vercel.json` exists (already created)
- [ ] Cloudflare: Should work automatically

---

## 📝 Step 6: Final Verification

### End-to-End Test:

1. [ ] Visit frontend URL
2. [ ] Login with `jmrles` / `123`
3. [ ] Should see dashboard/home page
4. [ ] All API calls work
5. [ ] No errors in browser console
6. [ ] No errors in Render logs

### Environment Variables Summary:

**Frontend** (Netlify/Vercel/Cloudflare):
- [ ] `API_URL` = `https://stockr-sc3a.onrender.com`

**Backend** (Render):
- [ ] `ConnectionStrings__DefaultConnection` = Supabase connection string
- [ ] `ASPNETCORE_ENVIRONMENT` = `Production`
- [ ] `FrontendUrl` = Your frontend URL

---

## 🎉 Success Criteria

- [ ] Frontend deployed and accessible
- [ ] Backend deployed and accessible
- [ ] Frontend can call backend API
- [ ] No CORS errors
- [ ] Login works end-to-end
- [ ] Database connection works
- [ ] All environment variables set correctly

---

## 📚 Documentation Created

- ✅ `FRONTEND_DEPLOYMENT.md` - Frontend hosting options
- ✅ `CONNECTION_GUIDE.md` - How to connect everything
- ✅ `COMPLETE_DEPLOYMENT_CHECKLIST.md` - This checklist
- ✅ `netlify.toml` - Netlify configuration
- ✅ `vercel.json` - Vercel configuration

---

## 🚀 Quick Start Commands

### Commit Frontend Config Files:

```bash
git add frontend/netlify.toml frontend/vercel.json frontend/src/app/core/config/app.config.ts
git commit -m "Add frontend deployment configs and update API URL"
git push
```

---

**Follow this checklist step by step and you'll have everything connected!** 🎯

