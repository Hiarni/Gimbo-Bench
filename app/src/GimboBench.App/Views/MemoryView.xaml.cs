using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class MemoryView : UserControl
{
    public MemoryView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
