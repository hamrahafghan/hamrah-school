using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public sealed record StudentRegistrationSectionOption(
    Guid Id,
    string GradeName,
    string SectionName)
{
    public string DisplayName => $"{GradeName} - {SectionName}";
}

public partial class StudentRegistrationViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private readonly Action<string> _navigate;

    private Guid? _schoolId;
    private Guid? _academicYearId;
    private bool _isYearActive;

    public ObservableCollection<StudentRegistrationSectionOption>
        Sections { get; } = new();

    [ObservableProperty]
    private StudentRegistrationSectionOption? selectedSection;

    [ObservableProperty]
    private string schoolName = string.Empty;

    [ObservableProperty]
    private string academicYearName = string.Empty;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string fatherName = string.Empty;

    [ObservableProperty]
    private string grandfatherName = string.Empty;

    [ObservableProperty]
    private string motherName = string.Empty;

    [ObservableProperty]
    private string birthDate = string.Empty;

    [ObservableProperty]
    private string birthYear = string.Empty;

    [ObservableProperty]
    private string birthPlace = string.Empty;

    [ObservableProperty]
    private string province = string.Empty;

    [ObservableProperty]
    private string district = string.Empty;

    [ObservableProperty]
    private string village = string.Empty;

    [ObservableProperty]
    private string gender = string.Empty;

    [ObservableProperty]
    private string nationality = string.Empty;

    [ObservableProperty]
    private string religion = string.Empty;

    [ObservableProperty]
    private string fatherOccupation = string.Empty;

    [ObservableProperty]
    private string fatherEducationLevel = string.Empty;

    [ObservableProperty]
    private string motherTongue = string.Empty;

    [ObservableProperty]
    private string fatherTongue = string.Empty;

    [ObservableProperty]
    private string studentTazkiraNumber = string.Empty;

    [ObservableProperty]
    private string fatherTazkiraNumber = string.Empty;

    [ObservableProperty]
    private string foundationNumber = string.Empty;

    [ObservableProperty]
    private string guardianName = string.Empty;

    [ObservableProperty]
    private string guardianPhone = string.Empty;

    [ObservableProperty]
    private string brotherName = string.Empty;

    [ObservableProperty]
    private string paternalUncleName = string.Empty;

    [ObservableProperty]
    private string maternalUncleName = string.Empty;

    [ObservableProperty]
    private string paternalCousinName = string.Empty;

    [ObservableProperty]
    private string maternalCousinName = string.Empty;

    [ObservableProperty]
    private string currentAddress = string.Empty;

    [ObservableProperty]
    private string permanentAddress = string.Empty;

    [ObservableProperty]
    private string healthStatus = string.Empty;

    [ObservableProperty]
    private string photoPath = string.Empty;

    [ObservableProperty]
    private string admissionDate = DateTime.Today.ToString("yyyy-MM-dd");

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool isSaving;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private string successMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);

    public bool CanRegister =>
        _schoolId.HasValue &&
        _academicYearId.HasValue &&
        _isYearActive &&
        !IsSaving &&
        !IsLoading &&
        SelectedSection is not null;

    public StudentRegistrationViewModel(
        HttpClient httpClient,
        Action<string> navigate)
    {
        _httpClient = httpClient;
        _navigate = navigate;
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    partial void OnSuccessMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasSuccess));
    }

    partial void OnIsSavingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRegister));
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRegister));
    }

    partial void OnSelectedSectionChanged(
        StudentRegistrationSectionOption? value)
    {
        OnPropertyChanged(nameof(CanRegister));
    }

    public void ClearContext()
    {
        _schoolId = null;
        _academicYearId = null;
        _isYearActive = false;

        SchoolName = string.Empty;
        AcademicYearName = string.Empty;

        Sections.Clear();
        SelectedSection = null;

        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        OnPropertyChanged(nameof(CanRegister));
    }

    public async Task LoadAsync(
        Guid schoolId,
        string selectedSchoolName,
        AcademicYearOption academicYear)
    {
        _schoolId = schoolId;
        _academicYearId = academicYear.Id;
        _isYearActive = academicYear.IsActive;

        SchoolName = selectedSchoolName;
        AcademicYearName = academicYear.Name;

        Sections.Clear();
        SelectedSection = null;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        OnPropertyChanged(nameof(CanRegister));

        if (!academicYear.IsActive)
        {
            ErrorMessage =
                "ثبت‌نام شاگردان فقط در سال تعلیمی فعال امکان‌پذیر است.";
            return;
        }

        IsLoading = true;

        try
        {
            var sections =
                await _httpClient.GetFromJsonAsync<ClassSectionApiResponse[]>(
                    $"api/schools/{schoolId}/academic-years/{academicYear.Id}/sections");

            foreach (var section in sections ?? Array.Empty<ClassSectionApiResponse>())
            {
                if (!section.IsActive)
                    continue;

                Sections.Add(new StudentRegistrationSectionOption(
                    section.Id,
                    section.GradeName,
                    section.Name));
            }

            if (Sections.Count == 0)
            {
                ErrorMessage =
                    "در سال تعلیمی فعال هیچ بخش صنفی فعالی پیدا نشد. ابتدا بخش‌های صنفی را ایجاد یا فعال کنید.";
            }
        }
        catch (HttpRequestException)
        {
            ErrorMessage =
                "دریافت فهرست بخش‌های صنفی ناموفق بود. ارتباط با سرور را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان دریافت فهرست بخش‌های صنفی به پایان رسید.";
        }
        catch (Exception)
        {
            ErrorMessage = "در دریافت بخش‌های صنفی خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        if (_schoolId is null || _academicYearId is null)
        {
            ErrorMessage = "ابتدا مکتب و سال تعلیمی را انتخاب کنید.";
            return;
        }

        if (!_isYearActive)
        {
            ErrorMessage = "سال تعلیمی انتخاب‌شده فعال نیست.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            ErrorMessage = "نام شاگرد الزامی است.";
            return;
        }

        if (string.IsNullOrWhiteSpace(FatherName))
        {
            ErrorMessage = "نام پدر شاگرد الزامی است.";
            return;
        }

        if (SelectedSection is null)
        {
            ErrorMessage = "لطفاً صنف و بخش شاگرد را انتخاب کنید.";
            return;
        }

        DateOnly? parsedAdmissionDate = null;

        if (!string.IsNullOrWhiteSpace(AdmissionDate))
        {
            if (!DateOnly.TryParseExact(
                    AdmissionDate.Trim(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedDate))
            {
                ErrorMessage =
                    "تاریخ شمولیت معتبر نیست. قالب تاریخ باید YYYY-MM-DD باشد.";
                return;
            }

            parsedAdmissionDate = parsedDate;
        }

        IsSaving = true;

        try
        {
            var request = new
            {
                Name = Name.Trim(),
                FatherName = FatherName.Trim(),
                ClassSectionId = SelectedSection.Id,

                GrandfatherName = Optional(GrandfatherName),
                MotherName = Optional(MotherName),
                BirthDate = Optional(BirthDate),
                BirthYear = Optional(BirthYear),
                BirthPlace = Optional(BirthPlace),

                Province = Optional(Province),
                District = Optional(District),
                Village = Optional(Village),

                Gender = Optional(Gender),
                Nationality = Optional(Nationality),
                Religion = Optional(Religion),

                FatherOccupation = Optional(FatherOccupation),
                FatherEducationLevel = Optional(FatherEducationLevel),
                MotherTongue = Optional(MotherTongue),
                FatherTongue = Optional(FatherTongue),

                StudentTazkiraNumber = Optional(StudentTazkiraNumber),
                FatherTazkiraNumber = Optional(FatherTazkiraNumber),
                FoundationNumber = Optional(FoundationNumber),

                GuardianName = Optional(GuardianName),
                GuardianPhone = Optional(GuardianPhone),

                BrotherName = Optional(BrotherName),
                PaternalUncleName = Optional(PaternalUncleName),
                MaternalUncleName = Optional(MaternalUncleName),
                PaternalCousinName = Optional(PaternalCousinName),
                MaternalCousinName = Optional(MaternalCousinName),

                CurrentAddress = Optional(CurrentAddress),
                PermanentAddress = Optional(PermanentAddress),

                HealthStatus = Optional(HealthStatus),
                PhotoPath = Optional(PhotoPath),

                AdmissionDate = parsedAdmissionDate,
                StudentId = (Guid?)null
            };

            using var response = await _httpClient.PostAsJsonAsync(
                $"api/schools/{_schoolId.Value}/students",
                request);

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadApiErrorAsync(response);
                return;
            }

            var result =
                await response.Content.ReadFromJsonAsync<StudentCreatedResponse>();

            SuccessMessage = result is null
                ? "ثبت شاگرد موفقانه انجام شد."
                : $"ثبت شاگرد موفقانه انجام شد. شماره شاگردی: {result.StudentNumber}";

            ClearForm();
        }
        catch (HttpRequestException)
        {
            ErrorMessage =
                "ارتباط با سرور برقرار نشد. لطفاً وضعیت API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان انتظار برای ثبت شاگرد به پایان رسید.";
        }
        catch (Exception)
        {
            ErrorMessage = "در هنگام ثبت شاگرد خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static string? Optional(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private static async Task<string> ReadApiErrorAsync(
        HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();

        if (!string.IsNullOrWhiteSpace(content))
        {
            try
            {
                using var document = JsonDocument.Parse(content);

                if (document.RootElement.TryGetProperty(
                        "message", out var message))
                {
                    return message.GetString()
                        ?? $"ثبت انجام نشد. کد پاسخ: {(int)response.StatusCode}";
                }

                if (document.RootElement.TryGetProperty(
                        "title", out var title))
                {
                    return title.GetString()
                        ?? $"ثبت انجام نشد. کد پاسخ: {(int)response.StatusCode}";
                }
            }
            catch (JsonException)
            {
                // پاسخ سرور JSON نیست.
            }
        }

        return $"ثبت شاگرد انجام نشد. کد پاسخ سرور: {(int)response.StatusCode}";
    }

    private void ClearForm()
    {
        Name = string.Empty;
        FatherName = string.Empty;
        GrandfatherName = string.Empty;
        MotherName = string.Empty;
        BirthDate = string.Empty;
        BirthYear = string.Empty;
        BirthPlace = string.Empty;
        Province = string.Empty;
        District = string.Empty;
        Village = string.Empty;
        Gender = string.Empty;
        Nationality = string.Empty;
        Religion = string.Empty;
        FatherOccupation = string.Empty;
        FatherEducationLevel = string.Empty;
        MotherTongue = string.Empty;
        FatherTongue = string.Empty;
        StudentTazkiraNumber = string.Empty;
        FatherTazkiraNumber = string.Empty;
        FoundationNumber = string.Empty;
        GuardianName = string.Empty;
        GuardianPhone = string.Empty;

        BrotherName = string.Empty;
        PaternalUncleName = string.Empty;
        MaternalUncleName = string.Empty;
        PaternalCousinName = string.Empty;
        MaternalCousinName = string.Empty;

        CurrentAddress = string.Empty;
        PermanentAddress = string.Empty;
        HealthStatus = string.Empty;
        PhotoPath = string.Empty;
        AdmissionDate = DateTime.Today.ToString("yyyy-MM-dd");
        SelectedSection = null;
    }

    [RelayCommand]
    private void BackToStudents()
    {
        _navigate("مدیریت شاگردان");
    }

    private sealed class ClassSectionApiResponse
    {
        public Guid Id { get; set; }
        public string GradeName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    private sealed class StudentCreatedResponse
    {
        public string StudentNumber { get; set; } = string.Empty;
    }
}
