using GimboBench.Core.Sensors;
using GimboBench.Core.Bench;
using GimboBench.Core.LowLevel;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.Tests;

/// <summary>Tests zu Sensor-Helfer, Laufwerkszustand, Arbeitsspeicher-Ergänzung und Referenz-PC (1.3.0).</summary>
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
        Assert.Equal((0x59B00u, 12), CpuSensors.CcdLayout(0x19, 0x61)); // Zen 4 Raphael
        Assert.Equal((0x59B00u, 12), CpuSensors.CcdLayout(0x1A, 0x44)); // Zen 5 Granite Ridge
        Assert.Equal((0x5A010u, 0x5A00Cu), CpuSensors.SviPlanes(0x19, 0x21));
        Assert.Equal((0u, 0u), CpuSensors.SviPlanes(0x19, 0x61)); // SVI3: keine Telemetrie
    }

    [Fact]
    public void DiskConditionFlagsProblems()
    {
        L.Set(UiLanguage.German);
        Assert.Equal("gut", DiskHealth.Condition(new DiskHealthInfo(0, "Test", "NVMe") { LifeLeft = 98, Temp = 40 }));
        Assert.Contains("ersetzte Sektoren", DiskHealth.Condition(new DiskHealthInfo(0, "Test", "NVMe") { Reallocated = 3 }));
        Assert.Contains("kaum noch Lebensdauer", DiskHealth.Condition(new DiskHealthInfo(0, "Test", "NVMe") { LifeLeft = 5 }));
    }

    [Fact]
    public void SataWrittenUnitsDependOnMaker()
    {
        // WD und SanDisk zählen GiB, andere Sektoren zu 512 Byte
        Assert.Equal(17_600 * 1073741824.0, DiskHealth.Written("WD Blue SA510 2.5 1000GB", 17_600, 0));
        Assert.Equal(1000 * 512.0, DiskHealth.Written("Samsung SSD 870 EVO", 1000, 0));
        Assert.True(double.IsNaN(DiskHealth.Written("x", 0, 0)));
        Assert.True(double.IsNaN(DiskHealth.Written("Unbekannte SSD 1TB", 5000, 0)));
        // Takt: einzelner Ausreißer beim Aufwachen fällt weg, anhaltender Übertakter-Takt bleibt
        Assert.Equal(5200, SensorHub.Plausible(5200, double.NaN));
        Assert.True(double.IsNaN(SensorHub.Plausible(10400, 4500)));
        Assert.True(double.IsNaN(SensorHub.Plausible(7200, 4500)));
        Assert.Equal(7250, SensorHub.Plausible(7250, 7200));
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
}
