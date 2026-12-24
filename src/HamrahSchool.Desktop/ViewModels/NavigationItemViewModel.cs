using System;
using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public partial class NavigationItemViewModel : ObservableObject
{
    private readonly Action<string> _navigate;

    public string Key { get; }
    public string Title { get; }

    public ICommand NavigateCommand { get; }

    [ObservableProperty]
    private bool isSelected;

    public IBrush Background =>
        IsSelected
            ? Brush.Parse("#24517D")
            : Brushes.Transparent;

    public IBrush Foreground =>
        IsSelected
            ? Brushes.White
            : Brush.Parse("#E0E9F3");

    public NavigationItemViewModel(
        string key,
        string title,
        Action<string> navigate)
    {
        Key = key;
        Title = title;
        _navigate = navigate;

        NavigateCommand = new RelayCommand(
            () => _navigate(Key));
    }

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(Background));
        OnPropertyChanged(nameof(Foreground));
    }
}