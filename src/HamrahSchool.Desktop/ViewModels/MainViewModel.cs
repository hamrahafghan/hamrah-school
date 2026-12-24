using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HamrahSchool.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private readonly DashboardViewModel _dashboard;
    private readonly StudentManagementViewModel _studentManagement;
    private readonly StudentRegistrationViewModel _studentRegistration;
    private readonly UserManagementViewModel _userManagement;
    private readonly TeacherManagementViewModel _teacherManagement;
    private readonly ClassSectionManagementViewModel _classSectionManagement;
    private readonly SubjectManagementViewModel _subjectManagement;
    private readonly TeacherTeachingManagementViewModel _teacherTeachingManagement;
    private bool _userManagementNavigationAdded;
    private int _academicYearsRequestVersion;

    public ObservableCollection<NavigationItemViewModel>
        NavigationItems { get; } = new();

    public ObservableCollection<SchoolOption>
        Schools { get; } = new();

    public ObservableCollection<AcademicYearOption>
        AcademicYears { get; } = new();

    [ObservableProperty]
    private string pageTitle = "داشبورد";

    [ObservableProperty]
    private ViewModelBase? currentPage;

    [ObservableProperty]
    private string loginUsername = string.Empty;

    [ObservableProperty]
    private string loginPassword = string.Empty;

    [ObservableProperty]
    private string loginStatus = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isAuthenticated;

    [ObservableProperty]
    private bool isLoginVisible = true;

    [ObservableProperty]
    private SchoolOption? selectedSchool;

    [ObservableProperty]
    private AcademicYearOption? selectedAcademicYear;

    [ObservableProperty]
    private bool isContextBusy;

    [ObservableProperty]
    private string contextStatus = string.Empty;

    public bool HasContextStatus =>
        !string.IsNullOrWhiteSpace(ContextStatus);

    partial void OnContextStatusChanged(string value)
    {
        OnPropertyChanged(nameof(HasContextStatus));
    }

    public MainViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;

        _dashboard = new DashboardViewModel(Navigate);
        _studentManagement = new StudentManagementViewModel(_httpClient, Navigate);
        _studentManagement.StudentSelected += OpenStudentDetails;
        _studentRegistration = new StudentRegistrationViewModel(_httpClient, Navigate);
        _userManagement = new UserManagementViewModel(_httpClient);
        _teacherManagement = new TeacherManagementViewModel(_httpClient);
        _classSectionManagement = new ClassSectionManagementViewModel(_httpClient);
        _subjectManagement = new SubjectManagementViewModel(_httpClient);
        _teacherTeachingManagement = new TeacherTeachingManagementViewModel(_httpClient);

        AddNavigation("داشبورد", "داشبورد");
        AddNavigation("مدیریت شاگردان", "مدیریت شاگردان");
        AddNavigation("ثبت‌نام شاگردان", "ثبت‌نام شاگردان");
        AddNavigation("مدیریت استادان", "مدیریت استادان");
        AddNavigation("تخصص و تقسیم تدریس", "تخصص و تقسیم تدریس");
        AddNavigation("صنف‌ها و بخش‌ها", "صنف‌ها و بخش‌ها");
        AddNavigation("مضامین درسی", "مضامین درسی");
        AddNavigation("تقسیم اوقات", "تقسیم اوقات");
        AddNavigation("حاضری", "حاضری");
        AddNavigation("شقه‌های نتایج", "شقه‌های نتایج");
        AddNavigation("گزارش‌ها", "گزارش‌ها");
        AddNavigation("تنظیمات", "تنظیمات");

        Navigate("داشبورد");
    }

    partial void OnSelectedSchoolChanged(SchoolOption? value)
    {
        _studentManagement.ClearContext(string.Empty);
        _studentRegistration.ClearContext();
        _teacherManagement.ClearContext();
        _teacherTeachingManagement.ClearContext();
        _classSectionManagement.ClearContext();

        SelectedAcademicYear = null;
        AcademicYears.Clear();

        if (value is not null)
            _ = LoadAcademicYearsAsync(value);
    }

    partial void OnSelectedAcademicYearChanged(AcademicYearOption? value)
    {
        if (value is null || SelectedSchool is null)
        {
            _studentManagement.ClearContext(string.Empty);
            _studentRegistration.ClearContext();
            _classSectionManagement.ClearContext();
            _teacherTeachingManagement.ClearContext();
            return;
        }

        ContextStatus = $"مکتب: {SelectedSchool.Name} | سال تعلیمی: {value.Name}";

        _ = _studentManagement.LoadAsync(SelectedSchool.Id, value);
        _ = _studentRegistration.LoadAsync(
            SelectedSchool.Id,
            SelectedSchool.Name,
            value);

        if (CurrentPage == _classSectionManagement)
            _ = _classSectionManagement.LoadAsync(
                SelectedSchool.Id,
                SelectedSchool.Name,
                value.Id,
                value.Name);

        if (CurrentPage == _teacherTeachingManagement)
            _ = _teacherTeachingManagement.LoadAsync(
                SelectedSchool.Id,
                SelectedSchool.Name,
                value.Id,
                value.Name);
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy)
            return;

        if (string.IsNullOrWhiteSpace(LoginUsername) ||
            string.IsNullOrWhiteSpace(LoginPassword))
        {
            LoginStatus = "لطفاً نام کاربری و رمز عبور را وارد کنید.";
            return;
        }

        IsBusy = true;
        LoginStatus = "در حال بررسی اطلاعات ورود...";

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/auth/login",
                new
                {
                    UserName = LoginUsername.Trim(),
                    Password = LoginPassword
                });

            if (!response.IsSuccessStatusCode)
            {
                LoginStatus = response.StatusCode == HttpStatusCode.Unauthorized
                    ? "نام کاربری یا رمز عبور نادرست است."
                    : $"ورود انجام نشد. کد پاسخ سرور: {(int)response.StatusCode}";
                return;
            }

            IsAuthenticated = true;
            IsLoginVisible = false;
            LoginPassword = string.Empty;
            LoginStatus = string.Empty;

            await LoadCurrentUserPermissionsAsync();
            await LoadSchoolsAsync();
        }
        catch (HttpRequestException)
        {
            LoginStatus = "ارتباط با سرور برقرار نشد. لطفاً اجرای API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            LoginStatus = "زمان انتظار برای پاسخ سرور به پایان رسید.";
        }
        catch (Exception)
        {
            LoginStatus = "در هنگام ورود خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadCurrentUserPermissionsAsync()
    {
        try
        {
            var currentUser = await _httpClient.GetFromJsonAsync<CurrentUserApiResponse>(
                "api/auth/me");

            if (currentUser?.IsSystemAdmin == true &&
                !_userManagementNavigationAdded)
            {
                AddNavigation("مدیریت کاربران", "مدیریت کاربران");
                _userManagementNavigationAdded = true;
            }
        }
        catch
        {
            // در صورت ناموفق‌بودن بررسی، گزینه مدیریت کاربران نمایش داده نمی‌شود.
        }
    }

    [RelayCommand]
    private async Task RefreshSchoolsAsync()
    {
        if (!IsAuthenticated || IsContextBusy)
            return;

        await LoadSchoolsAsync();
    }

    private async Task LoadSchoolsAsync()
    {
        IsContextBusy = true;
        ContextStatus = "در حال دریافت فهرست مکاتب...";

        try
        {
            var result = await _httpClient.GetFromJsonAsync<SchoolApiResponse[]>(
                "api/schools");

            Schools.Clear();

            foreach (var school in (result ?? Array.Empty<SchoolApiResponse>())
                         .Where(x => x.IsActive)
                         .OrderBy(x => x.Name))
            {
                Schools.Add(new SchoolOption(
                    school.Id,
                    school.Name,
                    school.IsActive));
            }

            if (Schools.Count == 0)
            {
                SelectedSchool = null;
                SelectedAcademicYear = null;
                AcademicYears.Clear();
                ContextStatus = "هیچ مکتب فعال و قابل دسترسی برای این حساب کاربری وجود ندارد.";
                return;
            }

            SelectedSchool = Schools[0];
        }
        catch (HttpRequestException)
        {
            ContextStatus = "دریافت فهرست مکاتب ناموفق بود. ارتباط با API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ContextStatus = "زمان دریافت فهرست مکاتب به پایان رسید.";
        }
        catch (Exception)
        {
            ContextStatus = "در دریافت فهرست مکاتب خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            IsContextBusy = false;
        }
    }

    private async Task LoadAcademicYearsAsync(SchoolOption school)
    {
        var requestVersion = ++_academicYearsRequestVersion;

        IsContextBusy = true;
        ContextStatus = "در حال دریافت سال‌های تعلیمی مکتب...";

        try
        {
            var result = await _httpClient.GetFromJsonAsync<AcademicYearApiResponse[]>(
                $"api/schools/{school.Id}/academic-years");

            if (requestVersion != _academicYearsRequestVersion ||
                SelectedSchool?.Id != school.Id)
                return;

            AcademicYears.Clear();

            foreach (var year in (result ?? Array.Empty<AcademicYearApiResponse>())
                         .Where(x => x.SchoolId == school.Id)
                         .OrderByDescending(x => x.StartDate))
            {
                AcademicYears.Add(new AcademicYearOption(
                    year.Id,
                    year.SchoolId,
                    year.Name,
                    year.IsActive));
            }

            var activeYear = AcademicYears.FirstOrDefault(x => x.IsActive);

            if (activeYear is null)
            {
                SelectedAcademicYear = null;
                ContextStatus = "برای این مکتب سال تعلیمی فعال وجود ندارد.";
                return;
            }

            SelectedAcademicYear = activeYear;
        }
        catch (HttpRequestException)
        {
            if (requestVersion == _academicYearsRequestVersion)
                ContextStatus = "دریافت سال‌های تعلیمی ناموفق بود.";
        }
        catch (TaskCanceledException)
        {
            if (requestVersion == _academicYearsRequestVersion)
                ContextStatus = "زمان دریافت سال‌های تعلیمی به پایان رسید.";
        }
        catch (Exception)
        {
            if (requestVersion == _academicYearsRequestVersion)
                ContextStatus = "در دریافت سال‌های تعلیمی خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            if (requestVersion == _academicYearsRequestVersion)
                IsContextBusy = false;
        }
    }

    private void AddNavigation(string key, string title)
    {
        NavigationItems.Add(
            new NavigationItemViewModel(
                key,
                title,
                Navigate));
    }

    private void OpenStudentDetails(Guid studentId)
    {
        if (SelectedSchool is null)
            return;

        var detail = new StudentDetailViewModel(
            _httpClient,
            SelectedSchool.Id,
            studentId,
            () => Navigate("مدیریت شاگردان"));

        CurrentPage = detail;
        PageTitle = "پرونده شاگرد";

        foreach (var item in NavigationItems)
            item.IsSelected = item.Key == "مدیریت شاگردان";

        _ = detail.LoadAsync();
    }

    private void Navigate(string page)
    {
        if (string.IsNullOrWhiteSpace(page))
            return;

        PageTitle = page;

        foreach (var item in NavigationItems)
            item.IsSelected = item.Key == page;

        if (page == "داشبورد")
        {
            CurrentPage = _dashboard;
            return;
        }

        if (page == "مدیریت شاگردان")
        {
            CurrentPage = _studentManagement;

            if (SelectedSchool is not null && SelectedAcademicYear is not null)
                _ = _studentManagement.LoadAsync(
                    SelectedSchool.Id,
                    SelectedAcademicYear);

            return;
        }

        if (page == "ثبت‌نام شاگردان")
        {
            CurrentPage = _studentRegistration;

            if (SelectedSchool is not null && SelectedAcademicYear is not null)
                _ = _studentRegistration.LoadAsync(
                    SelectedSchool.Id,
                    SelectedSchool.Name,
                    SelectedAcademicYear);

            return;
        }

        if (page == "مدیریت استادان")
        {
            CurrentPage = _teacherManagement;
            if (SelectedSchool is not null)
                _ = _teacherManagement.LoadAsync(
                    SelectedSchool.Id,
                    SelectedSchool.Name);
            return;
        }

        if (page == "تخصص و تقسیم تدریس")
        {
            CurrentPage = _teacherTeachingManagement;

            if (SelectedSchool is not null && SelectedAcademicYear is not null)
                _ = _teacherTeachingManagement.LoadAsync(
                    SelectedSchool.Id,
                    SelectedSchool.Name,
                    SelectedAcademicYear.Id,
                    SelectedAcademicYear.Name);

            return;
        }

        if (page == "صنف‌ها و بخش‌ها")
        {
            CurrentPage = _classSectionManagement;

            if (SelectedSchool is not null && SelectedAcademicYear is not null)
                _ = _classSectionManagement.LoadAsync(
                    SelectedSchool.Id,
                    SelectedSchool.Name,
                    SelectedAcademicYear.Id,
                    SelectedAcademicYear.Name);

            return;
        }

        if (page == "مضامین درسی")
        {
            CurrentPage = _subjectManagement;
            _ = _subjectManagement.InitializeAsync();
            return;
        }

        if (page == "مدیریت کاربران")
        {
            if (!_userManagementNavigationAdded)
                return;

            CurrentPage = _userManagement;
            _ = _userManagement.LoadCommand.ExecuteAsync(null);
            return;
        }

        CurrentPage = new ModulePageViewModel(
            page,
            GetPageDescription(page));
    }

    private static string GetPageDescription(string page)
    {
        return page switch
        {
            "مدیریت شاگردان" =>
                "مشاهده و مدیریت پرونده‌های شاگردان مکتب.",

            "ثبت‌نام شاگردان" =>
                "ثبت شاگرد جدید و مدیریت ثبت‌نام در سال تعلیمی.",

            "مدیریت استادان" =>
                "مشاهده و مدیریت اطلاعات استادان مکتب.",

            "تخصص و تقسیم تدریس" =>
                "تعریف تخصص‌های درسی استادان و تخصیص مضامین صنف‌ها در سال تعلیمی.",

            "صنف‌ها و بخش‌ها" =>
                "مدیریت صنف‌ها و بخش‌های آموزشی مکتب.",

            "مضامین درسی" =>
                "مشاهده و مدیریت مضامین درسی.",

            "تقسیم اوقات" =>
                "مدیریت تقسیم اوقات درسی مکتب.",

            "حاضری" =>
                "مدیریت و مشاهده وضعیت حاضری.",

            "شقه‌های نتایج" =>
                "مدیریت شقه‌ها و نتایج درسی شاگردان.",

            "گزارش‌ها" =>
                "مشاهده و تهیه گزارش‌های مکتب.",

            "تنظیمات" =>
                "تنظیمات برنامه و محیط کاری مکتب.",

            _ => "بخش انتخاب‌شده سیستم."
        };
    }

    private sealed record CurrentUserApiResponse(
        Guid UserId,
        string? UserName,
        bool IsSystemAdmin);

    private sealed record SchoolApiResponse(
        Guid Id,
        string Name,
        bool IsActive);

    private sealed record AcademicYearApiResponse(
        Guid Id,
        Guid SchoolId,
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        DateTime CreatedAtUtc,
        bool IsActive);
}
