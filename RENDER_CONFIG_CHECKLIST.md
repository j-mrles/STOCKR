# ✅ Render Configuration Checklist

Here's exactly what to fill in on the Render web service configuration page:

---

## 📝 Configuration Values

### 1. **Name**
```
stockr-backend
```
(Or keep "STOCKR" if you prefer)

### 2. **Language** ⚠️ IMPORTANT - CHANGE THIS!
```
Remove "Python 3" and select "Docker" or leave blank
```
**OR** If .NET is available, select that. If not, choose **"Docker"** - Render will detect .NET from your code.

### 3. **Branch**
```
main
```
✅ This is correct - keep it

### 4. **Region**
```
Virginia (US East) - OR choose closest to you
```
✅ This is fine - keep it or change to your preference

### 5. **Root Directory** ⚠️ IMPORTANT!
```
backend
```
**This is critical!** Your .NET code is in the `backend` folder.

### 6. **Build Command** ⚠️ CHANGE THIS!
**Remove:** `pip install -r requirements.txt`

**Replace with:**
```
dotnet restore && dotnet build -c Release
```

### 7. **Start Command** ⚠️ CHANGE THIS!
**Remove:** `gunicorn your_application.wsgi`

**Replace with:**
```
cd src/Stockr.Api && dotnet run --urls http://0.0.0.0:$PORT -c Release
```

### 8. **Instance Type**
```
Free
```
✅ Keep this for now (you can upgrade later)

### 9. **Environment Variables** ⚠️ ADD THESE!

Click "Add Environment Variable" and add these two:

**Variable 1:**
- **NAME**: `ConnectionStrings__DefaultConnection`
- **VALUE**: Your Supabase connection string
  - Example: `Host=db.xxxxx.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=your-password;SSL Mode=Require;`

**Variable 2:**
- **NAME**: `ASPNETCORE_ENVIRONMENT`
- **VALUE**: `Production`

**Variable 3 (Optional - add after frontend deployment):**
- **NAME**: `FrontendUrl`
- **VALUE**: (Leave empty for now, add after frontend is deployed)

---

## 🎯 Quick Copy-Paste Values

Copy these directly into the form:

### Build Command:
```bash
dotnet restore && dotnet build -c Release
```

### Start Command:
```bash
cd src/Stockr.Api && dotnet run --urls http://0.0.0.0:$PORT -c Release
```

### Root Directory:
```
backend
```

---

## ⚠️ Common Mistakes to Avoid

1. ❌ Don't leave Python commands - replace with .NET commands
2. ❌ Don't forget Root Directory - must be `backend`
3. ❌ Don't forget `$PORT` in start command - Render requires this
4. ❌ Don't commit connection string - use environment variable
5. ❌ Don't use `localhost` in start command - use `0.0.0.0`

---

## ✅ Final Check Before Deploying

Before clicking "Deploy web service", verify:

- [ ] Root Directory is `backend`
- [ ] Build Command is `.NET` command (not Python)
- [ ] Start Command uses `$PORT` and `0.0.0.0`
- [ ] Environment variables are added (ConnectionStrings__DefaultConnection)
- [ ] Instance Type is selected (Free is fine)

---

## 🚀 After Configuration

1. Click **"Deploy web service"** at the bottom
2. Wait 2-5 minutes for deployment
3. Check logs for any errors
4. Visit your service URL to test

---

## 🐛 If It Still Shows Python

If Render keeps defaulting to Python, try:

1. **Option 1**: Select "Docker" as runtime - Render will detect .NET from your code
2. **Option 2**: Clear the language field and manually enter build/start commands
3. **Option 3**: Create a `render.yaml` file in your repo root (I've already created one in `backend/render.yaml`)

The build and start commands are the most important - as long as those are correct, it should work!

