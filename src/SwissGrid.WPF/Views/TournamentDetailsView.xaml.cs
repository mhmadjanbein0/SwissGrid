using System.Windows;
using System.Windows.Controls;

namespace SwissGrid.WPF.Views;

/// <summary>
/// Layout only (see TournamentDetailsView.xaml). All logic is in the view model bound as DataContext.
/// </summary>
public partial class TournamentDetailsView : UserControl
{
    private const double TwoColumnWidth = 860;

    public TournamentDetailsView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Cards.Columns = e.NewSize.Width >= TwoColumnWidth ? 2 : 1;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        foreach (Border card in Cards.Children.OfType<Border>())
        {
            card.Margin = Cards.Columns == 2
                ? new Thickness(Cards.Children.IndexOf(card) == 0 ? 0 : 8, 0, Cards.Children.IndexOf(card) == 0 ? 8 : 0, 16)
                : new Thickness(0, 0, 0, 16);
        }
    }
}
