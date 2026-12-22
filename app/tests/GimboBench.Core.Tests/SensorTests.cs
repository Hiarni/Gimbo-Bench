using GimboBench.Core.Sensors;
using GimboBench.Core.Bench;
using GimboBench.Core.LowLevel;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.Tests;

public class SensorTests
{
    [Fact]
    public void SviVoltageFormula()
    {
        // VID 0x38 = 56 → 1,55 − 56 × 0,00625 = 1,2 V
        Assert.Equal(1.2, CpuSensors.Svi(0x38u << 16), 3);
        Assert.True(double.IsNaN(CpuSensors.Svi(0xFFu << 16)));
    }

    [Theory]
    [InlineData("AMD Ryzen 7 1700X Eight-Core Processor", 20)]
    [InlineData("AMD Ryzen Threadripper 1950X 16-Core Processor", 27)]
    [InlineData("AMD Ryzen 7 2700X Eight-Core Processor", 10)]
    [InlineData("AMD Ryzen 7 5700X 8-Core Processor", 0)]
    public void TctlOffsets(string name, double offset) => Assert.Equal(offset, CpuSensors.TctlOffset(name));

    [Fact]
    public void CcdAndSviLayouts()
    {
        Assert.Equal((0x59954u, 8), CpuSensors.CcdLayout(0x19, 0x21)); // Zen 3 Vermeer
        Assert.Equal((0x59B08u, 8), CpuSensors.CcdLayout(0x19, 0x61)); // Zen 4 Raphael
        Assert.Equal((0x59B08u, 8), CpuSensors.CcdLayout(0x1A, 0x44)); // Zen 5 Granite Ridge
        Assert.Equal((0x599F0u, 16), CpuSensors.CcdLayout(0x1A, 0x08)); // Zen 5 Threadripper/Turin
        Assert.Equal((0x59B00u, 12), CpuSensors.CcdLayout(0x19, 0x11)); // Zen 4 Genoa
        Assert.Equal((0u, 0), CpuSensors.CcdLayout(0x1A, 0x24)); // Strix Point: keine CCD-Register
        Assert.Equal((0u, 0), CpuSensors.CcdLayout(0x19, 0x0F)); // kein bekanntes Modell
        Assert.Equal((0x5A010u, 0x5A00Cu), CpuSensors.SviPlanes(0x19, 0x21));
        Assert.Equal((0u, 0u), CpuSensors.SviPlanes(0x19, 0x61)); // SVI3: keine Telemetrie
    }

    [Fact]
    public void DiskConditionFlagsProblems()
    {
        L.Set(UiLanguage.German);
        Assert.Equal("gut", DiskHealth.Condition(new DiskHealthInfo("Test", "NVMe") { LifeLeft = 98, Temp = 40 }));
        Assert.Contains("ersetzte Sektoren", DiskHealth.Condition(new DiskHealthInfo("Test", "NVMe") { Reallocated = 3 }));
        Assert.Contains("kaum noch Lebensdauer", DiskHealth.Condition(new DiskHealthInfo("Test", "NVMe") { LifeLeft = 5 }));
    }

    [Fact]
    public void SataWrittenUnitsDependOnMaker()
    {
        // WD und SanDisk zählen GiB, andere Sektoren zu 512 Byte
        Assert.Equal(17_600 * 1073741824.0, DiskHealth.Written("WD Blue SA510 2.5 1000GB", 17_600, 0));
        Assert.Equal(1000 * 512.0, DiskHealth.Written("Samsung SSD 870 EVO", 1000, 0));
        Assert.True(double.IsNaN(DiskHealth.Written("WDC WUH721818ALN6L4", 258361234, 0, hdd: true)));
        Assert.Equal(1000 * 512.0, DiskHealth.Written("ST28000NM000C-3WM103", 1000, 0, hdd: true));
        Assert.True(double.IsNaN(DiskHealth.Written("x", 0, 0)));
        Assert.True(double.IsNaN(DiskHealth.Written("Unbekannte SSD 1TB", 5000, 0)));
        // Takt: einzelner Ausreißer beim Aufwachen fällt weg, anhaltender Übertakter-Takt bleibt
        Assert.Equal(5200, SensorHub.Plausible(5200, double.NaN));
        Assert.True(double.IsNaN(SensorHub.Plausible(10400, 4500)));
        Assert.True(double.IsNaN(SensorHub.Plausible(7200, 4500)));
        Assert.Equal(7250, SensorHub.Plausible(7250, 7200));
        // Prozessor-Leistung aus der Energiemessung von Windows: nur die Paket-Instanzen, mW in W
        Assert.Equal(76.5, SensorHub.PackagePower(new() { ["rapl_package0_pkg"] = 76500, ["rapl_package0_core0_core"] = 9000 }), 3);
        Assert.True(double.IsNaN(SensorHub.PackagePower(new() { ["rapl_package0_core0_core"] = 9000 })));
        Assert.Equal(300 * 33554432.0, DiskHealth.Written("INTEL SSDSC2KW512G8", 300, 0));
        Assert.Equal(2000 * 512.0, DiskHealth.Written("CT1000MX500SSD1", 7, 2000));
    }

    [Fact]
    public void RamGroupGetsConfiguredTimingsOnce()
    {
        var ram = new InfoGroup { Key = "ram", De = "Arbeitsspeicher", En = "Memory" };
        ram.Add("Gesamt", "Total", "64 GB");
        ram.Add("Speichertakt", "Memory speed", "DDR4-3200");
        ram.Add("Spannung (laut BIOS)", "Voltage (as reported by BIOS)", "1,2 V");
        var rep = new LowLevelReport
        {
            Groups =
            [
                new SetupGroup { Key = "timings", Headline = "16-18-18-38 · 1T" },
                new SetupGroup { Key = "oc", Rows = [new SetupRow { De = "Infinity Fabric (FCLK)", En = "Infinity Fabric (FCLK)", Value = "1 600 MHz" }] },
            ],
        };
        LowLevelStore.MergeIntoRam([ram], rep);
        LowLevelStore.MergeIntoRam([ram], rep);
        Assert.Equal(["Gesamt", "Speichertakt", "Timings (eingestellt)", "Infinity Fabric (FCLK)", "Spannung (laut BIOS)"], ram.Rows.Select(r => r.De));
        LowLevelStore.MergeIntoRam([ram], null);
        Assert.Equal(3, ram.Rows.Count);
    }

    [Theory]
    [InlineData(UiLanguage.German, "Timings (eingestellt)")]
    [InlineData(UiLanguage.English, "Timings (eingestellt)")]
    public void ReferenceSetupIsComplete(UiLanguage lang, string ramRow)
    {
        L.Set(lang);
        var setup = TestInfo.ReferenceSetup();
        Assert.Contains(setup, g => g.Key == "timings" && g.Rows.Count > 20);
        Assert.Contains(setup, g => g.Key == "clock");
        Assert.Contains(setup.First(g => g.Key == "ram").Rows, r => r.De == ramRow);
        Assert.Contains(setup.First(g => g.Key == "gpu").Rows, r => r.De == "Boost-Takt");
        Assert.DoesNotContain(setup, g => g.Key.StartsWith("display") || g.Key is "net" or "smart");
        L.Set(UiLanguage.German);
    }

    [Fact]
    public void IntelPowerLimitsDecode()
    {
        // Einheiten 0xA0E03: 1/8 W, 1/1024 s. PL1 125 W über 56 s (Y 15, Z 3), PL2 253 W, beide an
        ulong limit = 1000UL | 0x8000 | 15UL << 17 | 3UL << 22 | 2024UL << 32 | 1UL << 47;
        var (pl1, tau, pl2) = CpuSensors.DecodePowerLimit(limit, 0xA0E03);
        Assert.Equal((125.0, 56.0, 253.0), (pl1, tau, pl2));
        Assert.True(double.IsNaN(CpuSensors.DecodePowerLimit(1000, 0xA0E03).Pl1)); // PL1 aus
    }

    [Fact]
    public unsafe void GpuVendorInterfacesMatchTheHeaders()
    {
        // AMD ADL: Strukturgrößen laut SDK (AdapterInfo 1572, PMLog 2052 …); sonst bleibt ADL aus
        Assert.True(Adl.SizesOk);
        Assert.True(double.IsNaN(Adl.Range(0, 1, 150)));
        Assert.Equal(65, Adl.Range(65, 1, 150));

        // Intel IGCL: Eintrag 24 Byte (bool @0, Einheit @4, Typ @8, Wert @16), mW in W, nicht unterstützt = leer
        byte* item = stackalloc byte[24];
        new Span<byte>(item, 24).Clear();
        item[0] = 1;
        *(int*)(item + 4) = 10;  // mW
        *(int*)(item + 8) = 9;   // double
        *(double*)(item + 16) = 5000;
        Assert.Equal(5.0, Igcl.Item(item, 0, out int units));
        Assert.Equal(10, units);
        *(int*)(item + 4) = 5;   // °C
        *(int*)(item + 8) = 5;   // uint32
        *(uint*)(item + 16) = 71;
        Assert.Equal(71, Igcl.Item(item, 0, out _));
        item[0] = 0;
        Assert.True(double.IsNaN(Igcl.Item(item, 0, out _)));
    }

    [Fact]
    public void IntelPackageTempKeepsTjMaxWhileThrottling()
    {
        Assert.Equal(70, CpuSensors.PackageTemp(30UL << 16, 100));           // 30 °C unter TjMax
        Assert.Equal(100, CpuSensors.PackageTemp(1, 100));                   // genau TjMax, drosselt (Bit 0)
        Assert.True(double.IsNaN(CpuSensors.PackageTemp(0, 100)));           // leeres Register
    }

    [Fact]
    public void CcdNumbersSurviveThePipe()
    {
        var r = new CpuReading(60, 80, double.NaN, double.NaN, [(0, 55.0), (2, 57.0)]);
        var back = System.Text.Json.JsonSerializer.Deserialize<SensorMessage>(System.Text.Json.JsonSerializer.Serialize(SensorMessage.From(r)))!.ToReading();
        Assert.Equal([(0, 55.0), (2, 57.0)], back.Ccds);
        // älterer Helfer ohne Nummern: der Reihe nach
        Assert.Equal([(0, 55.0), (1, 57.0)], new SensorMessage { C = [55, 57] }.ToReading().Ccds);
    }

    [Fact]
    public void HelperTaskRunsAsSystemAndNamesTheUser()
    {
        Assert.True(SensorSetup.Older("2.0.0-beta.1", "2.0.0"));  // Helfer aus der Beta: nach dem fertigen Release auffrischen
        Assert.False(SensorSetup.Older("2.0.0", "2.0.0-beta.1")); // eine Beta stuft die fertige Kopie nicht zurück
        Assert.True(SensorSetup.Older("1.9.7", "1.9.8"));
        Assert.False(SensorSetup.Older("1.9.8", "1.9.8"));
        Assert.False(SensorSetup.Older(null, "1.9.8"));
        var xml = System.Xml.Linq.XDocument.Parse(SensorSetup.TaskXml(@"C:\Program Files\Gimbo Bench\Sensoren\x.exe", "S-1-5-21-1-2-3-1001"));
        System.Xml.Linq.XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        // als SYSTEM: Umgebungsvariablen aus dem Benutzerkonto dürfen den Helfer mit Adminrechten nicht erreichen
        Assert.Equal("S-1-5-18", xml.Descendants(ns + "UserId").Single().Value);
        Assert.Empty(xml.Descendants(ns + "LogonType"));
        // der geschützte Entpackordner gilt schon für den ersten Prozess
        Assert.EndsWith(@"\cmd.exe", xml.Descendants(ns + "Command").Single().Value, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("/d /s /c \"set \"DOTNET_BUNDLE_EXTRACT_BASE_DIR=" + SensorSetup.RuntimeFolder
            + "\"&& \"C:\\Program Files\\Gimbo Bench\\Sensoren\\x.exe\" --sensors S-1-5-21-1-2-3-1001\"", xml.Descendants(ns + "Arguments").Single().Value);
        Assert.Contains("(A;;GRGX;;;S-1-5-21-1-2-3-1001)", xml.Descendants(ns + "SecurityDescriptor").Single().Value);
    }
}
