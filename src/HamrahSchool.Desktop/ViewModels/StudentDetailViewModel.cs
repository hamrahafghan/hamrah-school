using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HamrahSchool.API.Contracts.Students;
using HamrahSchool.Core.Entities;

namespace HamrahSchool.Desktop.ViewModels;

public partial class StudentDetailViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;
    private readonly Guid _schoolId;
    private readonly Guid _studentId;
    private readonly Action _goBack;

    [ObservableProperty]
    private StudentResponse? student;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasStudent => Student is not null;

    public string RecordStatusText => Student?.RecordStatus switch
    {
        StudentSchoolRecordStatus.Active => "فعال",
        StudentSchoolRecordStatus.Absent => "محروم از امتحان",
        StudentSchoolRecordStatus.Withdrawn => "ترک تحصیل",
        StudentSchoolRecordStatus.Transferred => "منتقل‌شده",
        StudentSchoolRecordStatus.Graduated => "فارغ‌التحصیل",
        StudentSchoolRecordStatus.Dismissed => "بسته‌شده",
        _ => "نامشخص"
    };

    public string AdmissionDateText =>
        Student?.AdmissionDate.ToString("yyyy-MM-dd") ?? "ثبت نشده";

    public string EnrollmentStatusText => Student?.EnrollmentStatus switch
    {
        EnrollmentStatus.Active => "فعال",
        EnrollmentStatus.Completed => "تکمیل‌شده",
        EnrollmentStatus.Transferred => "منتقل‌شده",
        EnrollmentStatus.Withdrawn => "ترک تحصیل",
        EnrollmentStatus.Graduated => "فارغ‌التحصیل",
        _ => "نامشخص"
    };

    public StudentDetailViewModel(
        HttpClient httpClient,
        Guid schoolId,
        Guid studentId,
        Action goBack)
    {
        _httpClient = httpClient;
        _schoolId = schoolId;
        _studentId = studentId;
        _goBack = goBack;
    }

    partial void OnStudentChanged(StudentResponse? value)
    {
        OnPropertyChanged(nameof(HasStudent));
        OnPropertyChanged(nameof(RecordStatusText));
        OnPropertyChanged(nameof(AdmissionDateText));
        OnPropertyChanged(nameof(EnrollmentStatusText));
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    public async Task LoadAsync()
    {
        if (IsLoading)
            return;

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            Student = await _httpClient.GetFromJsonAsync<StudentResponse>(
                $"api/schools/{_schoolId}/students/{_studentId}");

            if (Student is null)
                ErrorMessage = "اطلاعات شاگرد از سرور دریافت نشد.";
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "ارتباط با سرور برقرار نشد. لطفاً API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "زمان دریافت اطلاعات شاگرد به پایان رسید.";
        }
        catch (Exception)
        {
            ErrorMessage = "در دریافت اطلاعات شاگرد خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void Back()
    {
        _goBack();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAsync();
    }
}
