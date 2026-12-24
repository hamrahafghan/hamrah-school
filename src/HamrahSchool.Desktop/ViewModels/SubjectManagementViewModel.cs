using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public sealed record SubjectOption(
    Guid Id,
    string Code,
    string Name,
    bool IsActive)
{
    public string StatusName => IsActive ? "فعال" : "غیرفعال";
}

public sealed record CurriculumOption(
    Guid Id,
    string Name,
    string EffectiveFromAcademicYear,
    bool IsActive,
    DateTime CreatedAtUtc,
    int SubjectCount)
{
    public string StatusName => IsActive ? "فعال" : "غیرفعال";
    public string DisplayName =>
        $"{Name} - سال {EffectiveFromAcademicYear}" +
        (IsActive ? " (فعال)" : "");
}

public sealed record GradeSubjectOption(
    Guid Id,
    Guid CurriculumPlanId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int GradeNumber,
    int WeeklyHours);

public partial class SubjectManagementViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private Guid? _editingSubjectId;

    public ObservableCollection<SubjectOption> Subjects { get; } = new();
    public ObservableCollection<CurriculumOption> Curricula { get; } = new();
    public ObservableCollection<GradeSubjectOption> GradeSubjects { get; } = new();
    public ObservableCollection<SubjectOption> ActiveSubjects { get; } = new();
    public ObservableCollection<int> GradeNumbers { get; } =
        new(Enumerable.Range(1, 12));

    [ObservableProperty] private bool isSystemAdmin;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private string successMessage = string.Empty;

    [ObservableProperty] private string subjectCode = string.Empty;
    [ObservableProperty] private string subjectName = string.Empty;
    [ObservableProperty] private string subjectFormTitle = "ثبت مضمون جدید";
    [ObservableProperty] private bool isEditingSubject;

    [ObservableProperty] private string curriculumName = string.Empty;
    [ObservableProperty] private string effectiveFromAcademicYear = string.Empty;

    [ObservableProperty] private CurriculumOption? selectedCurriculum;
    [ObservableProperty] private int selectedGradeNumber = 1;
    [ObservableProperty] private SubjectOption? selectedSubject;
    [ObservableProperty] private int weeklyHours = 2;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);
    public bool HasSubjects => Subjects.Count > 0;
    public bool HasGradeSubjects => GradeSubjects.Count > 0;

    public SubjectManagementViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    partial void OnErrorMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasError));

    partial void OnSuccessMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasSuccess));

    partial void OnSelectedCurriculumChanged(CurriculumOption? value) =>
        _ = LoadGradeSubjectsAsync();

    partial void OnSelectedGradeNumberChanged(int value) =>
        _ = LoadGradeSubjectsAsync();

    public async Task InitializeAsync()
    {
        await LoadAllAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAllAsync();
    }

    private async Task LoadAllAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var me = await _httpClient.GetFromJsonAsync<CurrentUserResponse>(
                "api/auth/me");

            IsSystemAdmin = me?.IsSystemAdmin == true;

            var subjectsTask =
                _httpClient.GetFromJsonAsync<SubjectOption[]>("api/subjects");

            var curriculaTask =
                _httpClient.GetFromJsonAsync<CurriculumOption[]>("api/curricula");

            await Task.WhenAll(subjectsTask, curriculaTask);

            Subjects.Clear();
            foreach (var item in subjectsTask.Result ?? Array.Empty<SubjectOption>())
                Subjects.Add(item);

            ActiveSubjects.Clear();
            foreach (var item in Subjects.Where(x => x.IsActive))
                ActiveSubjects.Add(item);

            Curricula.Clear();
            foreach (var item in curriculaTask.Result ?? Array.Empty<CurriculumOption>())
                Curricula.Add(item);

            if (SelectedCurriculum is null ||
                !Curricula.Any(x => x.Id == SelectedCurriculum.Id))
            {
                SelectedCurriculum =
                    Curricula.FirstOrDefault(x => x.IsActive)
                    ?? Curricula.FirstOrDefault();
            }
            else
            {
                SelectedCurriculum =
                    Curricula.First(x => x.Id == SelectedCurriculum.Id);
            }

            OnPropertyChanged(nameof(HasSubjects));
            await LoadGradeSubjectsAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد. اجرای API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان دریافت اطلاعات به پایان رسید.";
        }
        catch (JsonException)
        {
            ErrorMessage = "ساختار اطلاعات دریافتی از سرور معتبر نیست.";
        }
        catch (Exception)
        {
            ErrorMessage = "دریافت اطلاعات مضامین و نصاب‌ها انجام نشد.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadGradeSubjectsAsync()
    {
        GradeSubjects.Clear();
        OnPropertyChanged(nameof(HasGradeSubjects));

        if (SelectedCurriculum is null)
            return;

        try
        {
            var result = await _httpClient.GetFromJsonAsync<GradeSubjectOption[]>(
                $"api/curricula/{SelectedCurriculum.Id}/grades/{SelectedGradeNumber}/subjects");

            foreach (var item in result ?? Array.Empty<GradeSubjectOption>())
                GradeSubjects.Add(item);

            OnPropertyChanged(nameof(HasGradeSubjects));
        }
        catch
        {
            ErrorMessage = "دریافت مضامین این صنف انجام نشد.";
        }
    }

    [RelayCommand]
    private void NewSubject()
    {
        _editingSubjectId = null;
        IsEditingSubject = false;
        SubjectCode = string.Empty;
        SubjectName = string.Empty;
        SubjectFormTitle = "ثبت مضمون جدید";
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private void EditSubject(SubjectOption? subject)
    {
        if (subject is null || !IsSystemAdmin)
            return;

        _editingSubjectId = subject.Id;
        IsEditingSubject = true;
        SubjectCode = subject.Code;
        SubjectName = subject.Name;
        SubjectFormTitle = $"تغییر نام مضمون: {subject.Code}";
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveSubjectAsync()
    {
        if (!IsSystemAdmin || IsSaving)
            return;

        if (string.IsNullOrWhiteSpace(SubjectName))
        {
            ErrorMessage = "نام مضمون الزامی است.";
            return;
        }

        if (!_editingSubjectId.HasValue &&
            string.IsNullOrWhiteSpace(SubjectCode))
        {
            ErrorMessage = "کد مضمون الزامی است.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            HttpResponseMessage response;

            if (_editingSubjectId.HasValue)
            {
                response = await _httpClient.PutAsJsonAsync(
                    $"api/subjects/{_editingSubjectId.Value}",
                    new { Name = SubjectName.Trim() });
            }
            else
            {
                response = await _httpClient.PostAsJsonAsync(
                    "api/subjects",
                    new
                    {
                        Code = SubjectCode.Trim(),
                        Name = SubjectName.Trim()
                    });
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    ErrorMessage = await ReadErrorAsync(
                        response, "ذخیره مضمون انجام نشد.");
                    return;
                }
            }

            SuccessMessage = "اطلاعات مضمون با موفقیت ذخیره شد.";
            _editingSubjectId = null;
            IsEditingSubject = false;
            SubjectCode = string.Empty;
            SubjectName = string.Empty;
            SubjectFormTitle = "ثبت مضمون جدید";

            await LoadAllAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task DeactivateSubjectAsync(SubjectOption? subject)
    {
        if (!IsSystemAdmin || subject is null)
            return;

        try
        {
            using var response = await _httpClient.PatchAsync(
                $"api/subjects/{subject.Id}/deactivate", null);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "غیرفعال‌سازی مضمون انجام نشد.");
                return;
            }

            SuccessMessage = "مضمون غیرفعال شد.";
            await LoadAllAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
    }

    [RelayCommand]
    private async Task CreateCurriculumAsync()
    {
        if (!IsSystemAdmin || IsSaving)
            return;

        if (string.IsNullOrWhiteSpace(CurriculumName) ||
            string.IsNullOrWhiteSpace(EffectiveFromAcademicYear))
        {
            ErrorMessage = "نام نصاب و سال تعلیمی الزامی است.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/curricula",
                new
                {
                    Name = CurriculumName.Trim(),
                    EffectiveFromAcademicYear = EffectiveFromAcademicYear.Trim()
                });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "ایجاد نصاب درسی انجام نشد.");
                return;
            }

            CurriculumName = string.Empty;
            EffectiveFromAcademicYear = string.Empty;
            SuccessMessage = "نصاب جدید ایجاد شد. برای استفاده، آن را فعال کنید.";
            await LoadAllAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ActivateCurriculumAsync(CurriculumOption? curriculum)
    {
        if (!IsSystemAdmin || curriculum is null)
            return;

        try
        {
            using var response = await _httpClient.PostAsync(
                $"api/curricula/{curriculum.Id}/activate", null);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "فعال‌سازی نصاب انجام نشد.");
                return;
            }

            SuccessMessage = "نصاب درسی فعال شد.";
            await LoadAllAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
    }

    [RelayCommand]
    private async Task SaveGradeSubjectAsync()
    {
        if (!IsSystemAdmin || SelectedCurriculum is null || IsSaving)
            return;

        if (SelectedSubject is null)
        {
            ErrorMessage = "لطفاً مضمون را انتخاب کنید.";
            return;
        }

        if (WeeklyHours < 1 || WeeklyHours > 40)
        {
            ErrorMessage = "ساعات هفتگی باید بین ۱ تا ۴۰ باشد.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PutAsJsonAsync(
                $"api/curricula/{SelectedCurriculum.Id}/grades/{SelectedGradeNumber}/subjects",
                new
                {
                    SubjectId = SelectedSubject.Id,
                    WeeklyHours
                });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "ذخیره ساعات هفتگی انجام نشد.");
                return;
            }

            SuccessMessage = "مضمون و ساعات هفتگی ثبت شد.";
            await LoadGradeSubjectsAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static async Task<string> ReadErrorAsync(
        HttpResponseMessage response,
        string fallback)
    {
        try
        {
            var json = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.TryGetProperty(
                    "message", out var message))
                return message.GetString() ?? fallback;
        }
        catch
        {
        }

        return fallback;
    }

    private sealed record CurrentUserResponse(
        Guid UserId,
        string? UserName,
        bool IsSystemAdmin);
}
