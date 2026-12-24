namespace HamrahSchool.Desktop.ViewModels;

public class ModulePageViewModel : ViewModelBase
{
    public string Title { get; }
    public string Description { get; }
    public string StatusText { get; }

    public ModulePageViewModel(
        string title,
        string description)
    {
        Title = title;
        Description = description;
        StatusText = "این بخش در حال آماده‌سازی است.";
    }
}