# 🚀 Netlify Setup Guide - Step by Step

Complete step-by-step guide to deploy your Angular frontend to Netlify.

---

## 📋 Prerequisites

- ✅ Your code is on GitHub (it is!)
- ✅ Frontend is ready to build
- ✅ Backend is deployed (https://stockr-sc3a.onrender.com)

---

## 🎯 Step 1: Sign Up for Netlify

1. Go to **https://netlify.com**
2. Click **"Sign up"** button (top right)
3. Choose **"Sign up with GitHub"** (recommended - easiest)
4. Authorize Netlify to access your GitHub account
5. You'll be redirected to Netlify dashboard

---

## 🎯 Step 2: Create New Site

1. In Netlify dashboard, click **"Add new site"** button
2. Select **"Import an existing project"**
3. Choose **"GitHub"** as your Git provider
4. Authorize if prompted
5. You'll see a list of your repositories
6. Find and select **"STOCKR"** repository
7. Click on it

---

## 🎯 Step 3: Configure Build Settings

Netlify will show you build configuration. Fill in these settings:

### Basic Settings:

**Branch to deploy:**
- Select: `main` (or your default branch)

**Base directory:**
- Enter: `frontend`
- This tells Netlify where your Angular app is

**Build command:**
- Enter: `npm install && npm run build`
- This installs dependencies and builds your app

**Publish directory:**
- Enter: `frontend/dist/stockr`
- This is where Angular outputs the built files

### Summary of Settings:

```
Branch to deploy: main
Base directory: frontend
Build command: npm install && npm run build
Publish directory: frontend/dist/stockr
```

---

## 🎯 Step 4: Set Environment Variables

**Before clicking "Deploy"**, set environment variables:

1. Click **"Show advanced"** or **"New variable"** button
2. Add environment variable:
   - **Key**: `API_URL`
   - **Value**: `https://stockr-sc3a.onrender.com`
3. Click **"Add variable"**

**Note**: You can also add this after deployment in Site Settings.

---

## 🎯 Step 5: Deploy

1. Review your settings one more time
2. Click **"Deploy site"** button
3. Wait 2-5 minutes for deployment
4. You'll see build logs in real-time
5. Once complete, you'll get a URL like: `https://random-name-123.netlify.app`

---

## 🎯 Step 6: Configure Site Settings (After Deployment)

### Set Environment Variable (if you didn't before):

1. Go to your site dashboard
2. Click **"Site settings"** (gear icon)
3. Go to **"Build & deploy"** → **"Environment"**
4. Click **"Add variable"**
5. Add:
   - **Key**: `API_URL`
   - **Value**: `https://stockr-sc3a.onrender.com`
6. Click **"Save"**

### Configure SPA Routing (Important!):

1. In **"Site settings"** → **"Build & deploy"** → **"Post processing"**
2. Make sure **"Asset optimization"** is enabled
3. The `netlify.toml` file I created already handles routing, but verify it's working

---

## 🎯 Step 7: Update Backend CORS

Now connect your frontend to backend:

1. **Copy your Netlify URL** (e.g., `https://your-app-123.netlify.app`)

2. **Go to Render Dashboard**:
   - Go to https://render.com
   - Click on your backend service
   - Go to **"Settings"** → **"Environment"**
   - Click **"Add Environment Variable"**
   - Add:
     - **Key**: `FrontendUrl`
     - **Value**: Your Netlify URL (e.g., `https://your-app-123.netlify.app`)
   - Click **"Save Changes"**
   - Render will auto-redeploy

---

## ✅ Step 8: Test Everything

### Test Frontend:

1. Visit your Netlify URL
2. You should see your Angular app
3. Try to login:
   - Username: `jmrles`
   - Password: `123`

### Test Connection:

1. Open browser **Developer Tools** (F12)
2. Go to **"Console"** tab
3. Try to login
4. Check for any errors
5. Go to **"Network"** tab
6. Look for API calls to `stockr-sc3a.onrender.com`
7. Should see successful API calls (status 200)

### Verify:

- [ ] Frontend loads
- [ ] Login page appears
- [ ] Can login successfully
- [ ] No CORS errors in console
- [ ] API calls succeed

---

## 🎯 Step 9: Custom Domain (Optional)

### Add Custom Domain:

1. In Netlify dashboard → **"Site settings"** → **"Domain management"**
2. Click **"Add custom domain"**
3. Enter your domain (e.g., `stockr.com`)
4. Follow DNS configuration instructions
5. Netlify provides free SSL automatically!

---

## 🐛 Troubleshooting

### Build Fails

**Error**: `npm: command not found`
- ✅ Make sure **Base directory** is set to `frontend`
- ✅ Check **Build command** is correct

**Error**: `Cannot find module`
- ✅ Make sure all dependencies are in `package.json`
- ✅ Check build logs for specific missing module

**Error**: `Build directory not found`
- ✅ Verify **Publish directory** is `frontend/dist/stockr`
- ✅ Check Angular build output location

### Frontend Doesn't Load

**Error**: Blank page or 404
- ✅ Check **Publish directory** is correct
- ✅ Verify `netlify.toml` exists (I created it for you)
- ✅ Check browser console for errors

### CORS Errors

**Error**: `Access to XMLHttpRequest blocked by CORS policy`
- ✅ Verify `FrontendUrl` is set in Render
- ✅ Check frontend URL is correct (no typos)
- ✅ Wait for Render to redeploy after adding environment variable

### API Connection Fails

**Error**: `Failed to fetch` or network errors
- ✅ Check backend is running: https://stockr-sc3a.onrender.com/swagger
- ✅ Verify API URL in frontend config
- ✅ Check browser console for exact error

---

## 📝 Quick Reference

### Netlify Settings:
```
Base directory: frontend
Build command: npm install && npm run build
Publish directory: frontend/dist/stockr
Environment variable: API_URL = https://stockr-sc3a.onrender.com
```

### Render Settings (Update):
```
Environment variable: FrontendUrl = https://your-app.netlify.app
```

---

## 🎉 Success Checklist

- [ ] Netlify account created
- [ ] Site created and connected to GitHub
- [ ] Build settings configured
- [ ] Environment variable set
- [ ] Site deployed successfully
- [ ] Frontend URL saved
- [ ] Backend CORS updated with frontend URL
- [ ] Login works end-to-end
- [ ] No errors in browser console

---

## 🚀 Next Steps After Deployment

1. **Test the app** - Make sure everything works
2. **Share the URL** - Your app is now live!
3. **Monitor** - Check Netlify dashboard for analytics
4. **Custom domain** - Add your own domain if desired

---

## 💡 Pro Tips

1. **Auto-deploy**: Netlify automatically deploys when you push to `main`
2. **Preview deployments**: Netlify creates preview URLs for pull requests
3. **Rollback**: Can easily rollback to previous deployments
4. **Analytics**: Check site analytics in Netlify dashboard
5. **Forms**: Can add Netlify Forms if needed later

---

**Ready to start?** Follow the steps above! 🎯

If you get stuck at any step, let me know and I'll help! 🚀

