using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class CpuView : UserControl
{
    public CpuView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
