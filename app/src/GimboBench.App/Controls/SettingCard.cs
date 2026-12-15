using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Wpf.Ui.Controls;

namespace GimboBench.App.Controls;

/// <summary>
/// Eine Einstellung als Zeile in einer <see cref="SettingGroup"/>: graues Symbol, Titel, Beschreibung, rechts der Schalter
/// oder die Auswahl (Inhalt). Gemeinsamer Stil der Gimbo-Programme, Aussehen in App.xaml.
/// </summary>
public sealed class SettingCard : ContentControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(string), typeof(SettingCard), new PropertyMetadata(""));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingCard), new PropertyMetadata(""));

    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(SymbolRegular), typeof(SettingCard), new PropertyMetadata(SymbolRegular.Empty));

    public static readonly DependencyProperty WideProperty =
        DependencyProperty.Register(nameof(Wide), typeof(bool), typeof(SettingCard), new PropertyMetadata(false));

    public static readonly DependencyProperty SubProperty =
        DependencyProperty.Register(nameof(Sub), typeof(bool), typeof(SettingCard), new PropertyMetadata(false));

    public static readonly DependencyProperty HelpProperty =
        DependencyProperty.Register(nameof(Help), typeof(string), typeof(SettingCard), new PropertyMetadata("", OnHelpChanged));

    /// <summary>Bildschirmleser: Schalter und Auswahl tragen den Titel der Zeile als Namen, sonst hieße es nur „Umschalter, an“.</summary>
    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        // nur Schalter und Auswahl: ein Knopf („Zurücksetzen“) hat seinen eigenen Text als Namen
        if (newContent is System.Windows.Controls.Primitives.ToggleButton or ComboBox && newContent is FrameworkElement fe
            && string.IsNullOrEmpty(AutomationProperties.GetName(fe)))
            fe.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(Header)) { Source = this });
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public SymbolRegular Icon
    {
        get => (SymbolRegular)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Inhalt unter dem Text statt rechts daneben (für breite Auswahlen).</summary>
    public bool Wide
    {
        get => (bool)GetValue(WideProperty);
        set => SetValue(WideProperty, value);
    }

    /// <summary>Hängt von der Zeile darüber ab: eingerückt, ohne Symbol.</summary>
    public bool Sub
    {
        get => (bool)GetValue(SubProperty);
        set => SetValue(SubProperty, value);
    }

    /// <summary>Ausführliche Erklärung: Hinweis über der ganzen Zeile, ein kleines Info-Symbol zeigt, dass es ihn gibt.</summary>
    public string Help
    {
        get => (string)GetValue(HelpProperty);
        set => SetValue(HelpProperty, value);
    }

    private static void OnHelpChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (SettingCard)d;
        if (e.NewValue is string { Length: > 0 } text)
        {
            card.ToolTip = text;
            ToolTipService.SetShowDuration(card, 60000);
            ToolTipService.SetInitialShowDelay(card, 350);
        }
        else card.ClearValue(ToolTipProperty);
    }
}
