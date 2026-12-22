using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Ein Schalter in den Bildeinstellungen der Weltenreise (Zone oder Technik).</summary>
public sealed partial class WorldToggle(string id, string name, string hint, bool on, Action<WorldToggle> changed) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Hint { get; } = hint;

    [ObservableProperty] private bool _isOn = on;

    partial void OnIsOnChanged(bool value) => changed(this);
}

public partial class MainViewModel
{
    /// <summary>Zonen der installierten Reise zum Ab- und Anwählen (Einzeltest).</summary>
    public ObservableCollection<WorldToggle> WorldZoneToggles { get; } = [];

    /// <summary>Abschaltbare Techniken; die Kennungen versteht die Welt (-GimboOff).</summary>
    public ObservableCollection<WorldToggle> WorldTechToggles { get; } = [];

    private static readonly (string Id, string De, string En, string HintDe, string HintEn)[] Techs =
    [
        ("megalights", "MegaLights", "MegaLights", "Viele Lichter mit Schatten (Gießhalle)", "Many shadowed lights (steelworks)"),
        ("volnebel", "Volumennebel", "Volumetric fog", "Nebel und Lichtstrahlen im Raum", "Fog and light shafts"),
        ("wolken", "Volumenwolken", "Volumetric clouds", "Sturmhimmel aus echten Wolken", "Storm sky made of real clouds"),
        ("spiegelungen", "Spiegelungen", "Reflections", "Lumen-Spiegelungen auf Wasser, Stahl und Glas", "Lumen reflections on water, steel and glass"),
        ("fell", "Strähnenfell", "Strand fur", "Fell aus einzelnen Strähnen (Tiere, Fellmeer)", "Fur made of individual strands (animals, fur sea)"),
        ("unschaerfe", "Unschärfe", "Motion blur and depth of field", "Bewegungs- und Tiefenunschärfe", "Motion blur and depth of field"),
    ];

    private bool _loadingToggles;

    private void LoadWorldToggles()
    {
        _loadingToggles = true;
        WorldZoneToggles.Clear();
        foreach (var c in TourWorld?.Info.Chapters ?? [])
            WorldZoneToggles.Add(new WorldToggle(c.Id, c.Name, c.Description, !Settings.GpuSkipZones.Contains(c.Id), ToggleChanged));
        WorldTechToggles.Clear();
        foreach (var t in Techs)
            WorldTechToggles.Add(new WorldToggle(t.Id, L.T(t.De, t.En), L.T(t.HintDe, t.HintEn), !Settings.GpuOff.Contains(t.Id), ToggleChanged));
        _loadingToggles = false;
    }

    private void ToggleChanged(WorldToggle t)
    {
        if (_loadingToggles) return;
        if (WorldZoneToggles.Contains(t))
        {
            // mindestens eine Zone bleibt an, sonst gäbe es nichts zu messen
            if (!t.IsOn && WorldZoneToggles.All(z => !z.IsOn))
            {
                t.IsOn = true;
                return;
            }
            Settings.GpuSkipZones = [.. WorldZoneToggles.Where(z => !z.IsOn).Select(z => z.Id)];
        }
        else
        {
            Settings.GpuOff = [.. WorldTechToggles.Where(z => !z.IsOn).Select(z => z.Id)];
        }
        SettingsChanged();
    }
}
