using System.Windows.Controls;

namespace GimboBench.App.Views;

public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent();
        PageLayout.AutoSave(this);
    }
}
