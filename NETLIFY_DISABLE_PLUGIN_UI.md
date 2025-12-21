# 🔧 Disable Angular Runtime Plugin in Netlify UI

## The Problem

The `netlify.toml` file can't disable plugins - you need to do it in the Netlify UI.

---

## ✅ How to Disable the Plugin

### Step-by-Step:

1. **Go to your Netlify site dashboard**
2. Click **"Site settings"** (gear icon)
3. In the left sidebar, click **"Build & deploy"**
4. Scroll down to **"Build plugins"** section
5. Find **"@netlify/angular-runtime"** in the list
6. Click the **"Remove"** button or toggle to disable it
7. Click **"Save"** or it auto-saves

---

## ✅ Alternative: Change Runtime

Instead of disabling the plugin, you can change the runtime:

1. Go to **"Build & deploy"** → **"Build settings"**
2. Find **"Runtime"** dropdown
3. Change from **"Angular"** to **"Node.js"** or **"None"**
4. This will remove the Angular runtime plugin
5. Save

---

## 🎯 Recommended: Change Runtime to None

1. **Site settings** → **"Build & deploy"** → **"Build settings"**
2. Find **"Runtime"** field
3. Change from **"Angular"** to **"None"** (or remove it)
4. Save

This removes the Angular runtime plugin entirely.

---

## ✅ After Disabling

Your settings should be:
- **Base directory**: `frontend`
- **Runtime**: `None` (or removed)
- **Build command**: `npm install && npm run build`
- **Publish directory**: `dist/stockr`

---

**Disable the Angular runtime plugin in the UI and redeploy!** 🚀


