<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="README.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="112" alt="Gimbo Bench">

# Gimbo Bench

**How fast is your PC really? Measure, compare and check stability.**

Processor · Graphics · Memory · Drive · Points for every test · Comparison with earlier runs, other PCs and all users online · Stability test with live sensors · Detailed system info

[Download](../../releases/latest) · [Quick start](#quick-start) · [Features](#features) · [Points](#how-the-points-work) · [Changelog](CHANGELOG.en.md)

<sub>Windows 10/11 (64-bit) · setup or portable · German and English</sub>

</div>

![Overview](docs/screenshots/en/home.png)

## Quick start

1. Download **`Gimbo-Bench-Setup-….exe`** from [Releases](../../releases/latest) and run it: it installs for your user account without administrator rights, with a Start menu entry and uninstaller. Prefer no installation? Unzip `Gimbo-Bench-….zip` and run `Gimbo Bench.exe`.
2. Click **Run full benchmark**. Processor, graphics, memory and drive run one after another, which takes a few minutes.
3. **Results** lists every test with its measurement and points, compared with the reference PC, an earlier run, a result from a file or from the online list.
4. Where do you stand? The **Online** page shows the results of all users, the overview shows similar systems. Share your own results under *Results › Share online*.
5. Does the PC stay stable under sustained load? The **Stability test** loads single parts or everything at once and shows load, clock, temperature and power live.

> For clean numbers, close other programs and leave the PC alone while it measures.
> If Windows shows a SmartScreen warning: *More info* → *Run anyway*.

## Features

| Area | What it does |
|---|---|
| **Processor** | Four real workloads, each on one core and on all cores: path tracing with a live image, compression and decompression, vector physics (AVX), encryption (AES, SHA). Every result is verified. An adjustable warm-up before processor, graphics and full benchmarks, so a cold start does not score better |
| **Graphics** | Compute power (FP32) and video memory bandwidth via DirectX 11, selectable when there are several graphics cards. Plus the 3D world tour built with Unreal Engine 5: one camera flight through five zones on real terrain data (mountain forest with a waterfall and furry animals, cliff coast in a thunderstorm, snowy highland, canyon with a sandstorm and a blast, industrial city at night in the rain) with Nanite, Lumen and ray tracing, upscaling and weather, ending with an overall result and every zone in detail (FPS, 1% and 0.1% low, stutters, notable moments per scene). The detailed report shows time, zone, scene and frame time under the mouse, can be zoomed, lists every scene and every stutter, shows the frame time distribution and saves everything as an HTML page or a CSV for Excel |
| **Memory** | Read, write and copy on all cores, latency and a latency curve across all cache levels |
| **Drive** | Large files and small 4 KB blocks, each with many or single requests, read and write, bypassing the Windows cache |
| **Stability** | Processor (several load types), graphics, video memory and drive alone or together, burn-in, fixed or endless duration, calculation errors are detected, stops when the temperature limit is exceeded (100 °C by default, adjustable). Live charts for load, clock, temperature and power of processor and graphics card, with hotspot and video memory temperature. Graphics cards from NVIDIA, AMD and Intel deliver their values through their driver's interface, always from the card being tested; other graphics show load and video memory |
| **Results** | History with search and filter. Test-by-test comparison with the reference PC, an earlier run, a result from a file or from the online list (the choice is grouped that way, every result shows where it comes from), expandable with every measurement. The system setup sits side by side with differences highlighted, including clocks during the test. Export, import and share results as an image |
| **Online** | Results of all users ranked per area, each PC once with its best result, with search by processor, graphics card or memory and your own rank. After each test similar systems (same processor, same graphics card, similar score); one click puts one next to your result, test by test. Sharing with one click, no sign-in and no name; every result is recalculated automatically. Details in the [results repo](https://github.com/Hiarni/Gimbo-Bench-Results) |
| **System info** | Processor with generation and caches, memory with speed, configured timings, fabric clock, channels and voltage, graphics card with base and boost clock, overclock, shaders, RT and Tensor cores, bandwidth, power and temperature limits, PCIe and Resizable BAR, displays with native resolution, HDR, colour depth and VRR range, mainboard, drives, laptop battery (health, charge cycles, draw), performance-relevant Windows settings. Organised by clickable areas, with search and copy per card. Live view per thread with preferred cores, and *Advanced* with every detail: CPUID, cache layout, instruction sets, ECC, rank. Unclear values such as RAM timings explain themselves on hover, including what is best |
| **Sensors** | Processor power in watts without any permission, straight from Windows 11. After a one-time permission: processor temperature and core voltage live in the top bar and in the result of every run, plus drive health (SMART) of NVMe and SATA SSDs with temperature, life left, power-on hours and data written. For this Gimbo Bench sets up a small helper under *Program Files* with one Windows prompt; it can be removed again in the settings |
| **For overclockers** | All memory timings (primary, secondary, tertiary, command rate, gear down), FCLK, UCLK and MCLK, SoC, VDDP and VDDG voltage, PPT, TDC and EDC power limits and SPD of the modules with chip maker, manufacture date, XMP and EXPO. Read-only, via the free [PawnIO](https://pawnio.eu) driver, AMD Ryzen for now; on Intel the power limits PL1 and PL2 and the temperature at which it throttles. The values also appear in the comparison |
| **Explained** | Every test, unit and score has a tooltip, charts show the values under the mouse |
| **Notification area** | Click shows load, clocks and temperatures live, right-click opens a menu with tests and pages, double-click the window |

## How the points work

- The reference PC scores **10,000 points** per test, a fixed yardstick measured on 7 Dec 2026: Ryzen 7 5700X, GeForce RTX 4070 SUPER, 64 GB DDR4-3200, MSI M450 (NVMe, PCIe 4.0).
- Twice as fast gives 20,000 points, half as fast 5,000. For latency, less time counts as faster.
- **Category** (processor, graphics, memory, drive): average of its tests, calculated so that a single outlier does not skew it.
- **Total:** weighted mean of the categories: graphics 35 %, processor 30 %, drive 20 %, memory 15 %.
- The mark in each bar is the reference PC, the end of the bar is 20,000.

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
<td width="50%"><img src="docs/screenshots/en/gpu.png" alt="Graphics"><br><sub><b>Graphics · 3D world tour in development</b></sub></td>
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
<td width="50%"><img src="docs/screenshots/en/gpu-tour.png" alt="World tour"><br><sub><b>World tour · result per world (example)</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/system-smart.png" alt="Drive health"><br><sub><b>Drive health (SMART)</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/settings.png" alt="Settings"><br><sub><b>Settings</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/gpu-report.png" alt="World tour report"><br><sub><b>World tour · detailed report with zoom and export (example)</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/gpu-report-zone.png" alt="Report of one zone"><br><sub><b>Report of one zone · scenes and distribution (example)</b></sub></td>
</tr>
</table>

<sub>Screenshots with sample data.</sub>

## Privacy

- Everything is measured on your PC only. Results and settings stay in `%APPDATA%\Gimbo Bench`.
- Gimbo Bench reads overclocking values, processor sensors and SMART read-only, in a separate process with administrator rights: either through the sensor helper you allow once (a protected copy under *Program Files* and a Windows task only your account can reach), or when you click, with a Windows prompt.
- Network access is limited to the update check (asking GitHub for the latest version; with *Settings › Update › Manual only* it runs only when you click) and the online comparison: it loads the public results list from GitHub and can be switched off under *Settings › History › Online comparison*.
- Only what you submit yourself is shared online: hardware, measurements, points and performance-relevant settings, without note, PC name, serial numbers or network data. The app shows it first. No account is needed and no name is shown with the result. You can remove it any time with *Remove from online list* in the app.
- Exported results contain hardware, measurements and performance-relevant settings, but no names, serial numbers or network data.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Bench"></p>

## License and legal

- [MIT License](LICENSE) © 2026 Hiarni. Libraries used and their licenses: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- Provided without warranty. Stability tests put heavy load on the hardware; stop them if temperatures look unusual.
- Microsoft, Windows and DirectX are trademarks of the Microsoft group of companies. AMD, Ryzen, NVIDIA, GeForce and other names belong to their respective owners. Gimbo Bench is an independent project and is not affiliated with any of them.
