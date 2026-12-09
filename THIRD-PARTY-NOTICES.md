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
