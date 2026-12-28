# ColdWatch — Setup & Run Guide (Windows)


## Step 1: Check & Install Required Tools

You need three tools installed on Windows:
1. **Git** (to download the code from GitHub)
2. **.NET 8 SDK** (to build and run the C# backend)
3. **Docker Desktop** (to run the PostgreSQL 16 database)

Run this command first to check what you already have:

```powershell
git --version
dotnet --version
docker --version
```

If any of them says *"is not recognized as the name of a cmdlet..."*, follow its install section below. If all three print version numbers (and `dotnet --version` starts with `8.0.`), skip straight to **Step 2**.

---

### 1A. Install Git (if missing)

**Option 1 — PowerShell (fastest):**
```powershell
winget install --id Git.Git -e --source winget
```

**Option 2 — Website installer:**
1. Download Git from https://git-scm.com/download/win
2. Run the installer and keep all default options (just click **Next** until **Install**).

After installing, **close and reopen PowerShell**, then verify:
```powershell
git --version
```

---

### 1B. Install .NET 8 SDK (if missing or not `8.0.x`)

> **Important:** Make sure you install the **.NET 8.0 SDK** (not just the Runtime).

**Option 1 — PowerShell via winget (recommended):**
```powershell
winget install Microsoft.DotNet.SDK.8
```

**Option 2 — Website installer:**
1. Go to https://dotnet.microsoft.com/en-us/download/dotnet/8.0
2. Under **SDK 8.0.x**, download **Windows x64 Installer** and run it.

**Option 3 — No-admin PowerShell script (if winget/installer asks for admin rights):**
```powershell
Invoke-WebRequest -Uri "https://dot.net/v1/dotnet-install.ps1" -OutFile "$env:TEMP\dotnet-install.ps1"
& "$env:TEMP\dotnet-install.ps1" -Channel 8.0 -InstallDir "$env:USERPROFILE\.dotnet"
[Environment]::SetEnvironmentVariable("Path", $env:Path + ";$env:USERPROFILE\.dotnet", "User")
```

After installing (any option), **close and reopen PowerShell**, then verify:
```powershell
dotnet --version
```
You should see something like `8.0.4xx`.

---

### 1C. Install Docker Desktop (if missing)

**Option 1 — Website installer (recommended for beginners):**
1. Download **Docker Desktop for Windows** from https://www.docker.com/products/docker-desktop/
2. Run the installer and keep **Use WSL 2 instead of Hyper-V** checked.
3. Restart your PC if the installer asks you to.

**Option 2 — PowerShell via winget:**
```powershell
winget install Docker.DockerDesktop
```

After installing:
1. Open **Docker Desktop** from the Start Menu.
2. Accept the terms (you can click **Skip** if it asks you to sign in).
3. Wait until the bottom-left corner of Docker Desktop says **Engine running** (green icon).
4. In PowerShell, verify:
```powershell
docker --version
```

*(Note: For future frontend work inside `/frontend`, you will also need **Node.js LTS** from https://nodejs.org/. You do not need it yet to run the backend.)*

---

## Step 2: Clone the Repository

Choose a folder where you keep your coding projects (for example `D:\` or `C:\Projects`), then clone the repository and move into it:

```powershell
cd D:\
git clone https://github.com/suleman-badar/Cold-Watch.git
cd Cold-Watch
```

Verify you are in the right folder:
```powershell
dir
```
You should see `backend`, `docs`, `frontend`, `docker-compose.yml`, and `README.md`.

---

## Step 3: Start Docker Desktop & the PostgreSQL Database

1. Make sure **Docker Desktop** is open and running.
   You can check from PowerShell:
   ```powershell
   docker info --format '{{.ServerVersion}}'
   ```
   - If it prints a version number (like `29.x.x`), Docker is ready.
   - If you get an error saying it *failed to connect to the docker API*, open **Docker Desktop** from the Start Menu, wait ~20 seconds until it says **Engine running**, and run `docker info` again.

2. Start the PostgreSQL 16 database container:
   ```powershell
   docker compose up -d
   ```
   *(The first time you run this, Docker will download the `postgres:16-alpine` image — this takes 30–60 seconds.)*

3. Confirm the database container is **healthy**:
   ```powershell
   docker ps --filter name=coldwatch-postgres
   ```
   Wait a few seconds if it says `(health: starting)` until it says **`Up ... (healthy)`**.

   For reference, Docker automatically creates the database using the settings in `docker-compose.yml`:
   - **Host:** `localhost`
   - **Port:** `5432`
   - **Database:** `coldwatch_db`
   - **Username:** `coldwatch`
   - **Password:** `coldwatch_dev_pw`

---

## Step 4: Restore, Build, and Test the Backend

Run these three commands from the root `Cold-Watch` folder:

1. **Download NuGet packages:**
   ```powershell
   dotnet restore backend/ColdWatch.sln
   ```

2. **Compile the solution:**
   ```powershell
   dotnet build backend/ColdWatch.sln --no-restore
   ```
   You should see: `Build succeeded. 0 Warning(s), 0 Error(s)`.

3. **Run the unit tests:**
   ```powershell
   dotnet test backend/ColdWatch.sln --no-build
   ```
   You should see: `Passed! - Failed: 0`.

---

## Step 5: Run the ColdWatch API

Start the backend server:

```powershell
dotnet run --project backend/src/ColdWatch.Api --no-build --launch-profile http
```

What happens automatically when you run this:
- **DbUp** connects to PostgreSQL and applies all database migrations.
- The ASP.NET Core server starts listening on **`http://localhost:5057`**.
- Keep this PowerShell window open while you use the app!

---

## Step 6: Verify the App Is Working

Open your browser and visit:

1. **Health Check:** http://localhost:5057/api/v1/health
   You should see:
   ```json
   {"status":"ok","database":"connected"}
   ```

2. **Swagger UI (API Documentation & Tester):** http://localhost:5057/swagger
   You should see the **ColdWatch API v1** interactive page where you can test endpoints directly.

*(You can also test from a second PowerShell window:)*
```powershell
Invoke-RestMethod -Uri "http://localhost:5057/api/v1/health"
```

---

## Daily Startup (After First-Time Setup)

Once you have already installed the tools and cloned the repo, starting the app on another day only takes 3 steps:

1. Open **Docker Desktop** and wait for it to show **Engine running**.
2. Open PowerShell inside `Cold-Watch` and start the database:
   ```powershell
   docker compose up -d
   ```
3. Run the API:
   ```powershell
   dotnet run --project backend/src/ColdWatch.Api --launch-profile http
   ```

### How to Stop Everything
- To stop the API: press **`Ctrl + C`** in the PowerShell window running `dotnet run`.
- To stop the PostgreSQL container (keeps your data saved):
  ```powershell
  docker compose stop
  ```

---

## Troubleshooting Common Issues

### 1. `'dotnet' is not recognized` (or `'git'` / `'docker'`)
- Close **all** PowerShell windows and open a fresh one (Windows only reloads `PATH` in new terminals).
- If you installed .NET via the `dotnet-install.ps1` script, make sure `C:\Users\<YourUsername>\.dotnet` is in your User PATH, or run it directly with `& "$env:USERPROFILE\.dotnet\dotnet.exe"`.

### 2. `failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine`
- **Docker Desktop is not running.** Open **Docker Desktop** from the Start Menu and wait until the bottom-left status says **Engine running**, then retry `docker compose up -d`.

### 3. `NpgsqlException: Failed to connect to 127.0.0.1:5432`
- The PostgreSQL container is not running yet (or still starting up).
- Run `docker compose up -d` and wait until `docker ps` shows `coldwatch-postgres` as `(healthy)`, then run `dotnet run` again.

### 4. `Bind for 0.0.0.0:5432 failed: port is already allocated`
- You already have another PostgreSQL service running on port `5432`.
- Open **Services** (`services.msc`), stop the local `postgresql` service (if you don't need it), and re-run `docker compose up -d`.

### 5. `WSL 2 installation is incomplete` when starting Docker Desktop
- Open PowerShell **as Administrator**, run:
  ```powershell
  wsl --install
  ```
- Restart your PC, then open Docker Desktop again.

### 6. `running scripts is disabled on this system` in PowerShell
- If PowerShell blocks running `.ps1` scripts (such as `dotnet-install.ps1`), run:
  ```powershell
  Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned
  ```
  Then retry the command.
