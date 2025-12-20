# 🐳 Render Setup with Docker Runtime

Since you're using **Docker** as the runtime, here's the correct configuration:

---

## ✅ Configuration for Docker Runtime

### On Render Configuration Page:

1. **Name**: `stockr-backend` (or keep "STOCKR")

2. **Language**: `Docker` ✅ (You selected this - correct!)

3. **Branch**: `main` ✅

4. **Region**: `Virginia (US East)` (or your preference) ✅

5. **Root Directory**: 
   ```
   backend
   ```
   ⚠️ **Important!** This tells Render where your Dockerfile is.

6. **Build Command**: 
   ```
   (Leave empty - Docker will build using Dockerfile)
   ```
   OR if Render requires something:
   ```
   docker build -t stockr-backend .
   ```

7. **Start Command**: 
   ```
   (Leave empty - Docker will run the container automatically)
   ```
   OR if Render requires something:
   ```
   docker run -p $PORT:8080 stockr-backend
   ```

   **Note**: With Docker, Render usually handles this automatically based on the Dockerfile!

8. **Instance Type**: `Free` ✅

9. **Environment Variables**: ⚠️ **Still add these!**
   - `ConnectionStrings__DefaultConnection` = Your Supabase connection string
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `PORT` = (Render sets this automatically, but you can also set it)

---

## 🎯 What Happens with Docker

When you use Docker runtime on Render:

1. Render finds your `Dockerfile` in the `backend` directory
2. It builds the Docker image automatically
3. It runs the container and exposes it on `$PORT`
4. The Dockerfile I created already handles the .NET build and run

---

## 📝 Two Options

### Option 1: Let Render Auto-Detect (Recommended)

**Build Command**: (Leave empty or remove the Python command)

**Start Command**: (Leave empty or remove the Python command)

Render will automatically use your Dockerfile!

### Option 2: Manual Docker Commands

If Render requires commands:

**Build Command**:
```
docker build -t stockr-backend .
```

**Start Command**:
```
docker run -p $PORT:8080 -e ConnectionStrings__DefaultConnection="${ConnectionStrings__DefaultConnection}" stockr-backend
```

---

## ✅ Quick Checklist for Docker Setup

- [ ] **Language**: Docker ✅
- [ ] **Root Directory**: `backend` ⚠️
- [ ] **Build Command**: Empty (or docker build command)
- [ ] **Start Command**: Empty (or docker run command)
- [ ] **Dockerfile exists**: ✅ (I created it in `backend/Dockerfile`)
- [ ] **Environment Variables**: Add your connection string

---

## 🚀 After Setup

1. Make sure your Dockerfile is committed to GitHub (I've created it in `backend/Dockerfile`)
2. Click "Deploy web service"
3. Render will:
   - Find the Dockerfile in the `backend` directory
   - Build the Docker image
   - Run the container
   - Expose it on the assigned port

---

## 🐛 If It Fails

If deployment fails, check:

1. **Dockerfile location**: Should be in `backend/Dockerfile` (relative to repo root)
2. **Root Directory**: Must be `backend`
3. **Environment Variables**: Connection string must be set
4. **Logs**: Check Render logs for specific error messages

---

## 💡 Why Docker?

Using Docker is actually great because:
- ✅ Works with any language/framework
- ✅ Consistent environment
- ✅ Easy to debug locally
- ✅ Render has excellent Docker support

The Dockerfile I created will:
- Build your .NET application
- Create a production-ready image
- Run it efficiently

---

**Ready to deploy?** Make sure the Dockerfile is in your repo, then click "Deploy web service"!

