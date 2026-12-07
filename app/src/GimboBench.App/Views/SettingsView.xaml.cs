using System.Windows;
using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }

    private void Licenses_Click(object sender, RoutedEventArgs e)
    {
        if (LicenseText.Visibility == Visibility.Visible)
        {
            LicenseText.Visibility = Visibility.Collapsed;
            return;
        }
        var asm = typeof(App).Assembly;
        string Read(string name)
        {
            using var s = asm.GetManifestResourceStream(name);
            return s == null ? "" : new StreamReader(s).ReadToEnd();
        }
        LicenseText.Text = Read("LICENSE.txt") + "\n\n" + Read("THIRD-PARTY-NOTICES.txt");
        LicenseText.Visibility = Visibility.Visible;
    }
}
