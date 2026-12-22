<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="README.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="112" alt="Gimbo Bench">

# Gimbo Bench

**How fast is your PC really? Measure, compare and check stability.**

Processor · Graphics · 3D test Wildwerk in Unreal Engine 5.9 · Memory · Drive · Points for every test · Comparison with all users online · Stability test with live sensors · Detailed system info

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Bench?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-f5a623)

[**Download**](../../releases/latest) · [**All versions**](../../releases) · [**Changelog**](CHANGELOG.en.md)

<sub>Windows 10/11 (64-bit) · setup or portable ZIP · German and English</sub>

</div>

![Overview](docs/screenshots/en/home.png)

## Quick start

1. Download and run the [setup or ZIP](../../releases/latest). The setup needs no administrator rights.
2. **Run full benchmark**: processor, graphics, memory and drive run one after another in a few minutes.
3. **Results** compares every test with the reference PC, an earlier run or a result from the online list.
4. **Online** shows where you stand among all users; share with *Results › Share online*.

> For clean numbers, close other programs. SmartScreen warning: *More info* → *Run anyway*.

## Features

| Area | What it does |
|---|---|
| **Processor** | Four real workloads on one and all cores: path tracing, compression, vector physics, encryption |
| **Graphics** | Compute power and video memory bandwidth via DirectX 11 |
| **Wildwerk** | 3D test in Unreal Engine 5.9: mountain forest, steelworks and fur sea in one run, with Lumen, Nanite, ray tracing, MegaLights, volumetric clouds and strand fur; DLSS, FSR and XeSS including frame generation; report with frame times, stutters and export as HTML or CSV; zones and techniques switchable one by one |
| **Memory** | Read, write, copy and latency across all cache levels |
| **Drive** | Large files and 4 KB blocks, bypassing the Windows cache |
| **Stability** | Processor, graphics, video memory and drive alone or together; detects calculation errors, stops at the temperature limit; live charts for load, clock, temperature and power |
| **Results** | History, test-by-test comparison with system setup side by side, export, import, image to share |
| **Online** | Ranking of all users per area, similar systems, sharing without account or name |
| **System info** | Processor, memory with timings, graphics card, displays, drives with SMART, battery, Windows settings; with search, explanations and selectable live updates |
| **For overclockers** | All memory timings, clocks, voltages, power limits and SPD via the [PawnIO](https://pawnio.eu) driver, read-only |
| **Updates** | Signed and verified, automatic on request; changelog built in |

**Points:** The reference PC (Ryzen 7 5700X, RTX 4070 SUPER, 64 GB DDR4-3200, NVMe PCIe 4.0) scores 10,000 points per test; twice as fast gives 20,000. Total: graphics 35 %, processor 30 %, drive 20 %, memory 15 %.

## What works, what doesn't

- **Graphics card sensors** (temperature, hotspot, clock, power) from NVIDIA, AMD and Intel through their drivers; other graphics only show load and memory.
- **Processor temperature, voltage and SMART** need a one-time permission for the sensor helper, temperature and voltage also need PawnIO; Windows 11 provides processor power in watts without it.
- **Overclocking values** are complete only on AMD Ryzen; on Intel only power limits and the throttle limit. You install PawnIO yourself.
- **Wildwerk** is downloaded by the app on first use (7.6 GB, about 16 GB free while installing); the download can be paused and resumed later. Points are only given at reference settings: 2560 × 1440, Ultra, native, ray tracing on. “Test graphics” and the full benchmark always measure that way. Custom settings measure without points, one button resets to reference. If the graphics card lacks DLSS, FSR or XeSS, the app says what was used instead.

## Reliability

- The tests check their own calculations; results shared online are also recalculated.
- Sensors are only read, never written; the stability test stops at the temperature limit (100 °C by default).
- Updates are installed only with a valid signature of the Gimbo key.
- No account, no telemetry. Results stay in `%APPDATA%\Gimbo Bench`; only what you submit yourself is shared, without names, serial numbers or network data.
- Connects only to GitHub (updates and online list, jsDelivr as fallback), to Cloudflare when sharing and to hiarni.com when downloading Wildwerk; the package is checked against a built-in checksum. The online comparison can be switched off.

## Screenshots

<table>
<tr>
<td width="50%"><img src="docs/screenshots/en/cpu.png" alt="Processor"><br><sub><b>Processor · live path tracing</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/results.png" alt="Results"><br><sub><b>Results · test-by-test comparison</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/results-system.png" alt="System setup compared"><br><sub><b>System setup side by side</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/system.png" alt="System info"><br><sub><b>System info with live view per thread</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/stress.png" alt="Stability test"><br><sub><b>Stability test</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/disk.png" alt="Drive"><br><sub><b>Drive</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/mem.png" alt="Memory"><br><sub><b>Memory · latency across the cache levels</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/gpu.png" alt="Graphics"><br><sub><b>Graphics · Wildwerk and image settings</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/system-oc.png" alt="For overclockers"><br><sub><b>For overclockers · timings, clocks, voltages</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/system-gpu.png" alt="Graphics card in detail"><br><sub><b>Graphics card · clocks, shaders, limits</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/online.png" alt="Online"><br><sub><b>Online · results of all users</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/results-similar.png" alt="Similar systems"><br><sub><b>Similar systems online</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/tray-card.png" alt="Notification area"><br><sub><b>Notification area · live card</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/gpu-tour.png" alt="Wildwerk"><br><sub><b>Wildwerk · result per zone (example)</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/system-smart.png" alt="Drive health"><br><sub><b>Drive health (SMART)</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/settings-update.png" alt="Update and changelog"><br><sub><b>Settings · update and changelog</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/gpu-report.png" alt="World tour report"><br><sub><b>World tour · detailed report with zoom and export (example)</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/gpu-report-zone.png" alt="Report of one zone"><br><sub><b>Report of one zone · scenes and distribution (example)</b></sub></td>
</tr>
</table>

<sub>Screenshots with sample data.</sub>

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Bench"></p>

## License

[MIT](LICENSE), without warranty: stability tests put heavy load on the hardware. Third-party parts and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); the PawnIO modules are included under LGPL-2.1, you download the PawnIO driver yourself (its terms apply). Use only on your own PCs or with permission.

## Build

```powershell
dotnet test app/tests/GimboBench.Core.Tests -c Release
dotnet publish app/src/GimboBench.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
```

.NET 10 SDK. The setup is built with [Inno Setup 6](https://jrsoftware.org/isinfo.php) from `installer/GimboBench.iss` (see `.github/workflows/build.yml`).
