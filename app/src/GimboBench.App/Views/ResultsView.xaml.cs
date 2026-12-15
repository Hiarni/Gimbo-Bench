using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent(); // keine Einstellungen auf dieser Seite: kein AutoSave, sonst schriebe jeder Klick die Datei neu
    }
}
