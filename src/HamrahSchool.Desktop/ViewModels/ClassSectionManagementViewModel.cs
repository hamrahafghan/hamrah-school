using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public sealed record GradeOptionViewModel(
    Guid Id,
    int GradeNumber,
    string Name)
{
    public string DisplayName => Name;
}

public sealed record ClassSectionItemViewModel(
    Guid Id,
    Guid GradeId,
    int GradeNumber,
    string GradeName,
    string Name,
    bool IsActive)
{
    public string StatusName => IsActive ? "فعال" : "غیرفعال";
    public string ToggleActionName => IsActive ? "غیرفعال‌سازی" : "فعال‌سازی";
}

public partial class ClassSectionManagementViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;

    private Guid? _schoolId;
    private Guid? _academicYearId;
    private Guid? _editingSectionId;
    private int _loadVersion;

    public ObservableCollection<GradeOptionViewModel> Grades { get; } = new();

    public ObservableCollection<ClassSectionItemViewModel> Sections { get; } = new();

    public ObservableCollection<ClassSectionItemViewModel> DisplayedSections { get; } = new();

    [ObservableProperty]
    private GradeOptionViewModel? selectedGrade;

    [ObservableProperty]
    private string schoolName = string.Empty;

    [ObservableProperty]
    private string academicYearName = string.Empty;

    [ObservableProperty]
    private string sectionName = string.Empty;

    [ObservableProperty]
    private string formTitle = "ثبت بخش جدید";

    [ObservableProperty]
    private bool isFormVisible;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool isSaving;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private string successMessage = string.Empty;

    public int TotalSections => Sections.Count;

    public int ActiveSections => Sections.Count(x => x.IsActive);

    public int DisplayedSectionsCount => DisplayedSections.Count;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);

    public bool HasNoSections =>
        !IsLoading &&
        SelectedGrade is not null &&
        DisplayedSections.Count == 0;

    public ClassSectionManagementViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    partial void OnErrorMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasError));

    partial void OnSuccessMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasSuccess));

    partial void OnIsLoadingChanged(bool value) =>
        OnPropertyChanged(nameof(HasNoSections));

    partial void OnSelectedGradeChanged(GradeOptionViewModel? value)
    {
        RefreshDisplayedSections();
        IsFormVisible = false;
        SectionName = string.Empty;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    public void ClearContext()
    {
        _loadVersion++;
        _schoolId = null;
        _academicYearId = null;
        _editingSectionId = null;

        SchoolName = string.Empty;
        AcademicYearName = string.Empty;

        Grades.Clear();
        Sections.Clear();
        DisplayedSections.Clear();

        SelectedGrade = null;
        SectionName = string.Empty;
        IsFormVisible = false;
        IsLoading = false;
        IsSaving = false;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        NotifyCounts();
    }

    public async Task LoadAsync(
        Guid schoolId,
        string selectedSchoolName,
        Guid academicYearId,
        string selectedAcademicYearName)
    {
        _schoolId = schoolId;
        _academicYearId = academicYearId;

        SchoolName = selectedSchoolName;
        AcademicYearName = selectedAcademicYearName;

        await LoadDataAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadDataAsync();
    }

    [RelayCommand]
    private void ShowCreateForm()
    {
        if (SelectedGrade is null)
        {
            ErrorMessage = "ابتدا صنف موردنظر را انتخاب کنید.";
            return;
        }

        _editingSectionId = null;
        SectionName = string.Empty;
        FormTitle = $"ثبت بخش جدید برای {SelectedGrade.Name}";
        IsFormVisible = true;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private void EditSection(ClassSectionItemViewModel? section)
    {
        if (section is null)
            return;

        _editingSectionId = section.Id;
        SectionName = section.Name;
        FormTitle = $"ویرایش بخش {section.Name}";
        IsFormVisible = true;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private void CancelForm()
    {
        IsFormVisible = false;
        SectionName = string.Empty;
        _editingSectionId = null;
        ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!_schoolId.HasValue || !_academicYearId.HasValue || IsSaving)
            return;

        if (SelectedGrade is null && !_editingSectionId.HasValue)
        {
            ErrorMessage = "لطفاً صنف را انتخاب کنید.";
            return;
        }

        var name = SectionName.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            ErrorMessage = "نام بخش صنفی الزامی است.";
            return;
        }

        if (name.Length > 50)
        {
            ErrorMessage = "نام بخش نمی‌تواند بیشتر از ۵۰ حرف باشد.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var editingId = _editingSectionId;

        try
        {
            HttpResponseMessage response;

            if (editingId.HasValue)
            {
                response = await _httpClient.PutAsJsonAsync(
                    $"api/schools/{_schoolId.Value}/academic-years/{_academicYearId.Value}/sections/{editingId.Value}",
                    new UpdateSectionRequest(name));
            }
            else
            {
                response = await _httpClient.PostAsJsonAsync(
                    $"api/schools/{_schoolId.Value}/academic-years/{_academicYearId.Value}/sections",
                    new CreateSectionRequest(SelectedGrade!.Id, name));
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    ErrorMessage = await ReadErrorAsync(
                        response,
                        "ذخیره اطلاعات بخش صنفی انجام نشد.");
                    return;
                }
            }

            IsFormVisible = false;
            _editingSectionId = null;
            SectionName = string.Empty;

            SuccessMessage = editingId.HasValue
                ? "نام بخش با موفقیت ویرایش شد."
                : "بخش جدید با موفقیت ثبت شد.";

            await LoadDataAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان انتظار برای ذخیره اطلاعات به پایان رسید.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ToggleActiveAsync(ClassSectionItemViewModel? section)
    {
        if (section is null || !_schoolId.HasValue || !_academicYearId.HasValue)
            return;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var action = section.IsActive ? "deactivate" : "activate";

        try
        {
            using var response = await _httpClient.PutAsync(
                $"api/schools/{_schoolId.Value}/academic-years/{_academicYearId.Value}/sections/{section.Id}/{action}",
                null);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response,
                    "تغییر وضعیت بخش صنفی انجام نشد.");
                return;
            }

            SuccessMessage = section.IsActive
                ? "بخش صنفی غیرفعال شد."
                : "بخش صنفی فعال شد.";

            await LoadDataAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان انتظار برای تغییر وضعیت به پایان رسید.";
        }
    }

    private async Task LoadDataAsync()
    {
        if (!_schoolId.HasValue || !_academicYearId.HasValue || IsLoading)
            return;

        var schoolId = _schoolId.Value;
        var academicYearId = _academicYearId.Value;
        var version = ++_loadVersion;

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var gradesTask = _httpClient.GetFromJsonAsync<GradeApiResponse[]>(
                $"api/schools/{schoolId}/grades");

            var sectionsTask = _httpClient.GetFromJsonAsync<SectionApiResponse[]>(
                $"api/schools/{schoolId}/academic-years/{academicYearId}/sections");

            await Task.WhenAll(gradesTask, sectionsTask);

            if (version != _loadVersion ||
                _schoolId != schoolId ||
                _academicYearId != academicYearId)
                return;

            var previousGradeId = SelectedGrade?.Id;

            var grades = await gradesTask ?? Array.Empty<GradeApiResponse>();
            var sections = await sectionsTask ?? Array.Empty<SectionApiResponse>();

            Grades.Clear();

            foreach (var grade in grades.OrderBy(x => x.GradeNumber))
            {
                Grades.Add(new GradeOptionViewModel(
                    grade.Id,
                    grade.GradeNumber,
                    grade.Name));
            }

            Sections.Clear();

            foreach (var section in sections.OrderBy(x => x.GradeNumber).ThenBy(x => x.Name))
            {
                Sections.Add(new ClassSectionItemViewModel(
                    section.Id,
                    section.GradeId,
                    section.GradeNumber,
                    section.GradeName,
                    section.Name,
                    section.IsActive));
            }

            SelectedGrade = Grades.FirstOrDefault(x => x.Id == previousGradeId)
                            ?? Grades.FirstOrDefault();

            RefreshDisplayedSections();
            NotifyCounts();
        }
        catch (HttpRequestException)
        {
            if (version == _loadVersion)
                ErrorMessage = "ارتباط با سرور برقرار نشد. اجرای API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            if (version == _loadVersion)
                ErrorMessage = "زمان دریافت اطلاعات صنف‌ها و بخش‌ها به پایان رسید.";
        }
        catch (JsonException)
        {
            if (version == _loadVersion)
                ErrorMessage = "ساختار اطلاعات دریافتی از سرور معتبر نیست.";
        }
        finally
        {
            if (version == _loadVersion)
                IsLoading = false;
        }
    }

    private void RefreshDisplayedSections()
    {
        DisplayedSections.Clear();

        if (SelectedGrade is not null)
        {
            foreach (var section in Sections.Where(
                         x => x.GradeId == SelectedGrade.Id)
                     .OrderBy(x => x.Name))
            {
                DisplayedSections.Add(section);
            }
        }

        OnPropertyChanged(nameof(DisplayedSectionsCount));
        OnPropertyChanged(nameof(HasNoSections));
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(TotalSections));
        OnPropertyChanged(nameof(ActiveSections));
        OnPropertyChanged(nameof(DisplayedSectionsCount));
        OnPropertyChanged(nameof(HasNoSections));
    }

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response,
        string fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            if (document.RootElement.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.String)
                return message.GetString() ?? fallback;

            if (document.RootElement.TryGetProperty("title", out var title) &&
                title.ValueKind == JsonValueKind.String)
                return title.GetString() ?? fallback;
        }
        catch (JsonException)
        {
        }

        return $"{fallback} کد پاسخ: {(int)response.StatusCode}";
    }

    private sealed record GradeApiResponse(
        Guid Id,
        int GradeNumber,
        string Name);

    private sealed record SectionApiResponse(
        Guid Id,
        Guid AcademicYearId,
        string AcademicYearName,
        Guid GradeId,
        int GradeNumber,
        string GradeName,
        string Name,
        DateTime CreatedAtUtc,
        bool IsActive);

    private sealed record CreateSectionRequest(Guid GradeId, string Name);

    private sealed record UpdateSectionRequest(string Name);
}
