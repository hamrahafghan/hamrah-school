using Avalonia;
using Avalonia.Controls;

namespace HamrahSchool.Desktop.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();

        ApplyResponsiveLayout();
    }

    private void DashboardView_OnSizeChanged(
        object? sender,
        SizeChangedEventArgs e)
    {
        ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        var statsWidth = StatsGrid.Bounds.Width;

        if (statsWidth <= 0)
            return;

        var statsColumns = statsWidth >= 1000
            ? 4
            : statsWidth >= 560
                ? 2
                : 1;

        ArrangeGrid(StatsGrid, statsColumns);

        var summaryWidth = SummaryGrid.Bounds.Width;

        if (summaryWidth <= 0)
            return;

        var summaryColumns = summaryWidth >= 700 ? 2 : 1;

        ArrangeGrid(SummaryGrid, summaryColumns);
    }

    private static void ArrangeGrid(Grid grid, int columnCount)
    {
        var children = grid.Children;

        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();

        for (var column = 0; column < columnCount; column++)
        {
            grid.ColumnDefinitions.Add(
                new ColumnDefinition(1, GridUnitType.Star));
        }

        var rowCount = (children.Count + columnCount - 1) / columnCount;

        for (var row = 0; row < rowCount; row++)
        {
            grid.RowDefinitions.Add(
                new RowDefinition(GridLength.Auto));
        }

        for (var index = 0; index < children.Count; index++)
        {
            Grid.SetColumn(children[index], index % columnCount);
            Grid.SetRow(children[index], index / columnCount);
        }
    }
}
