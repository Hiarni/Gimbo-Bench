using System.Windows;
using GimboBench.Core.Util;
using Forms = System.Windows.Forms;

namespace GimboBench.App.Services;

/// <summary>Symbol im Infobereich mit kurzem Menü (Öffnen, Komplett-Test, Beenden) und Hinweis bei laufendem Test.</summary>
public sealed class Tray : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _run;

    public Tray(Action open, Action runAll, Action exit)
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/GimboBench-tray.ico"))?.Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = stream != null ? new System.Drawing.Icon(stream) : System.Drawing.SystemIcons.Application,
            Text = "Gimbo Bench",
        };
        var menu = new Forms.ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add(L.T("Öffnen", "Open"), null, (_, _) => open());
        _run = new Forms.ToolStripMenuItem(L.T("Komplett-Test starten", "Run full benchmark"), null, (_, _) => runAll());
        menu.Items.Add(_run);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.T("Beenden", "Exit"), null, (_, _) => exit());
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    /// <summary>Hinweistext beim Überfahren (höchstens 127 Zeichen).</summary>
    public void SetStatus(string text, bool busy)
    {
        var t = string.IsNullOrEmpty(text) ? "Gimbo Bench" : "Gimbo Bench · " + text;
        _icon.Text = t.Length > 127 ? t[..127] : t;
        _run.Enabled = !busy;
    }

    public void Balloon(string title, string text)
    {
        if (!_icon.Visible) return;
        _icon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
