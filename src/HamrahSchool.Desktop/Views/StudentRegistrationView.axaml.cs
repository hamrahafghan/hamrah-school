using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace HamrahSchool.Desktop.Views;

public partial class StudentRegistrationView : UserControl
{
    private List<Grid>? _responsiveGrids;
    private int _currentColumnCount;

    public StudentRegistrationView()
    {
        InitializeComponent();
    }

    private void StudentRegistrationView_OnSizeChanged(
        object? sender,
        SizeChangedEventArgs e)
    {
        ApplyResponsiveLayout(e.NewSize.Width);
    }

    private void ApplyResponsiveLayout(double availableWidth)
    {
        if (availableWidth <= 0)
            return;

        _responsiveGrids ??= this.GetVisualDescendants()
            .OfType<Grid>()
            .Where(IsTwoColumnFormGrid)
            .ToList();

        var columnCount = availableWidth < 760 ? 1 : 2;

        if (_currentColumnCount == columnCount)
            return;

        foreach (var grid in _responsiveGrids)
            ArrangeGrid(grid, columnCount);

        _currentColumnCount = columnCount;
    }

    private static bool IsTwoColumnFormGrid(Grid grid)
    {
        return grid.ColumnDefinitions.Count == 2
            && grid.ColumnDefinitions.All(
                column => column.Width.GridUnitType == GridUnitType.Star);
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
