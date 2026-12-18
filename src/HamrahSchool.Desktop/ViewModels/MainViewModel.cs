using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private string pageTitle = "داشبورد";

    [ObservableProperty]
    private string selectedPage = "داشبورد";

    [RelayCommand]
    private void Navigate(string? page)
    {
        if (string.IsNullOrWhiteSpace(page))
            return;

        SelectedPage = page;
        PageTitle = page;
    }
}
