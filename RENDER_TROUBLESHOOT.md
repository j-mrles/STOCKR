# 🐛 Render Troubleshooting Guide

## What to Check

### 1. Get the Exact Error
- Go to Render dashboard → Your service → **"Logs"** tab
- Scroll to the bottom to see the latest error
- Copy the full error message

---

## Common Errors & Fixes

### Error: "failed to read dockerfile"
- ✅ Check **Dockerfile Path** is `Dockerfile` (not `backend/Dockerfile`)
- ✅ Check **Root Directory** is `backend`
- ✅ Check **Docker Build Context** is `.` or empty

### Error: "COPY failed: file not found"
- ✅ Make sure `Stockr.sln` exists in `backend/` folder
- ✅ Make sure all `.csproj` files exist
- ✅ Commit and push all files to GitHub

### Error: "dotnet restore failed"
- ✅ Check if solution file path is correct
- ✅ Verify all project references are correct

### Error: "Cannot find assembly" or build errors
- ✅ Check project references in `.csproj` files
- ✅ Verify all dependencies are listed

---

## Alternative: Skip Docker, Use Native .NET

If Docker keeps failing, we can try **Native .NET** runtime instead:

1. Change **Runtime** from "Docker" to "Native" or clear it
2. Set these commands manually:
   - **Build Command**: `dotnet restore && dotnet build -c Release`
   - **Start Command**: `cd src/Stockr.Api && dotnet run --urls http://0.0.0.0:$PORT -c Release`

But first, let's see the actual error!

---

## What I Need From You

**Please share**:
1. The **exact error message** from the Logs tab
2. Or a screenshot of the error

This will help me fix it precisely! 🔍


