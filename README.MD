# Zapret2launcher


[![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11-blue)](https://github.com/bol-van/zapret2)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)


A simple WPF front-end for **[bol-van/zapret2](https://github.com/bol-van/zapret2)** — a DPI bypass tool for Windows.


`zapret2launcher` wraps `winws2.exe` into a GUI: pick services, test connectivity, start/stop the engine, auto-pick a working strategy, and update binaries/Lua files from GitHub.


---


## ✨ Features


- 🖥️ **WPF GUI** — services in a table, live log, status indicator.
- 🎯 **Per-service strategies** — each service (YouTube, Discord, Telegram, …) has its own list of strategies, tried in order until one works.
- 🔄 **Auto strategy picker** — if a service is unreachable, the launcher rotates strategies for it until one passes the connectivity check.
- 🔒 **Strategy locking** — the working strategy is remembered per service and saved to `services.json`.
- 🌐 **Connectivity checks** — ping + HTTP(S) for selected services, no engine start required.
- 📥 **One-click update** — downloads `winws2.exe`, `cygwin1.dll`, `WinDivert*.dll/sys` from the latest GitHub release, plus `lua/`, `files/`, `init.d/windivert.filter.examples/` from `master`.
- 🧰 **Built-in service catalog** — YouTube, Discord, Telegram, X (Twitter), Instagram, Facebook, GitHub, Rutracker, VK, WhatsApp, Twitch, Spotify, Reddit, Steam, Proton, SoundCloud, Medium, Patreon, Dropbox, Cloudflare, Wikipedia, Browser.
- 📝 **Diagnostic log** — written to `%LOCALAPPDATA%\Zapret2Launcher\logs\`.
- 🧩 **Editable config** — `config/services.json` — add domains, strategies, check URLs.
- 🎨 **Minimal, clean UI** — no clutter, rounded buttons, monospaced log.


---


## 📦 Requirements


- **Windows 10 / 11** (x64)
- **[.NET Desktop Runtime 8.0](https://dotnet.microsoft.com/download/dotnet/8.0)** — `Microsoft.WindowsDesktop.App 8.0.x`
- **Administrator rights** — required by WinDivert and `winws2.exe` (manifest requests UAC).


---


## 🚀 RUN EASY

Download zapret2launcher_1.0.3.rar
https://github.com/Skyrllex/Zapret2Launcher/releases


## 🚀 Getting started


### 1. Build


```powershell
git clone https://github.com/skyrllex/zapret2launcher.git
cd zapret2launcher
dotnet build -c Release
```


Or open `Zapret2Launcher.sln` in **Visual Studio 2022** and build.


Binary: `bin\Release\net8.0-windows\zapret2launcher.exe`.


### 2. Run


Right-click `zapret2launcher.exe` → **Run as administrator** (or accept the UAC prompt).


On first launch the launcher creates:


```
config\services.json     ← editable catalog
zapret2\                 ← runtime folder (filled by "Update from GitHub")
```


### 3. Update from GitHub


Click **"Обновить из GitHub" / "Update from GitHub"**.


The updater downloads:


- latest Windows release zip → `zapret2\windows-x86_64\` (`winws2.exe`, `cygwin1.dll`, `WinDivert.dll`, `WinDivert64.sys`);
- `lua/`, `files/`, `init.d/windivert.filter.examples/` from `master` → `zapret2\lua\`, `zapret2\files\`, `zapret2\init.d\...`;
- copies `init.d\windivert.filter.examples\*` → `zapret2\windivert.filter\`.


> ⚠️ **GitHub API rate limit.** Without a token, `api.github.com` allows only 60 requests/hour. The updater uses `raw.githubusercontent.com` for file downloads (no limit), but `releases/latest` and `git/trees` still count.  
> If you hit `403 rate limit exceeded`, either wait an hour or set a token:
> ```powershell
> $env:GITHUB_TOKEN = "ghp_xxxxxxxxxxxxxxxxxxxx"
> .\zapret2launcher.exe
> ```


### 4. Pick services and start


1. Tick the services you need (or **"Выбрать все" / "Select all"**).
2. Click **"Проверить" / "Check"** — see status and latency.
3. Click **"Старт" / "Start"** — launches `winws2.exe` with default strategies.
4. If something is unreachable — click **"Автоподбор" / "Auto-pick"** — the launcher rotates strategies until it finds a working one for each service.
5. **"Стоп" / "Stop"** — stops `winws2.exe`.
6. **"Открыть лог" / "Open log"** — opens the log folder.


---


## 🧠 How it works


```
zapret2launcher  ──►  winws2.exe  ──►  WinDivert.dll/sys  ──►  kernel
        │
        └── config/services.json  (domains + strategies)
        └── zapret2/lua/*.lua     (DPI attack scripts)
        └── zapret2/files/fake/*  (fake ClientHello / QUIC blobs)
        └── zapret2/windivert.filter/*  (kernel-side partial filters)
```


- **`services.json`** — catalog: services (domains, check URLs, ping hosts), strategy pool, selected strategies, selected services.
- **`WinwsBuilder`** — builds `winws2.exe` arguments from the selected services and their current strategies.
- **`WinwsRunner`** — spawns `winws2.exe` (with UAC fallback), reads stdout/stderr into the log.
- **`ConnectivityTester`** — ping + HTTP(S) checks.
- **`StrategyRotator`** — rotates strategies for unreachable services.
- **`RepoUpdater`** — downloads binaries and Lua/files from GitHub.


### Strategy lifecycle


1. `winws2.exe` starts with default strategies (saved in `selected`, or the first in the list).
2. Each selected service is checked (ping + HTTP).
3. Unreachable services are moved to the next strategy; the engine restarts.
4. The first working strategy is **locked** (`selected[service] = strategy`) and saved.
5. Next launch uses the locked strategy; if it stops working — the lock is dropped and the rotation resumes.


---


## ⚙️ Configuration (`config/services.json`)


Key fields:


| Field | Description |
|---|---|
| `zapretDir` | Path to the `zapret2` runtime folder (empty = `AppContext.BaseDirectory\zapret2`) |
| `winwsExe` | Relative path to `winws2.exe` (e.g. `windows-x86_64\winws2.exe`) |
| `strategies` | Strategy pool: `name → { profiles }` |
| `services` | Services: `domains`, `pingHosts`, `checkUrls`, `wfRawParts`, `strategies` (list of names) |
| `selected` | `service → strategy` — locked working strategies |
| `selectedServices` | Ticked services (persisted between launches) |
| `sniDonors` | Donor domains for SNI spoofing (not bypass targets) |


### Adding a service


Edit `services.json`, add:


```json
"myservice": {
  "domains": ["myservice.com", "cdn.myservice.com"],
  "pingHosts": ["myservice.com"],
  "checkUrls": ["https://myservice.com/"],
  "wfRawParts": [],
  "extraTcpOut": [],
  "strategies": ["tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit"]
}
```


### Adding a strategy


Add to `strategies`:


```json
"my-strategy": {
  "name": "my-strategy",
  "profiles": [
    {
      "filter": "--filter-tcp=443 --filter-l7=tls",
      "hostlist": true,
      "body": [
        "--out-range=-d10",
        "--payload=tls_client_hello",
        "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6",
        "--lua-desync=multisplit:pos=1"
      ]
    }
  ]
}
```


Then reference it by name in `service.strategies`.


---


## 🧯 Troubleshooting


### `winws2` exits with code 1 immediately


- Make sure `cygwin1.dll` is next to `winws2.exe` (`zapret2\windows-x86_64\`).
- Make sure `WinDivert.dll` and `WinDivert64.sys` are there too.
- Run as **administrator**.
- Check `--debug` log: `%LOCALAPPDATA%\Zapret2Launcher\logs\`.


### `could not read windivert.filter\...`


- `zapret2\windivert.filter\` must contain `*.txt` files.
- Click **"Update from GitHub"** — it copies them from `init.d\windivert.filter.examples\`.
- If missing — copy manually from `zapret2\init.d\windivert.filter.examples\`.


### `Invalid port filter : 443 --filter-l7=tls`


- `WinwsBuilder` must split `filter` by space — each `--filter-*` must be a **separate** argument. Check `WinwsBuilder.Build`.


### `bad identifier 'quic_google=@C'`


- `--blob` syntax is `--blob=name:@path` (colon, not `=`).
- Use relative paths (`files\fake\quic_initial_www_google_com.bin`), because `winws2.exe` runs with `WorkingDirectory = zapret2`.


### `cannot access file '...\files\quic...'`


- Blobs live in `files\fake\`, not in `files\`.
- Example: `files\fake\quic_initial_www_google_com.bin`.


### `403 rate limit exceeded`


- GitHub API limit (60 req/hour without token). Wait an hour or set `GITHUB_TOKEN` env variable.


### `WinDivert.dll` not found / UAC rejected


- Accept UAC (the launcher requests elevation via `Verb = "runas"`).
- If the user rejects UAC → `OperationCanceledException`, status shows `Остановлен (UAC отклонён)`.
- Antivirus may block WinDivert — add `zapret2\` to exclusions.


---


## 🧪 Build from source


```powershell
# .NET SDK 8.0 required
dotnet restore
dotnet build -c Release
dotnet run -c Release
```


`winws2.exe` itself is **not** built here — it comes from the [bol-van/zapret2](https://github.com/bol-van/zapret2) release. Build instructions for it are in [their manual](https://github.com/bol-van/zapret2/blob/master/docs/manual.en.md).


---


## 📁 Project structure


```
Zapret2Launcher/
├── Zapret2Launcher.csproj
├── app.manifest
├── icon.ico
├── App.xaml / App.xaml.cs
├── Converters.cs
├── MainWindow.xaml / MainWindow.xaml.cs
├── Services/
│   ├── Catalog.cs
│   ├── WinwsBuilder.cs
│   ├── WinwsRunner.cs
│   ├── ConnectivityTester.cs
│   ├── RepoUpdater.cs
│   ├── StrategyRotator.cs
│   ├── ZapretLocator.cs
│   └── Log.cs
└── ViewModels/
    ├── ServiceVm.cs
    └── MainVm.cs
```


---


## 🤝 Credits


- **bol-van** — author of **[zapret2](https://github.com/bol-van/zapret2)**. Without his work this launcher would be pointless. Huge thanks! 🙏
- **WinDivert** — [reqrypt.org](https://reqrypt.org/windivert.html) — kernel-mode packet interception.
- **Cygwin / LuaJIT** — runtime for `winws2.exe`.


---


## ⚠️ Disclaimer


`zapret2launcher` is a **third-party GUI wrapper**. It does not bypass DPI itself — it only drives `winws2.exe` from `bol-van/zapret2`.  
Use it at your own risk. Bypassing DPI may violate your ISP's terms of service or local laws. The author of this launcher is not responsible for any consequences.


---


## 📜 License


MIT — see [LICENSE](LICENSE).


---


## 👤 Author


Made with ❤️ by **[@skyrllex](https://github.com/skyrllex)**


---

