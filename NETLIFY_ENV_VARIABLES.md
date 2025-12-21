# 🔧 Netlify Environment Variables - Where to Find Them

## Option 1: Before Deployment (During Setup)

If you're on the **"Deploy site"** page:

1. Look for **"Show advanced"** or **"Advanced options"** button
2. Click it to expand
3. You should see **"Environment variables"** section
4. Click **"New variable"** or **"Add variable"**
5. Add:
   - **Key**: `API_URL`
   - **Value**: `https://stockr-sc3a.onrender.com`

**OR** if you don't see it, you can skip this step and add it after deployment (see Option 2).

---

## Option 2: After Deployment (Recommended - Easier)

This is actually easier! Deploy first, then add the variable:

### Steps:

1. **Deploy the site first** (click "Deploy site" without the env variable)
2. Wait for deployment to complete
3. Once deployed, go to your **site dashboard**
4. Click **"Site settings"** (gear icon in the top menu)
5. In the left sidebar, click **"Build & deploy"**
6. Scroll down to **"Environment"** section
7. Click **"Add variable"** button
8. Add:
   - **Key**: `API_URL`
   - **Value**: `https://stockr-sc3a.onrender.com`
9. Click **"Save"**
10. Netlify will automatically trigger a new deployment with the variable

---

## Option 3: Using netlify.toml (Alternative)

You can also add it to the `netlify.toml` file, but this is less secure (not recommended for production).

---

## 🎯 My Recommendation

**Just deploy first without the environment variable**, then add it after in Site Settings. It's easier and you can verify the deployment works first!

The environment variable is optional anyway - your frontend config already has the production API URL hardcoded, so it will work without it. The env variable is just for flexibility.

---

## ✅ Quick Steps (Skip Env Variable for Now)

1. **Deploy site** (without env variable - that's fine!)
2. **Wait for deployment**
3. **After it's deployed**, go to Site Settings → Build & deploy → Environment
4. **Add the variable** if you want (optional)

---

**Don't worry about the env variable right now - just deploy!** You can add it later. 🚀

