# 🔐 Supabase IP Whitelist for Render

## What are these IP addresses?

The IP ranges you see:
- `74.220.49.0/24`
- `74.220.57.0/24`

These are **Render's outbound IP address ranges**. When your backend on Render connects to Supabase, it comes from these IP addresses.

---

## Do you need them?

**It depends** - only if Supabase has IP restrictions enabled.

---

## How to Check & Configure

### Step 1: Check if Supabase has IP restrictions

1. Go to your **Supabase Dashboard**
2. Click on your project
3. Go to **Settings** (gear icon) → **Database**
4. Look for **"Connection Pooling"** or **"Network Restrictions"** section
5. Check if **"Restrict connections to specific IP addresses"** is enabled

### Step 2: If IP restrictions are enabled

Add Render's IP ranges to Supabase:

1. In Supabase dashboard → Settings → Database
2. Find **"Allowed IP addresses"** or **"Network Access"**
3. Add these IP ranges:
   ```
   74.220.49.0/24
   74.220.57.0/24
   ```
4. Save the changes

### Step 3: If IP restrictions are NOT enabled

**You don't need to do anything!** Supabase will accept connections from anywhere, including Render.

---

## How to Find More Render IP Ranges

If you need more complete IP ranges, check:
- Render documentation for their IP ranges
- Or contact Render support

The ones you have (`74.220.49.0/24` and `74.220.57.0/24`) should cover most deployments in the US East region.

---

## Alternative: Disable IP Restrictions (Not Recommended)

If you want to allow connections from anywhere:
- Go to Supabase → Settings → Database
- Disable IP restrictions

⚠️ **Security Note**: Allowing all IPs is less secure but simpler for development. For production, use IP whitelisting.

---

## Quick Test

After configuring IP whitelist (if needed):

1. Deploy your backend to Render
2. Check Render logs for database connection errors
3. If connection succeeds → IP whitelist is working!
4. If connection fails → double-check IP ranges are added correctly

---

## Summary

- **If Supabase has IP restrictions**: ✅ Yes, add these IP ranges
- **If Supabase has NO IP restrictions**: ❌ No, you don't need them
- **For production**: ✅ Recommended to use IP whitelisting for security

