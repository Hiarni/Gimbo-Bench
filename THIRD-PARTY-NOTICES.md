# Third-party notices

Gimbo Bench uses the following open-source components. Thanks to their authors.

| Component | License | Copyright |
|---|---|---|
| .NET runtime and libraries (incl. System.Management) | MIT | © .NET Foundation and contributors |
| WPF-UI | MIT | © 2021–2026 Leszek Pomianowski and WPF UI contributors |
| Fluent UI System Icons (via WPF-UI) | MIT | © 2020 Microsoft Corporation |
| CommunityToolkit.Mvvm | MIT | © .NET Foundation and contributors |
| Vortice.Windows (Direct3D 11, DXGI, D3DCompiler) | MIT | © Amer Koleci and contributors |
| SharpGen.Runtime | MIT | © 2010–2014 SharpDX, Alexandre Mutel; © 2017–2026 SharpGenTools contributors |
| PawnIO modules AMDFamily17, IntelMSR, RyzenSMU, SmbusPIIX4, SmbusI801 (signed binaries, unmodified, release 0.2.12) | LGPL-2.1-or-later | © namazso and PawnIO contributors |

The PawnIO modules are embedded unmodified as resources and are only loaded into the separately installed PawnIO driver
(https://pawnio.eu) when the user reads the overclocking values. Their source code is available at
https://github.com/namazso/PawnIO.Modules. The full license text is included as `LGPL-2.1.txt`
(in the repository: `app/src/GimboBench.Core/LowLevel/Modules/COPYING`). The PawnIO driver itself is not part of Gimbo Bench.

## 3D world tour (Weltenreise)

The 3D world tour is a separate program built with Unreal® Engine. Unreal® is a trademark or registered trademark of
Epic Games, Inc. in the United States of America and elsewhere. Unreal® Engine, Copyright 1998–2026, Epic Games, Inc.
All rights reserved.

| Content | Source and license |
|---|---|
| Terrain of the mountain forest and snowy highland zones | swissALTI3D and swissSURFACE3D, © swisstopo (source: Federal Office of Topography swisstopo), river network swissTLM3D © swisstopo. Free geodata under the swisstopo OGD terms: https://www.swisstopo.admin.ch/en/terms-of-use-free-geodata-and-geoservices. Cropped, resampled and scaled for Unreal Engine. |
| Terrain of the cliff coast zone | IGN – LiDAR HD MNT, as of 2025-10-29, Licence Ouverte / Open Licence 2.0 (Etalab): https://www.etalab.gouv.fr/licence-ouverte-open-licence. Cropped, resampled and scaled. |
| Terrain of the desert canyon zone | Credit: U.S. Geological Survey, 3D Elevation Program 1-m DEM (UT_COUTAML_D24), public domain. Changes: cropped, resampled and height-scaled for Unreal Engine. No endorsement by the USGS. |
| Ground textures | Poly Haven (https://polyhaven.com), CC0 |
| Trees, plants, grass, animals, rocks, cliffs, effects and other 3D content | Quixel Megascans, Megaplants, the Animal Variety Pack and other content from Fab (https://www.fab.com), Fab Standard License; Epic Games sample content (Niagara examples, City Sample), Epic Content License. Included only in cooked form inside the program. |

## MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
