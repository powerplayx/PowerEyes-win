# PowerEyes

**See every device on your LAN.** PowerEyes is a native Windows desktop app that discovers live hosts on your local network and tells you what they are: IP and MAC address, manufacturer, host names, operating system, device type, open services and web interfaces.

![PowerEyes LAN device scanner](docs/screenshot.png)

PowerEyes is available as a single portable executable and as a per-user MSI installer. There is no account, no cloud service and no telemetry. It works on Windows 10 and Windows 11 (64-bit) and uses the .NET Framework 4.8 that ships with those versions of Windows.

**Download:** [latest GitHub release](https://github.com/powerplayx/PowerEyes-win/releases/latest) · [source on GitHub](https://github.com/powerplayx/PowerEyes-win)

---

## Quick start

1. Install with [`dist\PowerEyes-Setup.msi`](dist/PowerEyes-Setup.msi), or run the portable [`dist\PowerEyes.exe`](dist/PowerEyes.exe) directly.
2. PowerEyes picks your active network adapter and starts scanning its subnet automatically.
3. Watch devices appear in the inventory. When the scan finishes, select any device to inspect its full record.
4. Use **Export** to save a CSV, JSON or HTML report.
5. Click the sun/moon button in the top bar (or press `Ctrl+T`) to switch between the dark and light themes.

No administrator rights are needed: the MSI installs for the current user under `%LOCALAPPDATA%\Programs\PowerEyes` with Start Menu and desktop shortcuts, and the portable exe simply runs from wherever you put it. The binaries are unsigned, so Windows SmartScreen may show a "Windows protected your PC" prompt on first launch; choose **More info → Run anyway**.

> The app is designed for the network you are connected to. Only scan networks you own or are authorized to assess.

### Dark and light themes

PowerEyes ships with matching **dark** and **light** appearances. The theme button lives in the top bar next to **About**; `Ctrl+T` does the same. Switching repaints the main window, sidebar, radar, inventory, inspector, pop-up menus and About dialog, and asks Windows to repaint the native title bar in the matching style. Windows 10 systems that do not support the dark title-bar attribute simply keep their normal title bar.

Your choice is saved in `%APPDATA%\PowerEyes\settings.ini` and restored on the next launch.

![PowerEyes light theme](docs/screenshot-light.png)

---

## What it finds

| Area | Details |
|---|---|
| **Host discovery** | ARP sweep plus ICMP echo for every address in the target range, with per-host concurrency and a dedicated ARP worker pool so Wi-Fi devices that block ping are still found. |
| **MAC vendor** | Offline lookup in the bundled IEEE registry extract: **54,795** prefixes from the MA-L (24-bit), MA-M (28-bit) and MA-S (36-bit) listings. Locally administered (private/randomized) MACs are labelled as such. |
| **Names** | Reverse DNS, NetBIOS node status (computer name and workgroup), mDNS reverse lookups and service records, and UPnP friendly names. |
| **UPnP / SSDP** | M-SEARCH discovery, device description XML download and parsing for friendly name, manufacturer, model, device class and server. |
| **mDNS / Bonjour** | Browsing for 27 common service types (Google Cast, AirPlay, IPP, SMB, SSH, HomeKit, Matter, Android TV Remote, ESPHome, KDE Connect and more). |
| **Open services** | Deep scan checks 40 common TCP ports; quick scan checks 15. Service banners are grabbed for SSH/FTP/SMTP-style ports, and HTTP/HTTPS servers are asked for their page title and `Server` header (with certificate validation disabled for local devices, as is normal for a LAN scanner). |
| **Fingerprinting** | Device-type and OS guesses from ports, TTL, vendor OUI, host names, UPnP descriptions, HTTP banners, mDNS service types and discovery sources. |
| **Results** | Search, category filters, sortable columns, a radar visual, a details inspector with scrollable discovery records and clickable web services, a right-click menu, clipboard copy, and CSV / JSON / HTML export. |
| **Themes** | Dark and light palettes with a theme button and `Ctrl+T`; the choice is persisted between launches. |
| **Installer** | Per-user MSI built with WiX: Start Menu and desktop shortcuts, Add/Remove Programs entry, .NET Framework 4.8 check, no administrator rights required. A portable zip is also produced. |

### Device types and categories

PowerEyes labels devices as combinations such as **Router / Gateway**, **Windows PC**, **Linux PC**, **Mac**, **Android Phone**, **iPhone / iPad**, **Smart TV**, **Streaming Device**, **Game Console**, **Smart Speaker**, **Printer**, **NAS**, **IP Camera**, **Smart Home Device**, **This PC** or **Unknown Device**, mapped to the filter categories **Computers, Mobile, Media, Network, Smart Home, Other**.

Classification is heuristic. A firewall that hides ports, a VPN, Wi-Fi client isolation or a device that simply does not answer mDNS/UPnP can make the guess less specific — or hide the device from any scan.

---

## Using the app

### Scan target

- **Network adapter** — lists active IPv4 adapters with an address. The adapter with a default gateway is selected first.
- **IP range** — accepts:
  - CIDR: `192.168.1.0/24`
  - a range: `192.168.1.1-254` or `192.168.1.10-192.168.1.80`
  - a single address: `192.168.1.1`
- The range must be inside the selected adapter's subnet and is limited to **4,096 addresses** per scan. Larger subnets default to the first 1,024 usable addresses; narrow the range for big networks.
- The line below the range field validates the input live and shows the address count. Invalid input marks the field red and disables scanning.

### Scan options

| Option | Default | Effect |
|---|---|---|
| **Deep scan** | On | 40 TCP ports, service banners, HTTP/HTTPS titles and extended mDNS service browsing. Turn it off for a faster 15-port quick scan. |
| **Resolve names** | On | Reverse DNS, NetBIOS and mDNS reverse lookups. |
| **UPnP / SSDP** | On | Sends SSDP M-SEARCH and reads UPnP device descriptions. |
| **Include this PC** | On | Adds this computer to the inventory when it is inside the scanned range. |

Options, the theme and the last adapter/range are remembered in `%APPDATA%\PowerEyes\settings.ini`.

### Working with results

- **Select a row** to open its details. The inspector keeps the device header fixed; scroll the content area with the mouse wheel, scrollbar, or arrow/Page keys.
- **Search** filters by name, IP, MAC, vendor, type, OS, host names, services, ports and banners. Press `Ctrl+F` to focus it, `Esc` to clear it.
- **Category chips** filter by device category. Click a column header to sort; click again to reverse.
- **Web services** are clickable in the inspector, and **Open Web UI** opens the primary web interface in your default browser. Double-clicking a row or pressing `Enter` does the same.
- **Right-click a row** to open the web interface, copy the IP, MAC or full device record, or export.
- **Export** writes CSV (opens cleanly in Excel), structured JSON, or a standalone dark HTML report with summary cards and service badges.

### Keyboard shortcuts

| Key | Action |
|---|---|
| `F5` | Start a scan, or stop the current one |
| `Esc` | Stop a running scan |
| `Ctrl+F` | Focus search |
| `Ctrl+E` | Export inventory |
| `Ctrl+T` | Switch between dark and light themes |

---

## Export formats

- **CSV** — one row per device with IP, name, type, category, host names, MAC, vendor, OS, latency, TTL, open TCP ports, service details, UPnP fields, HTTP fields, flags, timestamps and discovery sources.
- **JSON** — metadata (`application`, `version`, `generatedAt`, `scanRange`, counts) plus a `devices` array with nested `upnp`, `http` and `services` objects.
- **HTML** — self-contained, always-dark report with no external assets, suitable for attaching to a ticket or audit.

Exports contain host names, MAC addresses and service details from your network; handle them accordingly.

---

## Command line (optional)

The same executable can run a scan without opening the window:

```bat
PowerEyes.exe --scan 192.168.1.0/24 --out inventory.json
PowerEyes.exe --scan 192.168.1.1-120 --out report.html
PowerEyes.exe --scan --adapter Wi-Fi --out lan.csv --quick
PowerEyes.exe --list-adapters
```

Because `PowerEyes.exe` is a GUI-subsystem executable, a console may return to its prompt before the scan ends. Use `start /wait PowerEyes.exe --scan ...` in `cmd.exe`, or `Start-Process .\PowerEyes.exe -ArgumentList '--scan 192.168.1.0/24 --out report.html' -Wait` in PowerShell, when you need to block until the output file exists.

| Option | Meaning |
|---|---|
| `--scan [range]` | Scan the given CIDR, range or single IP. Omit the range (or use `auto`) for the adapter's whole subnet. |
| `--adapter <name\|n>` | Pick an adapter by name substring or 1-based number. |
| `--list-adapters` | Print active IPv4 adapters and exit. |
| `--out <file>` | Write `.json`, `.csv` or `.html` to a file. |
| `--quick` | Use the 15-port quick scan (no extended ports or line banners). |
| `--no-names`, `--no-upnp`, `--no-local` | Disable name resolution, UPnP/SSDP or inclusion of this PC. |
| `--help`, `--version` | Print help or the version. |

**Exit codes:** `0` success, `1` scan was stopped, `2` invalid arguments/range or no adapter.

---

## Build from source

Requirements: Windows 10/11 with .NET Framework 4.8 (the `csc.exe` compiler is part of Windows). No Visual Studio, NuGet packages or internet access are needed.

```bat
build.cmd
```

or from PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The build compiles `src\*.cs` with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` into `dist\PowerEyes.exe`, embedding:

- `resources\powereyes.ico` — application icon
- `resources\app.manifest` — DPI awareness and Windows compatibility
- `resources\vendor.tsv.gz` — compressed offline MAC vendor table

It also generates `artifacts\VersionInfo.cs` and a versioned `artifacts\app.manifest`, then writes `dist\PowerEyes-<version>-win64.zip` with the executable, this README, the license and the screenshots.

### Building the MSI installer

```bat
build-msi.cmd
```

or from PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-msi.ps1
```

By default this runs `build.ps1` first (so a new build number and version are produced), then compiles `installer\PowerEyes.wxs` with WiX Toolset 3.14 and writes:

- `dist\PowerEyes-<version>-x64.msi` — versioned installer
- `dist\PowerEyes-Setup.msi` — copy of the same installer under a stable name

The MSI installs for the current user under `%LOCALAPPDATA%\Programs\PowerEyes`, adds Start Menu and desktop shortcuts, registers PowerEyes in Settings → Apps, and checks for .NET Framework 4.8 before installing. Uninstall it from Settings → Apps or with `msiexec /x PowerEyes-Setup.msi`.

WiX 3.14 is not required beforehand: `build-msi.ps1` downloads the official WiX binaries into `build\wix` on first use. Pass `-SkipAppBuild` to package the existing `dist\PowerEyes.exe` without rebuilding the app, or `-NoIncrement` to rebuild the current version instead of advancing it.

Installer branding (`installer\banner.bmp`, `installer\dialog.bmp`) is generated by `python tools\make_installer_art.py`; `installer\License.rtf` is shown in the setup wizard.

### Versioning

`version.json` stores the latest build number. Every successful normal build increments it, and the app version follows:

```
version = 1.2 + build / 100      (shown with two decimals)
```

| Build | Version |
|---:|---:|
| 1 | 1.21 |
| 2 | 1.22 |
| 80 | 2.00 |
| 81 | 2.01 |

The same value is used by the window, About dialog, CLI, JSON exports, installer and Windows file version (for example `1.22.0.0`). The MSI `ProductVersion` is the same major/minor with a trailing zero (`1.22.0`). A failed compile leaves `version.json` unchanged. To rebuild the current version without advancing the build number, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoIncrement
```

### Project layout

```
PowerEyes-win/
├─ src/                     C# 5 / WinForms source
│  ├─ Program.cs            entry point, GUI startup, CLI and exception logging
│  ├─ MainForm.cs           window, layout, scan lifecycle, export, clipboard
│  ├─ NetworkScanner.cs     discovery, enrichment orchestration, ARP worker pool
│  ├─ ServiceProbe.cs       40-port catalog, TCP probes, HTTP titles, banners
│  ├─ SsdpDiscovery.cs      SSDP M-SEARCH and UPnP XML descriptions
│  ├─ MdnsDiscovery.cs      mDNS/DNS packet parser and service browser
│  ├─ NetBiosResolver.cs    NBSTAT name/workgroup lookup
│  ├─ DeviceClassifier.cs   device type / OS heuristics
│  ├─ Exporters.cs          CSV, JSON, HTML + plain-text copy helpers, settings
│  ├─ Theme.cs, UiArt.cs    colors, fonts, DPI scaling, icons, drawing helpers
│  ├─ TopBar.cs, SidebarPanel.cs, RadarControl.cs, FilterChips.cs
│  ├─ DeviceListControl.cs  owner-drawn sortable device list with scrollbar
│  ├─ DetailsPanel.cs       owner-drawn inspector with fixed header and scrollable content viewport
│  ├─ UiPrimitives.cs       buttons, toggles, dropdown, text input
│  ├─ PopupMenu.cs          dark popup, context menu and dropdown list
│  └─ AboutForm.cs          About dialog
├─ resources/               icon, manifest, compressed vendor registry
├─ tools/                   generators for the icon, installer artwork and vendor table
├─ docs/                    dark/light screenshots and icon preview
├─ installer/               WiX source, license RTF and branded banner/dialog images
├─ dist/                    built executable, portable zip and MSI installers
├─ build.ps1, build.cmd     offline build (generates version, manifest, exe and zip)
├─ build-msi.ps1, build-msi.cmd   WiX MSI packaging (per-user installer)
├─ version.json             latest build number used for version = 1.2 + build/100
└─ README.md, LICENSE
```

### Regenerating bundled resources

- **Vendor table:** download the public IEEE listings to `artifacts\oui.csv`, `artifacts\ma-m.csv` and `artifacts\ma-s.csv` from `standards-oui.ieee.org` (paths `oui/oui.csv`, `oui28/mam.csv`, `oui36/oui36.csv`), then run:

  ```powershell
  python tools\build_vendor_data.py artifacts resources\vendor.tsv.gz
  ```

- **Icon:** `python tools\make_icon.py` regenerates `resources\powereyes.ico` and `docs\icon.png` using Pillow.

- **Installer artwork:** `python tools\make_installer_art.py` regenerates `installer\banner.bmp` and `installer\dialog.bmp` using Pillow.

---

## How it works

1. **Discovery** — every address in the range is probed in parallel with ICMP echo and ARP (`SendARP`). ARP runs on a pool of dedicated worker threads (up to 256) because a failed `SendARP` blocks for about four seconds on Windows; keeping those calls off the .NET thread pool prevents UI and timer starvation. This is how the app still finds devices that ignore ping.
2. **Fingerprinting** — each live host is queued for concurrent enrichment: reverse DNS, NetBIOS, port scan, banner grabbing and web title probing, with bounded timeouts. UPnP/SSDP starts alongside discovery, and mDNS starts as soon as the live-host set is known.
3. **Merging and classification** — UPnP and mDNS records are merged by IP address, service entries are de-duplicated, and the device classifier applies name, vendor, port, TTL and service heuristics.
4. **Presentation** — the UI updates on the UI thread through a generation-tagged event queue; a cancelled or superseded scan can never overwrite a newer result.

### Scope and accuracy

- ARP only resolves hosts on the local layer-2 segment. Addresses routed through a VPN or beyond a router will usually not answer.
- Some devices are silent: Wi-Fi power saving, guest/client isolation, host firewalls, IoT cloud-only designs and devices that block all probes may be missed or appear with little detail.
- The port list is a curated "most useful LAN ports" list, not a full 65,535-port scan. UDP scanning is limited to the application protocols used for discovery.
- OS and device-type labels are best-effort inference, not an authenticated fingerprint. Service names, ports, TTL values and vendor matches are all heuristics; always verify important results.
- Deep scans of very large ranges (up to 4,096 addresses) take longer, especially when many hosts ignore ICMP. Start with a `/24` or a narrower range. Stop any scan with `Esc`.

---

## Privacy, permissions and safety

- **No network access beyond your LAN** is required for the app to function. Vendor lookup is offline and bundled. There is no telemetry or auto-update.
- **No administrator privileges** are requested. The app runs as the signed-in user.
- The manifest declares DPI awareness and Windows 10/11 compatibility. The native title bar follows the selected dark/light theme where Windows supports it (Windows 10 1809+).
- Scans send ARP, ICMP echo, DNS, NetBIOS, mDNS, SSDP, TCP connection attempts and, where relevant, HTTP requests to the addresses/hosts being scanned. Network monitoring or endpoint security tools may log or block these probes. This is normal network-discovery behavior; use the app only on networks you are authorized to assess.
- Error details are written locally to `%APPDATA%\PowerEyes\power-eyes.log`.
- Closing the app while a scan is running cancels the scan and saves your settings.

---

## Troubleshooting

| Symptom | Things to check |
|---|---|
| No devices found | Confirm the adapter and range, disable VPNs, check client isolation on guest Wi-Fi, and try `--no-local` to ensure the scan itself is running. |
| Fewer devices than expected | Try **Deep scan**; some phones drop off Wi-Fi when asleep. Re-run the scan after waking devices. |
| Services show "None detected" | The device's firewall blocks probes, or the ports are simply closed. Use Deep scan. |
| Latency shows "ARP reply · no ICMP response" | The host answered ARP but not ICMP; this is common for phones and firewalled PCs. |
| Web UI button is disabled | No web port (80/443/5000/8000/8008/8080/8443/8888/32400 etc.) was detected as open. |
| "That IP address is not valid" / red hint | Use CIDR, a range (`a.b.c.d-e` or `a-b`), or a single IPv4 address inside the adapter's subnet. Maximum 4,096 addresses. |
| SmartScreen warning | The binary is unsigned. Use **More info → Run anyway** if you trust the source, or build it yourself from this repository. |
| Window appears blurry on a scaled display | Use the supplied `app.manifest` build; the app is system-DPI aware. |

---

## Credits and license

- **Code:** MIT License — see [LICENSE](LICENSE).
- **MAC vendor data:** IEEE Registration Authority public MAC address registries (MA-L, MA-M and MA-S listings). IEEE does not assert copyright in the OUI public listing; data is included for offline convenience and attributed here.
- **Fonts/icons:** Segoe UI and Segoe MDL2 Assets, as provided by Windows. The app icon and eye mark are original PowerEyes artwork generated by `tools/make_icon.py`.
- **Platform:** .NET Framework 4.8 WinForms, compiled with the in-box C# 5 compiler.

PowerEyes is an independent utility and is not affiliated with IEEE or Microsoft.
