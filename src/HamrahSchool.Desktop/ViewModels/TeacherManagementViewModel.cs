using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public sealed record TeacherGenderOption(int Value, string Name);

public sealed record TeacherListItemViewModel(
    Guid Id,
    string TeacherNumber,
    string FirstName,
    string LastName,
    string FatherName,
    string? GrandfatherName,
    int Gender,
    string? NationalId,
    string? PhoneNumber,
    int WeeklyTeachingHours,
    bool HasPrimaryClassroomQualification,
    bool IsActive)
{
    public string FullName => $"{FirstName} {LastName}";
    public string GenderName => Gender == 1 ? "مرد" : "زن";
    public string StatusName => IsActive ? "فعال" : "غیرفعال";
    public string ToggleActionName => IsActive ? "غیرفعال‌سازی" : "فعال‌سازی";
}

public partial class TeacherManagementViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private Guid? _schoolId;
    private Guid? _editingTeacherId;

    public ObservableCollection<TeacherListItemViewModel> Teachers { get; } = new();

    public ObservableCollection<TeacherGenderOption> GenderOptions { get; } = new()
    {
        new(1, "مرد"),
        new(2, "زن")
    };

    public ObservableCollection<string> StatusOptions { get; } = new()
    {
        "همه", "فعال", "غیرفعال"
    };

    public ObservableCollection<int> WeeklyTeachingHourOptions { get; } =
        new(Enumerable.Range(24, 7));

    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedStatus = "فعال";
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private string successMessage = string.Empty;
    [ObservableProperty] private string schoolName = string.Empty;
    [ObservableProperty] private bool isFormVisible;
    [ObservableProperty] private string formTitle = "ثبت استاد جدید";
    [ObservableProperty] private string firstName = string.Empty;
    [ObservableProperty] private string lastName = string.Empty;
    [ObservableProperty] private string fatherName = string.Empty;
    [ObservableProperty] private string grandfatherName = string.Empty;
    [ObservableProperty] private TeacherGenderOption? selectedGender;
    [ObservableProperty] private string dateOfBirth = string.Empty;
    [ObservableProperty] private string nationalId = string.Empty;
    [ObservableProperty] private string phoneNumber = string.Empty;
    [ObservableProperty] private string permanentAddress = string.Empty;
    [ObservableProperty] private string currentAddress = string.Empty;
    [ObservableProperty] private int weeklyTeachingHours = 30;
    [ObservableProperty] private bool hasPrimaryClassroomQualification;

    public int TotalTeachers { get; private set; }
    public int DisplayedTeachers => Teachers.Count;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);
    public bool HasNoTeachers => !IsLoading && Teachers.Count == 0 && _schoolId.HasValue;

    public TeacherManagementViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;
        SelectedGender = GenderOptions[0];
    }

    partial void OnErrorMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasError));

    partial void OnSuccessMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasSuccess));

    partial void OnIsLoadingChanged(bool value) =>
        OnPropertyChanged(nameof(HasNoTeachers));

    public void ClearContext()
    {
        _schoolId = null;
        SchoolName = string.Empty;
        Teachers.Clear();
        TotalTeachers = 0;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        IsFormVisible = false;
        NotifyCounts();
    }

    public async Task LoadAsync(Guid schoolId, string selectedSchoolName)
    {
        _schoolId = schoolId;
        SchoolName = selectedSchoolName;
        await LoadTeachersAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadTeachersAsync();

    [RelayCommand]
    private async Task SearchAsync() => await LoadTeachersAsync();

    private async Task LoadTeachersAsync()
    {
        if (!_schoolId.HasValue || IsLoading)
            return;

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var query =
                $"?page=1&pageSize=100&search={Uri.EscapeDataString(SearchText.Trim())}";

            if (SelectedStatus == "فعال")
                query += "&isActive=true";
            else if (SelectedStatus == "غیرفعال")
                query += "&isActive=false";

            using var response = await _httpClient.GetAsync(
                $"api/schools/{_schoolId.Value}/teachers{query}");

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "دریافت فهرست استادان انجام نشد.");
                return;
            }

            var result =
                await response.Content.ReadFromJsonAsync<TeacherListApiResponse>();

            Teachers.Clear();

            if (result?.Items is not null)
            {
                foreach (var teacher in result.Items)
                {
                    Teachers.Add(new TeacherListItemViewModel(
                        teacher.Id,
                        teacher.TeacherNumber,
                        teacher.FirstName,
                        teacher.LastName,
                        teacher.FatherName,
                        teacher.GrandfatherName,
                        teacher.Gender,
                        teacher.NationalId,
                        teacher.PhoneNumber,
                        teacher.WeeklyTeachingHours,
                        teacher.HasPrimaryClassroomQualification,
                        teacher.IsActive));
                }
            }

            TotalTeachers = result?.TotalCount ?? Teachers.Count;
            NotifyCounts();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد. اجرای API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان انتظار برای دریافت اطلاعات به پایان رسید.";
        }
        catch (JsonException)
        {
            ErrorMessage = "ساختار اطلاعات دریافتی از سرور معتبر نیست.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void ShowCreateForm()
    {
        _editingTeacherId = null;
        ResetForm();
        FormTitle = "ثبت استاد جدید";
        IsFormVisible = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private void EditTeacher(TeacherListItemViewModel? teacher)
    {
        if (teacher is null)
            return;

        _editingTeacherId = teacher.Id;
        FirstName = teacher.FirstName;
        LastName = teacher.LastName;
        FatherName = teacher.FatherName;
        GrandfatherName = teacher.GrandfatherName ?? string.Empty;
        SelectedGender = teacher.Gender == 2 ? GenderOptions[1] : GenderOptions[0];
        DateOfBirth = string.Empty;
        NationalId = teacher.NationalId ?? string.Empty;
        PhoneNumber = teacher.PhoneNumber ?? string.Empty;
        PermanentAddress = string.Empty;
        CurrentAddress = string.Empty;
        WeeklyTeachingHours = teacher.WeeklyTeachingHours;
        HasPrimaryClassroomQualification =
            teacher.HasPrimaryClassroomQualification;
        FormTitle = $"ویرایش استاد {teacher.TeacherNumber}";
        IsFormVisible = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        _ = LoadTeacherDetailsAsync(teacher.Id);
    }

    private async Task LoadTeacherDetailsAsync(Guid teacherId)
    {
        if (!_schoolId.HasValue)
            return;

        try
        {
            using var response = await _httpClient.GetAsync(
                $"api/schools/{_schoolId.Value}/teachers/{teacherId}");

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "دریافت جزئیات استاد انجام نشد.");
                return;
            }

            var teacher =
                await response.Content.ReadFromJsonAsync<TeacherApiResponse>();

            if (teacher is null || _editingTeacherId != teacherId)
                return;

            DateOfBirth = teacher.DateOfBirth?.ToString(
                "yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

            PermanentAddress = teacher.PermanentAddress ?? string.Empty;
            CurrentAddress = teacher.CurrentAddress ?? string.Empty;
            WeeklyTeachingHours = teacher.WeeklyTeachingHours;
            HasPrimaryClassroomQualification =
                teacher.HasPrimaryClassroomQualification;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            ErrorMessage = "دریافت جزئیات کامل استاد ممکن نشد.";
        }
    }

    [RelayCommand]
    private void CancelForm()
    {
        IsFormVisible = false;
        ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!_schoolId.HasValue || IsSaving)
            return;

        if (string.IsNullOrWhiteSpace(FirstName) ||
            string.IsNullOrWhiteSpace(LastName) ||
            string.IsNullOrWhiteSpace(FatherName))
        {
            ErrorMessage = "نام، تخلص و نام پدر استاد الزامی است.";
            return;
        }

        if (SelectedGender is null)
        {
            ErrorMessage = "لطفاً جنسیت استاد را انتخاب کنید.";
            return;
        }

        DateOnly? parsedDate = null;

        if (!string.IsNullOrWhiteSpace(DateOfBirth))
        {
            if (!DateOnly.TryParseExact(
                DateOfBirth.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
            {
                ErrorMessage =
                    "تاریخ تولد را با ارقام انگلیسی به شکل YYYY-MM-DD وارد کنید.";
                return;
            }

            parsedDate = date;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var request = new TeacherRequest(
            FirstName.Trim(),
            LastName.Trim(),
            FatherName.Trim(),
            NullIfEmpty(GrandfatherName),
            SelectedGender.Value,
            parsedDate,
            NullIfEmpty(NationalId),
            NullIfEmpty(PhoneNumber),
            NullIfEmpty(PermanentAddress),
            NullIfEmpty(CurrentAddress),
            WeeklyTeachingHours,
            HasPrimaryClassroomQualification);

        try
        {
            using var response = _editingTeacherId.HasValue
                ? await _httpClient.PutAsJsonAsync(
                    $"api/schools/{_schoolId.Value}/teachers/{_editingTeacherId.Value}",
                    request)
                : await _httpClient.PostAsJsonAsync(
                    $"api/schools/{_schoolId.Value}/teachers",
                    request);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "ذخیره اطلاعات استاد انجام نشد.");
                return;
            }

            var wasEditing = _editingTeacherId.HasValue;
            _editingTeacherId = null;
            IsFormVisible = false;

            SuccessMessage = wasEditing
                ? "اطلاعات استاد با موفقیت ویرایش شد."
                : "استاد جدید با موفقیت ثبت شد.";

            await LoadTeachersAsync();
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
    private async Task ToggleActiveAsync(TeacherListItemViewModel? teacher)
    {
        if (teacher is null || !_schoolId.HasValue)
            return;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var action = teacher.IsActive ? "deactivate" : "activate";

        try
        {
            using var response = await _httpClient.PatchAsync(
                $"api/schools/{_schoolId.Value}/teachers/{teacher.Id}/{action}",
                null);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "تغییر وضعیت استاد انجام نشد.");
                return;
            }

            SuccessMessage = teacher.IsActive
                ? "استاد غیرفعال شد."
                : "استاد دوباره فعال شد.";

            await LoadTeachersAsync();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد.";
        }
    }

    private void ResetForm()
    {
        FirstName = string.Empty;
        LastName = string.Empty;
        FatherName = string.Empty;
        GrandfatherName = string.Empty;
        SelectedGender = GenderOptions[0];
        DateOfBirth = string.Empty;
        NationalId = string.Empty;
        PhoneNumber = string.Empty;
        PermanentAddress = string.Empty;
        CurrentAddress = string.Empty;
        WeeklyTeachingHours = 30;
        HasPrimaryClassroomQualification = false;
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(TotalTeachers));
        OnPropertyChanged(nameof(DisplayedTeachers));
        OnPropertyChanged(nameof(HasNoTeachers));
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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

    private sealed record TeacherListApiResponse(
        List<TeacherApiResponse> Items,
        int TotalCount,
        int Page,
        int PageSize);

    private sealed record TeacherApiResponse(
        Guid Id,
        Guid SchoolId,
        string TeacherNumber,
        string FirstName,
        string LastName,
        string FatherName,
        string? GrandfatherName,
        int Gender,
        DateOnly? DateOfBirth,
        string? NationalId,
        string? PhoneNumber,
        string? PermanentAddress,
        string? CurrentAddress,
        string? PhotoPath,
        int WeeklyTeachingHours,
        bool HasPrimaryClassroomQualification,
        DateTime CreatedAtUtc,
        bool IsActive);

    private sealed record TeacherRequest(
        string FirstName,
        string LastName,
        string FatherName,
        string? GrandfatherName,
        int Gender,
        DateOnly? DateOfBirth,
        string? NationalId,
        string? PhoneNumber,
        string? PermanentAddress,
        string? CurrentAddress,
        int WeeklyTeachingHours,
        bool HasPrimaryClassroomQualification);
}
