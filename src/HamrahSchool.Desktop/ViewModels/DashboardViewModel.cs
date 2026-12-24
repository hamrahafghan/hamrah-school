using System;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly Action<string> _navigate;

    public DashboardViewModel(Action<string> navigate)
    {
        _navigate = navigate;
    }

    [RelayCommand]
    private void Navigate(string? page)
    {
        if (string.IsNullOrWhiteSpace(page))
            return;

        _navigate(page);
    }
}