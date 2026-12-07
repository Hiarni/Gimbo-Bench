using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class GpuView : UserControl
{
    public GpuView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
