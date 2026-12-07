using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
