<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="72" alt="Gimbo Bench">

# Changelog

**Everything new in Gimbo Bench, latest version first.**

[Download](../../releases) · [README](README.en.md)

</div>

## 1.9.4

- Review update: 20 fixes from another review of the whole program, mostly in update, online list and full benchmark

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-20.svg" alt="20 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | If the full benchmark could not save its result (file locked, disk full), the red message stays instead of “Done” |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | After an earlier error the full benchmark names failed areas again, and notices no longer inherit the red dot of an old error |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | With “Offer pre-releases” off, betas are neither offered nor installed automatically |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Versions with an unknown suffix (such as -test) no longer count as a final version, and the release build only accepts alpha, beta, rc, pre and preview |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | If an automatic update fails, Gimbo Bench shows a notice instead of silently staying on the old version |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The new program file is written to disk before the swap: a power cut right after it no longer leaves an empty EXE |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | An update from a local file also needs a matching checksum, unused update paths without a signature check are removed |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Notices right after start (settings or results file unreadable or locked) show the red dot and no longer overwrite each other |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | After a processor upgrade older runs can be shared again: what counts are the threads of the processor back then |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | If another user has the same hardware and more points, your shared result still stays in the online list, marked “YOURS” |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Your own shared runs no longer show up under “Similar systems” as results of other users |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Turning online off and on again refills “Similar systems” on the overview right away |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | An unreadable results file is reported at start (the old one is kept as “results.json.kaputt-…”) and no longer drops results from its record of what you shared |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Runs with an implausible date (wrong PC clock) say right away why they cannot be shared instead of showing “being checked” for hours |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | “Compare” in the online list puts an imported result with the same ID side by side instead of just opening it |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Areas that failed in the full benchmark are saved in both languages, no longer half translated |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Processor names of imported results are as short in the history as in the online list |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The video memory test gives each block its own pattern and so also finds address errors between blocks |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The drive can no longer be changed on the stability test page while another test is running |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | With a second graphics card picked by hand the window no longer stalls after the test: its details are read beforehand in the background |

</details>

## 1.9.3

- New app icon without the small G: just the speedometer on orange, in the app, the setup and the About page

## 1.9.2

- Changelog in the app: under Settings › Update you find what's new in this version and every earlier one, to unfold and also offline. When an update is available, a card shows its news right away

## 1.9.1

- Signed updates: every release is signed with the Gimbo key, and Gimbo Bench only installs updates with a valid signature. A taken-over GitHub account alone can no longer push a fake update. The checksums of both files are listed in the release notes

## 1.9.0

- Big review update: more than 180 fixes from a thorough review of the whole program, from measuring through the stability test, sensors and system info to the online list, update and setup
- Even safer sensor helper: it runs under the Windows system account instead of your user account, so no other program can slip program parts into it. After the update, click “Refresh” once under Settings › Sensors
- Test version 3: the graphics compute tests measure more accurately (real data in video memory, warm-up before calibrating), the reference PC has been measured again. Older results stay visible; for comparing and the online list please measure again
- Shared results are also removed from the online list when you delete them, and results measured with shortened settings can no longer be shared
- Stability test: temperature limit 100 °C by default (adjustable up to 110 °C), it only stops once the limit is exceeded; if a temperature is missing, a yellow note shows that the limit is not protecting right now

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-180.svg" alt="180 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The sensor helper also delivers values for a standard account that enters the administrator password during setup |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Results store power plan, power source and displays as they were during the measurement instead of at program start; momentary battery values no longer end up in the result |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | On Intel processors with performance and efficiency cores, the single-core test checks every core exactly once and names the right core on an error |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | A shader file damaged by a crash is compiled again instead of making all graphics tests fail for good |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | 3D worlds do not count towards the graphics score, so it is the same in the app and online; they still show their frames per second and points |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Video memory of a removed graphics card no longer appears next to the installed one |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | The memory speed also names DDR and DDR2 |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The window no longer freezes while Windows starts the sensor helper |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | An accidentally chosen huge file is rejected right away when importing instead of hanging the app |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling no longer removes the autostart of a portable copy |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The note “Applies after restarting” also appears when switching the language to “Automatic” |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The app detects a sensor helper set up by an older version and explicitly asks for a refresh, because the old setup has a security gap |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Refreshing and removing reliably stop a running sensor helper instead of failing on its locked files |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | An older app in another Windows account no longer replaces a newer sensor helper with its older version |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The app only accepts values from the real sensor helper, not from a program posing as the helper |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling only asks for admin rights if this account set up the sensor helper, and also removes its unpacked files |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The render test no longer measures up to 40 % too high or too low depending on the image area when it runs briefly or on one core |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Variable refresh rate over HDMI 2.1 is detected correctly |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Stacked DDR4 modules (3DS) show their full size |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | The start buttons of the individual 3D worlds respond again |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | The world tour chart no longer crashes on an aborted world |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A run with only one 3D world shows its points in the list instead of 0 |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Progress bars show the app's colour gradient again |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Intel processors show their temperature even while throttling right at their maximum temperature |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | AMD sensors no longer freeze for minutes while another hardware tool holds the access |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The first watt value after a pause is no longer an average over the whole pause |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Older Intel processors without an energy counter still show their temperature |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Threadripper processors with gaps between populated chiplets show the right CCD numbers |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Drives behind a gap in the numbering and drives with an unusual name no longer go missing from the health view |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | A second start reliably brings the window that is already running to the front |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | If the guard against a second start cannot be created, the app starts anyway instead of closing without a word |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Weak systems (graphics in the processor, hard disks) can share online; the app reports values outside what the online list accepts before sending |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | If the connection drops while sharing, the app shows a message instead of nothing |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The online key is only sent to the Gimbo Bench server, even if the downloaded online list names another address |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Exported results no longer contain a profile path with the Windows user name in error texts |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Shared results carry no battery values from older runs and „custom plan“ instead of a self-named power plan |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Updates without a checksum from GitHub are no longer installed |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | When the app runs in the tray for days, it checks for updates every 6 hours instead of only at startup |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The tray icon shows the running test on hover instead of the previous one |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The tray card is placed correctly even with monitors at different scaling |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | If the settings are damaged, the online key is kept and shared results can still be removed |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The graphics memory test only uses free graphics memory; Windows no longer moves part of it to system memory |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | If the graphics driver crashes under load, it counts as a graphics error instead of a cancellation |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The chosen graphics card stays chosen even when Windows changes the order of the cards |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Without a graphics driver (e.g. in a virtual machine) the app no longer measures the Windows fallback renderer as a graphics card |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | A damaged shader file of the right size is detected and compiled again |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | The overclocker values are saved safely and survive a crash while writing |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Memory errors from the last pass count even if the test ends right then |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | If the single-core test cannot pin a core (e.g. Process Lasso), it says so instead of „core 5 of 8“ |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Run time and „stable for …“ are right even on the night the clocks change |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Running out of memory while starting a processor thread no longer closes the app |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The notes state how much the drive test writes and the temperature limit for the processor |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | A frozen world is closed after a time limit, and no world keeps running when the app closes |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | A crashed world reports an error instead of „cancelled“ |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | World descriptions may not name a program or picture outside their folder |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The NVIDIA interface is properly shut down after an unsuccessful card search |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | With several NVIDIA cards, hotspot, base clock and overclock no longer show up for the wrong card |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Intel graphics shows watts even when the driver does not count the whole-card counter |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Older AMD cards (e.g. RX 580) get their live values the older way |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | NVIDIA libraries are only loaded from the Windows folder |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Unequal core blocks (e.g. Ryzen AI 9 HX 370) show as „4 + 8 cores“ instead of „6 each“ |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | A calculation error in the stress test appears in English in the English interface |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Icon-only buttons have a name for screen readers |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Deleted shared results, or ones dropped from the history, no longer stay online with no way to remove them |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A complete test with a missing area no longer shows a total score, in the list as in the overview |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Overview, previous values and rank only count results of the current test version |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Deleted results also disappear from the rows and curves of the test pages |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | “Similar systems” and the place in the online list only refer to complete results |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | “Compare” on the overview uses the result the list was made for |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The chosen comparison partner stays when the list reloads |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The comparison also shows the error of the right-hand side |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Swapping sides is no longer possible with an online result that is not in your own list |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The share image shows the points of a single 3D world instead of 0 |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The online list only shows “no matches” for a search, and “still empty” only without results of this test version |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | An error in a single memory, storage or graphics compute test no longer costs the other results |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The video memory test reads real random data instead of empty memory |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The graphics compute test warms up the shader before calibrating and waits by time instead of a fixed count |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The memory write test without AVX bypasses the cache like with AVX |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | A 3D world with a nonsensical duration in its description no longer breaks the time limit |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Opened online results no longer pile up in memory without limit |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The demo no longer leaves a file in the temp folder |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Online list: a removed result can no longer be resubmitted with a slightly altered ID |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Online list: other websites can no longer send results through their visitors’ browsers |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Online list: a removal is no longer lost when the inbox is full |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Shortened settings only block sharing for the tests they affect |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The complete test also names single tests that could not be measured |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The memory test uses at most half of the free memory |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | WD and SanDisk SATA SSDs no longer show a fixed 100 % life left |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The sound at the end also plays after the stability test |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | If Gimbo Bench is already running as administrator, no second instance starts |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Keeping fewer results asks first if that would delete results |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The description of automatic updates says the program restarts briefly |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | A warm-up time entered by hand that is too long is limited to 2 minutes |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The demo and screenshots no longer overwrite the real settings and the online key |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A shared result can always be deleted; it is removed online right away or, without a connection, at the next start |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Shared results are recognised even with the online list turned off and are removed online when deleted |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Online list: extra limit per IPv6 network and a daily cap for everyone; junk and removals do not count towards it |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Online list: two results shared at the same moment are no longer lost |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A result can only be shared with the settings from the start of the test and only if the memory test was not reduced |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Values on the test pages no longer disappear when another result is deleted |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | A complete test without a total score says which area is incomplete |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The live box no longer shows values of another test and always the matching unit |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The total score also shows when comparing with the reference PC |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Charts show missing readings as a gap instead of a drop to 0 |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The question when reducing the history states the right number |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Compare rows open with the keyboard; lists, drop-downs and tiles have names for screen readers |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Long hints and error texts wrap instead of being cut off |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A harmless notice when importing no longer shows as an error |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Small score rings no longer draw ticks through the centre |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | The tech badges of the 3D worlds are translated, the reference PC mentions the new measurement |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The demo no longer starts a stability test at full load without temperature protection |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | With no graphics memory free the test stops instead of calling it “stable” untested |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Stopped by hand it says “No errors in …”, “Stable” only after the full chosen duration |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The highlighted preset always matches the chosen duration, a second click no longer resets it silently |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Shared results are removed online when deleted for 14 days, even without the online list |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Deleting while sharing also removes the result online again |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Results shared via GitHub: the question honestly says they stay online |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Removing online no longer gets stuck on a permanent error and does not keep the buttons waiting |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | A broken settings file also keeps the list of shared results and results to remove |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Opened online results: the oldest leaves memory first, not the one just compared |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Compare on your own online entry opens your own result |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The demo no longer opens unrelated GitHub entries |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A brief server error no longer drops a removal, it is sent again later |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Results sent once are always removed online when deleted, also after an older online list or with the list turned off |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The delete question only calls results “shared online” that visibly are |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Compare on your own online entry shows the result even with a filter active |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | A broken settings file also keeps results that were sent but not yet accepted |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Graphics tests always run on the card named in the result, even after plugging a graphics card in or out |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | “Similar systems” no longer loses matches to older results of the same PC |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Integrated graphics without a model number no longer counts as “same graphics card” |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The same PC no longer appears twice in the ranking when shared in two languages |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | If the online list cannot be cached, the freshly loaded one still counts |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A cached online list dated in the future is loaded again |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | With an old cached online list a sent result no longer loses its protection when deleted |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | “Remove from online list” clears the result everywhere at once; sharing it again honestly says the check will not accept it |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Removing takes the online service address from a fresh list, an order is no longer dropped after a move |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Sharing checks threads like the online check, a start limited to fewer cores is reported in the app already |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | When the list of graphics cards changes, the selection, live values and the stress test temperature limit follow |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | With automatic choice the result names the card that was actually measured |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The results page no longer rewrites the settings and autostart on every click |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | If removing from the online list fails (e.g. a different key), the result counts as shared again after the next check |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Results shared via GitHub are recognised right after start too and not marked as removed |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Removing never takes the address from an old fallback copy and loads the list at most every 10 minutes |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The graphics card name in the result stays the same while the cards do not change, and does not mix up similar models |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | A calculation error in the compression test counts as an error in the stress test instead of silently ending the thread |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The test text is created once, not once per thread |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | When the online list is turned off, the results page leaves the hidden tab |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The hint on the share button matches what it does right now |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | “Start only in the notification area” can only be chosen with the notification area icon |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Screen readers name switches, drop-downs and buttons by their title, the online list is fully reachable with Tab |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A failed removal from the online list is now detected reliably, even when nobody else shares anything |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Deleting after removing it from the list still removes the result online if the removal had failed |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A locked results file no longer wipes the remembered shared results |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Saving after a test no longer waits on a slow or broken Windows query; all system queries have a time limit |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Explanations match the row: processor voltage, graphics memory clock and graphics temperature limit have their own texts |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | PCs with several processors and VMware VMs show the right core count instead of one row per socket |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | DDR3 with older firmware shows the right memory speed instead of half |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Laptops with soldered LPDDR no longer show a wrong channel count, “Default string” no longer appears as system name |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Screen readers name buttons in the settings by their own text again |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | Old unpacked program files in the temp folder and aborted update downloads are cleaned up, also on uninstall |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The temperature limit only stops the test when exceeded in whole degrees; processor default 100 °C (an old 95 is raised once), selectable up to 110 °C. Ryzen 7000/9000 and many Intel processors that regulate up to 95–110 °C on purpose can now reach “Stable”; the stop message says the limit can be raised |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | If the processor or graphics card temperature is missing (helper missing or down, processor or driver without sensor), the stress test clearly says the limit is not protecting right now |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | With several NVIDIA cards, memory, power limit, PCIe and vBIOS come from the card named in the result, not from the first one |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | DDR3 with an odd rated speed (e.g. 2133) no longer wrongly reports “runs slower” |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Queries for drives, TPM and memory modules have a timeout and can no longer hold up the start |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | If the results file is locked, results shared in this session still get their “SHARED” badge |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstall removes the unpacked program files from the correct temp folder |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The graphics card can no longer be switched during a test or stress test: score and temperature limit always belong to the loaded card |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Temperature charts go up to 110 °C; the “no graphics temperature” note only shows with graphics load |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Shortening measuring time or test size during the full test makes the result unshareable |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A rejected removal from the online list is detected again (the list is renewed for it at most hourly) |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | The processor test without “Single core” and “All cores” no longer runs for nothing but says what is missing |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The update swaps the program file with retries when a virus scanner briefly holds it |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Drives no longer go missing after boot when Windows reports them slowly; the overview shows the system drive instead of a fixed C: |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | With an NVIDIA card next to the processor graphics, the processor graphics result no longer shows the NVIDIA card's values; with several NVIDIA cards no clocks of another card |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | “Read” of timings and voltages only runs on AMD Ryzen; older AMD processors get a clear note instead of a driver error |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Whether removing from the online list failed is now detected correctly even with a wrong PC clock (server time) |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | A test right after boot waits for the hardware info in the background instead of freezing the window when saving; cancelling during that time no longer starts it |
| <picture><img src="https://img.shields.io/badge/Start_and_update-0EA5E9?style=flat-square" alt="Start and update"></picture> | The automatic update check works again after the clock was once in the future; if restoring fails during an update, the old file is copied |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | History charts without readings no longer show a made-up scale |

</details>

## 1.5.1

- Safer sensor helper: it now loads its program parts only from a folder that only administrators can write to. After the update, click “Refresh” once under Settings › Sensors

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-10.svg" alt="10 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Results and settings are saved so that a power cut or blue screen right afterwards can no longer wipe the history |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | If the settings cannot be saved, sharing stops instead of sending a result that could never be removed afterwards |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The overview only compares complete measurements: a quick run with one core only or without write tests no longer shows “−23 %” although nothing got slower |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | The “Heat” mode is almost pure floating point again and loads the processor harder; before, constant memory clean-ups slowed all threads |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Drive test files left behind after a blue screen or power cut (up to 16 GB) are deleted at the next test |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Cancelling in the last step of the memory test counts as cancelled and no longer saves an incomplete result |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | 3D worlds only give points with ray tracing on and no upscaling, as in the reference settings |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Charts show missing sensors as a gap instead of a line at 0 °C or 0 W |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Intel graphics: after a driver restart, temperature and power no longer freeze at the last value, so the stress test temperature limit works too |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Switching the graphics card quickly always shows the last chosen card, and an idle card shows 0 % instead of another card's load |

</details>

## 1.5.0

- AMD and Intel graphics cards show live temperature, clock, memory clock, load, fan and power, AMD also the hotspot, both the video memory temperature. The values come through the driver's interface and always from the card being tested, also on laptops with two graphics chips
- Processor power in watts without the sensor helper and without admin rights, straight from the Windows 11 energy meter
- Laptop battery in the system info: health compared to new, capacity, charge cycles, charge level and current draw
- Intel processors: power limits PL1 with time window and PL2, plus the temperature at which they throttle (via the sensor helper)

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-8.svg" alt="8 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Ryzen 7000 and 9000: the temperatures of the individual chiplets (CCD) come from the right place; wrong values could show there before |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Ryzen processors with a shifted temperature scale no longer show their temperature 49 °C too high |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Ryzen laptop chips without chiplets (e.g. Strix Point) no longer show made-up chiplet temperatures |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Intel processors from the 11th generation read the package temperature with the right bit width |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Cache layout of newer laptop processors (Intel with P- and E-cores, Ryzen with Zen 5 and Zen 5c) is now right: Windows reports each cache on its own, including different-sized L2 and L3 |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Built-in laptop screens with HDR no longer show “not supported” on Windows 11 24H2 |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | With several graphics cards or chosen processor graphics, load, video memory and temperature show the tested card, not the first NVIDIA card or the busiest one |
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | Notes about the sensor helper now say correctly that it is only needed for temperature and voltage |

</details>

## 1.4.1

- Points explained more clearly, without jargon: as fast as the reference PC = 10,000, twice as fast = 20,000; areas and total are an average that a single outlier does not skew. The same number format everywhere

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-12.svg" alt="12 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | After starting, the overview always opens, no longer the page that was open last |
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | On small screens and with high Windows scaling the window no longer starts larger than the screen |
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | With a narrow window the buttons under Results no longer cover the title, the comparison stays visible and points are no longer cut off |
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | Long processor and graphics card names wrap in the page title instead of being cut off |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | A core that is just waking up no longer shows nonsense like 10 GHz in the live display. Overclockers on dry ice or liquid nitrogen still see their real clock, even above 6.5 GHz |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Laptops and processors with built-in graphics show the installed memory, not what is left after the graphics share (16 instead of 14 GB) |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | HDR no longer shows “on” when Windows 11 has only switched on color management for an SDR display |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | TVs with game mode (ALLM) but without VRR are no longer shown as VRR capable |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Data written on SATA SSDs only for makers with a known unit, instead of being off by a large factor |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | GTX 16 and MX graphics cards no longer show RT and Tensor cores they do not have |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | With a manually chosen graphics card its name is stored in the result, not that of the strongest card in the PC |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Soldered LPDDR memory (laptops) is named LPDDR4/LPDDR5 and no longer shows unverified timings; ECC only when the module reports it reliably |

</details>

## 1.4.0

- Warm-up before processor, graphics and full benchmarks: processor and graphics card warm up first, so a cold start does not score better than the second run (adjustable: off, 15, 30 or 60 seconds, default 30)
- System page reorganised: clickable areas (processor, memory, graphics, displays …) with a hit count, a heading per area, single cards across the full width in two columns, and copy per card
- Stress test with processor temperature and power as a chart, plus the graphics card hotspot (NVIDIA); every result also records the highest hotspot
- The online list and similar systems show each PC only once, with its best result: single and full benchmarks of the same system no longer appear twice

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-10.svg" alt="10 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The stress test showed no processor temperature or watts: the sensor helper got no CPU time under full load. It now runs at high priority (after the update, click “Refresh” once under Settings › Sensors) |
| <picture><img src="https://img.shields.io/badge/Stress_test-EF4444?style=flat-square" alt="Stress test"></picture> | The graphics compute load in the stress test only used about half the graphics card, now almost all of it |
| <picture><img src="https://img.shields.io/badge/Compare-8B5CF6?style=flat-square" alt="Compare"></picture> | Comparing with older results: renamed rows (CUDA cores, memory clock, voltage) line up again instead of appearing twice with “–” |
| <picture><img src="https://img.shields.io/badge/Compare-8B5CF6?style=flat-square" alt="Compare"></picture> | Absurd peak clocks from results before 1.3.0 (e.g. 10.40 GHz) now show as “–” in comparisons |
| <picture><img src="https://img.shields.io/badge/Compare-8B5CF6?style=flat-square" alt="Compare"></picture> | A full benchmark next to a graphics-only run now shows only the areas both measured instead of rows of “–” |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | “would be number 3 of 2”: the rank is now correct and says “Your result is number …” once shared |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | The note after sharing states the real wait: usually a minute or two instead of 10 |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | The memory voltage is now labelled “Voltage (as reported by BIOS)”: the BIOS often does not report a voltage set by hand there, and the tooltip says so |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | Highest processor temperature and power in a result now also count in the single-core test, not only above 50 % total load |
| <picture><img src="https://img.shields.io/badge/Interface-3B82F6?style=flat-square" alt="Interface"></picture> | Notices at the bottom of the window close by themselves after 10 seconds, error messages after 20 |

</details>

## 1.3.0

- Processor temperature, watts and core voltage: after a one-time permission they show in the top bar next to the graphics card and in the result of every run (highest temperature, power and voltage). The stress test stops at an adjustable processor temperature
- Drive health (SMART) for NVMe and SATA SSDs: condition, temperature, life left, power-on hours, data written and error counters, each drive side by side
- More graphics card detail: base and boost clock, overclock (offset), memory clock and bandwidth, shaders with SM, RT and Tensor cores, texture units, temperature limits and fans
- Memory shows the timings actually configured and the fabric clock right in its group, not just the JEDEC base values; they also go into the result
- The reference PC now has its full system setup: clocks, temperature and power under load, all timings, voltages and modules, just like your own results
- Texts reworked: tests and 3D worlds are described more concretely and naturally
- Shared results carry a “BEING CHECKED” badge until they are added; the app checks by itself and then shows “SHARED”

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-8.svg" alt="8 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | “Clocks, voltages and limits” often showed only “PM table: internal error”; reading now retries and delivers clocks, voltages and limits |
| <picture><img src="https://img.shields.io/badge/Sensors-14B8A6?style=flat-square" alt="Sensors"></picture> | The highest processor peak in a result could be absurdly high on single outliers (e.g. 10.40 GHz); measurement errors of single cores are now filtered out |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Memory only showed the JEDEC base values even when tighter timings were configured |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | In the system setup comparison long names like “Processor temperature (highest)” ran into the value; the column is wider and wraps |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Comparing with the reference PC showed almost no system setup details |
| <picture><img src="https://img.shields.io/badge/Online_sharing-D946EF?style=flat-square" alt="Online sharing"></picture> | A shared result often took a long time to appear under Online; the app now checks by itself every 2 minutes while something is waiting |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | PCI Express read “idling at 1.0 x8 right now”, which looked like a fault; now simply “now 1.0 x8” |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling leaves nothing behind: the sensor helper (copy under Program Files and Windows task) is removed too |

</details>

## 1.2.1

- Clear names when comparing: the fixed yardstick is now called the reference PC; every result shows where it comes from (this PC, from file, shared), the comparison choice is grouped that way, and every difference says what it is compared with (“28 % faster than Reference PC”)
- New “Shared” filter in the results; “Mine” and “Other PCs” are now “This PC” and “From file”

## 1.2.0

- Share online with one click: no sign-in, no form and no name; the app shows beforehand what is sent, an automatic check recalculates it and adds the result to the online list, usually within 10 minutes
- Take your own results off the online list again: for shared results the same button reads “Remove from online list”; this only works from the PC that shared it

## 1.1.3

- World tour for every window size: banner and result on the graphics page adapt to the width; in narrower windows text and worlds no longer overlap, and when very narrow the worlds appear as a coloured list in the banner

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-4.svg" alt="4 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | Banner: in narrower windows the text ran into the worlds and the first world was cut off on the left; text and worlds now share the space according to the width |
| <picture><img src="https://img.shields.io/badge/3D_world_tour-EC4899?style=flat-square" alt="3D world tour"></picture> | Banner: the line “≈ 4 min · one run · one overall result” reached into the worlds, now it wraps |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | World tour result: in narrow windows the figures overlapped; they now sit in two rows, with each world's graph and notable moments stacked |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | The tooltip for “Total points” said 1,000 instead of 10,000 points for the reference PC |

</details>

## 1.1.2

- 3D world tour instead of single worlds: the graphics page shows a large banner for the upcoming 3D test, in which the camera flies through all worlds in one run (Wilderness, Foundry 2050, Neon City, Path tracing); still in development, with an outlook below that more or different things may follow later
- Overall result and per world: this is how the result will look (as an example for now): total points, FPS, 1% and 0.1% low, stutters and the frame time over the whole run, below it every world in detail with its own graph and the notable moments (when, in which scene, how severe)
- Explanations on hover: where a value is not clear to everyone (RAM timings, FCLK and UCLK, voltages, power limits, XMP/EXPO, Resizable BAR, Windows switches, HDR and VRR), a small ⓘ shows a short explanation and what is best; on the system page and in the comparison's system setup

## 1.1.1

- “Advanced” is hard to miss now: on the system page and in the comparison under *System setup* it is its own full-width band that also says how many extra details it shows (timings, voltages, microcode, power limits); a click anywhere on the band toggles it

## 1.1.0

- Online comparison: results of all users on the new *Online* page, ranked per area with search by processor, graphics card or memory; one click puts someone else's result next to yours, test by test
- Similar systems: after each test the overview shows systems online with the same processor, the same graphics card or a similar score, and the results page has its own tab for them
- Share online: one button opens a pre-filled GitHub form, and the app first shows exactly what is sent (hardware, measurements, points; no note, no PC name, no serial numbers); an automatic check recalculates the points before the result appears in the list; can be switched off in the settings
- 3D worlds in sight: the graphics page shows the upcoming worlds Wilderness, Foundry 2050, Neon City and Path tracing with their image settings; they are in development and arrive with one of the next updates
- New app icon: its own color and a large motif, easy to tell apart in the taskbar and notification area

## 1.0.2

- Thorough bug hunt: measurement, stability test, results, system info and overclocker values reviewed in depth, every finding fixed (list below)
- More robust when something fails: if one area of the full benchmark fails, the others keep running; broken or locked results and settings files are no longer lost

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-en-37.svg" alt="37 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | If one area fails during the full benchmark, the others keep running; the missing area is listed as “not measured” |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Cache curve: labels always match the measured data sizes, no more crash after a cancelled run |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Memory test releases its memory cleanly even after an error |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Cancelling during the graphics test no longer saves half-finished values |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Graphics card: if setup fails, the resources already taken are released again |
| <picture><img src="https://img.shields.io/badge/Benchmark-3B82F6?style=flat-square" alt="Benchmark"></picture> | Drive test: the test folder on the system drive is placed in a writable folder, free space and the FAT32 4 GB limit are checked first, empty test folders are cleaned up |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | CPU load “Packing” no longer crashes after a few minutes due to a number overflow |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | An error in a single load thread is reported in the test instead of closing the app |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Memory load: if less memory is free than planned, it uses what is free instead of stopping |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Drive load: the same check for free space and the FAT32 limit, the test folder is cleaned up afterwards |
| <picture><img src="https://img.shields.io/badge/Stability_test-EF4444?style=flat-square" alt="Stability test"></picture> | Endless duration: stopping by hand counts as a normal end, not as an early stop |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | A broken results file is set aside instead of overwritten; if it is locked (for example by a sync tool), the app does not write to it and says so |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Import: broken entries are skipped, existing ones are counted, the imported run is shown right away |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Total score comparison in percent only between runs of the same kind, also in the shared image |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Copy image, save image, export and delete are greyed out without a selected run; when the filter changes, the selection moves to a visible run |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | Home page shows “No results yet” only when there really are none |
| <picture><img src="https://img.shields.io/badge/Results-8B5CF6?style=flat-square" alt="Results"></picture> | System setup in the comparison: reference PC values shown correctly in English; slots, graphics card and drives from runs in the other language are matched row by row again |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | CPU voltage as reported by firmware is read correctly, microcode is shown on AMD too |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Intel 12th gen and newer: memory channels are counted per controller, dual channel is detected correctly |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Core layout and cache count are correct with more than 64 threads, SMT turned off, and P and E cores |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | With integrated graphics and a graphics card, the graphics card comes first |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Displays: AMD FreeSync range read correctly, “Scaling” translated correctly |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Drives: if one Windows query fails, the other details remain |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Battery with unknown charge no longer shows “255 %” |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Dates (BIOS, drivers) follow the chosen language |
| <picture><img src="https://img.shields.io/badge/System_info-10B981?style=flat-square" alt="System info"></picture> | Closing while the sensors are being read no longer causes an error |
| <picture><img src="https://img.shields.io/badge/Overclocking-F59E0B?style=flat-square" alt="Overclocking"></picture> | Timings in clocks rounded per JEDEC (CL30 at DDR5-6000 no longer becomes CL31), speed grades such as DDR4-3466 detected correctly |
| <picture><img src="https://img.shields.io/badge/Overclocking-F59E0B?style=flat-square" alt="Overclocking"></picture> | DDR4 or DDR5 is detected reliably, even without firmware data |
| <picture><img src="https://img.shields.io/badge/Overclocking-F59E0B?style=flat-square" alt="Overclocking"></picture> | DDR4: tRFC is read from the right register, even when the modules are not in the first slot |
| <picture><img src="https://img.shields.io/badge/Overclocking-F59E0B?style=flat-square" alt="Overclocking"></picture> | Saved values only count while the PC has not restarted and BIOS and modules are unchanged; they are read in the chosen language |
| <picture><img src="https://img.shields.io/badge/Overclocking-F59E0B?style=flat-square" alt="Overclocking"></picture> | DDR5 SPD: the page switch is verified, wrong values from the wrong page are ruled out |
| <picture><img src="https://img.shields.io/badge/Startup_and_update-0EA5E9?style=flat-square" alt="Startup and update"></picture> | An error during startup shows a message instead of the app silently disappearing |
| <picture><img src="https://img.shields.io/badge/Startup_and_update-0EA5E9?style=flat-square" alt="Startup and update"></picture> | Broken settings are set aside, the app starts with default values and says so |
| <picture><img src="https://img.shields.io/badge/Startup_and_update-0EA5E9?style=flat-square" alt="Startup and update"></picture> | After an update the new version waits until the old one has closed and then starts reliably |
| <picture><img src="https://img.shields.io/badge/Startup_and_update-0EA5E9?style=flat-square" alt="Startup and update"></picture> | Updating without write access to the program folder opens the download page instead of failing |
| <picture><img src="https://img.shields.io/badge/Startup_and_update-0EA5E9?style=flat-square" alt="Startup and update"></picture> | Numbers and dates follow the app language everywhere, not the Windows setting |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling no longer reports an error when the program file is already missing |

</details>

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
