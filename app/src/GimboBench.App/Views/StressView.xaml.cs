using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class StressView : UserControl
{
    public StressView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
