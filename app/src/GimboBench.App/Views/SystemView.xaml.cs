using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class SystemView : UserControl
{
    public SystemView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
