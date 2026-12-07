using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class DiskView : UserControl
{
    public DiskView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
