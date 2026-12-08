<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="72" alt="Gimbo Bench">

# Changelog

**Everything new in Gimbo Bench, latest version first.**

[Download](../../releases) · [README](README.en.md)

</div>

## 1.0.1

- Setup as the main download: installs for your user account without administrator rights, with a Start menu entry and uninstaller; the portable ZIP stays available
- For overclockers: all memory timings (primary, secondary, tertiary, command rate, gear down), FCLK, UCLK and MCLK, SoC, VDDP and VDDG voltage and the PPT, TDC and EDC power limits, for AMD Ryzen 3000 to 9000 via the free PawnIO driver, read-only
- SPD of the memory modules: chip maker, density, ranks, manufacture date, JEDEC values and XMP and EXPO profiles
- Deeper system info, also without a driver: CPUID signature, cache layout with associativity, all instruction sets, core layout, preferred cores (marked live with ★), reference clock, ECC, rank and maker per module, hint for mixed kits
- Timings, clocks and voltages are saved with every run and shown side by side in the comparison under *Advanced*
- Tidier system page: cards without gaps, long names wrap instead of being cut off

## 1.0.0

- First version: measure processor, graphics, memory and drive, one by one or as a full test
- Points for every test, category and total, measured against the reference PC at 10,000 points per test; every unit and every score is explained
- Processor: path tracing with a live image, compression, vector physics and encryption, each on one core and on all cores, every result is verified
- Stability test for processor, graphics, video memory and drive, alone or together, with burn-in, endless duration and live charts for load, clock, temperature and power
- Results with search and filter, test-by-test comparison with the reference PC, earlier runs or other PCs, system setup side by side including clocks during the test; export, import and share as an image
- Detailed system info: processor, memory with speed and channels, graphics card, displays with HDR, colour depth and VRR range, mainboard, drives and Windows settings; live view per thread, search and *Advanced* with every detail for overclockers
- Notification area with live card and menu, German and English, update check via GitHub
