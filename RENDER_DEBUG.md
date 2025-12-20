# 🐛 Render Deployment Debug Guide

## Check the Logs First!

**Most Important**: Click on the **"Logs"** tab in Render dashboard to see the exact error message.

---

## Common Build Failures & Fixes

### 1. Docker Build Failure

**Error**: `COPY failed: file not found` or `stat /var/lib/docker/tmp/...: no such file or directory`

**Fix**: The Dockerfile expects files in specific locations. Since Root Directory is `backend`, the paths should be correct, but let's verify.

**Check**:
- Root Directory is set to `backend`
- Dockerfile Path is `backend/Dockerfile` (or just `Dockerfile` if root is backend)
- All `.csproj` files exist in the expected locations

### 2. Port Configuration Issue

**Error**: `Failed to bind to address` or port-related errors

**Fix**: Updated Dockerfile to use PORT environment variable. Render sets this automatically.

### 3. Missing Solution File

**Error**: `Could not find solution file` or project reference errors

**Check**: Make sure `Stockr.sln` exists in the `backend` folder.

---

## Steps to Debug

1. **Check Logs Tab**:
   - Look for the exact error message
   - Check what step failed (build, restore, publish, etc.)

2. **Verify File Structure**:
   - Dockerfile should be in `backend/Dockerfile`
   - Solution file should be in `backend/Stockr.sln`
   - All projects should be in `backend/src/`

3. **Check Environment Variables**:
   - `ConnectionStrings__DefaultConnection` is set
   - `ASPNETCORE_ENVIRONMENT` is set to `Production`

4. **Try Manual Build Locally** (optional):
   ```bash
   cd backend
   docker build -t stockr-test .
   ```

---

## Quick Fixes to Try

### Option 1: Simplified Dockerfile

If the current Dockerfile fails, we can simplify it. But first, check the logs to see the exact error.

### Option 2: Check Root Directory

Make sure:
- **Root Directory** = `backend`
- **Dockerfile Path** = `Dockerfile` (since root is backend, path is relative to backend)

### Option 3: Verify All Files Committed

Make sure all files are committed to GitHub:
- `backend/Dockerfile`
- `backend/Stockr.sln`
- All `.csproj` files
- Source code files

---

## What to Share for Help

If you need help, share:
1. The exact error from the **Logs** tab
2. Your current Render configuration:
   - Root Directory
   - Dockerfile Path
   - Build Command (if any)
   - Start Command (if any)

---

**Next Step**: Click on the **"Logs"** tab in Render and share the error message you see!

