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

public sealed record TeachingTeacherOption(
    Guid Id,
    string TeacherNumber,
    string FirstName,
    string LastName,
    int WeeklyTeachingHours,
    bool IsActive)
{
    public string FullName => $"{FirstName} {LastName}";
    public string DisplayName => $"{TeacherNumber} - {FullName}";
}

public sealed record TeachingSubjectOption(
    Guid Id,
    string Code,
    string Name,
    bool IsActive)
{
    public string DisplayName => $"{Code} - {Name}";
}

public sealed record TeachingCurriculumOption(
    Guid Id,
    string Name,
    string EffectiveFromAcademicYear,
    bool IsActive)
{
    public string DisplayName =>
        $"{Name} - سال {EffectiveFromAcademicYear}" +
        (IsActive ? " (فعال)" : "");
}

public sealed record TeachingSectionOption(
    Guid Id,
    Guid AcademicYearId,
    Guid GradeId,
    int GradeNumber,
    string GradeName,
    string Name,
    bool IsActive)
{
    public string DisplayName => $"{GradeName} - {Name}";
}

public sealed record TeachingGradeSubjectOption(
    Guid Id,
    Guid CurriculumPlanId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    int GradeNumber,
    int WeeklyHours)
{
    public string DisplayName =>
        $"{SubjectName} - {WeeklyHours} ساعت در هفته";
}

public sealed record TeacherSpecialtyItem(
    Guid Id,
    Guid TeacherId,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    bool IsActive)
{
    public string DisplayName => $"{SubjectCode} - {SubjectName}";
    public string StatusName => IsActive ? "فعال" : "غیرفعال";
}

public sealed record TeacherAssignmentItem(
    Guid Id,
    Guid AcademicYearId,
    Guid ClassSectionId,
    string ClassSectionName,
    int GradeNumber,
    Guid GradeSubjectId,
    Guid SubjectId,
    string SubjectName,
    int WeeklyHours,
    Guid TeacherId,
    string TeacherNumber,
    string TeacherName,
    bool IsActive)
{
    public string ClassDisplayName =>
        $"صنف {GradeNumber} - {ClassSectionName}";

    public string HoursDisplay => $"{WeeklyHours} ساعت در هفته";
    public string TeacherDisplayName => $"{TeacherNumber} - {TeacherName}";
}

public partial class TeacherTeachingManagementViewModel : ViewModelBase
{
    private readonly HttpClient _httpClient;

    private Guid? _schoolId;
    private Guid? _academicYearId;
    private int _loadVersion;
    private int _specialtyVersion;

    public ObservableCollection<TeachingTeacherOption> Teachers { get; } = new();
    public ObservableCollection<TeachingSubjectOption> Subjects { get; } = new();
    public ObservableCollection<TeachingCurriculumOption> Curricula { get; } = new();
    public ObservableCollection<TeachingSectionOption> Sections { get; } = new();
    public ObservableCollection<TeachingGradeSubjectOption> GradeSubjects { get; } = new();
    public ObservableCollection<TeacherSpecialtyItem> Specialties { get; } = new();
    public ObservableCollection<TeacherAssignmentItem> Assignments { get; } = new();
    public ObservableCollection<int> GradeNumbers { get; } =
        new(Enumerable.Range(1, 12));

    [ObservableProperty] private string schoolName = string.Empty;
    [ObservableProperty] private string academicYearName = string.Empty;
    [ObservableProperty] private TeachingTeacherOption? selectedTeacher;
    [ObservableProperty] private TeachingSubjectOption? selectedSpecialtySubject;
    [ObservableProperty] private TeachingCurriculumOption? selectedCurriculum;
    [ObservableProperty] private int selectedGradeNumber = 1;
    [ObservableProperty] private TeachingSectionOption? selectedSection;
    [ObservableProperty] private TeachingGradeSubjectOption? selectedGradeSubject;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private string successMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);
    public bool HasTeachers => Teachers.Count > 0;
    public bool HasSpecialties => Specialties.Count > 0;
    public bool HasAssignments => Assignments.Count > 0;
    public bool HasGradeSubjects => GradeSubjects.Count > 0;

    public int AssignedWeeklyHours =>
        SelectedTeacher is null
            ? 0
            : Assignments
                .Where(x => x.TeacherId == SelectedTeacher.Id && x.IsActive)
                .Sum(x => x.WeeklyHours);

    public int RemainingWeeklyHours =>
        SelectedTeacher is null
            ? 0
            : Math.Max(0, SelectedTeacher.WeeklyTeachingHours - AssignedWeeklyHours);

    public int TeacherCapacity =>
        SelectedTeacher?.WeeklyTeachingHours ?? 0;

    public string CapacitySummary =>
        SelectedTeacher is null
            ? "استاد انتخاب نشده است."
            : $"ظرفیت: {TeacherCapacity} ساعت | تخصیص‌یافته: {AssignedWeeklyHours} ساعت | باقی‌مانده: {RemainingWeeklyHours} ساعت";

    public TeacherTeachingManagementViewModel(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    partial void OnErrorMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasError));

    partial void OnSuccessMessageChanged(string value) =>
        OnPropertyChanged(nameof(HasSuccess));

    partial void OnSelectedTeacherChanged(TeachingTeacherOption? value)
    {
        _ = LoadSpecialtiesAsync();
        NotifyCapacity();
    }

    partial void OnSelectedCurriculumChanged(TeachingCurriculumOption? value) =>
        _ = LoadGradeSubjectsAsync();

    partial void OnSelectedGradeNumberChanged(int value) =>
        _ = LoadGradeSubjectsAsync();

    partial void OnSelectedGradeSubjectChanged(TeachingGradeSubjectOption? value)
    {
        // ساعات مضمون انتخاب‌شده در فهرست مضامین نمایش داده می‌شود.
    }

    partial void OnSelectedSectionChanged(TeachingSectionOption? value)
    {
        _ = LoadGradeSubjectsAsync();
    }

    private void NotifyCapacity()
    {
        OnPropertyChanged(nameof(AssignedWeeklyHours));
        OnPropertyChanged(nameof(RemainingWeeklyHours));
        OnPropertyChanged(nameof(TeacherCapacity));
        OnPropertyChanged(nameof(CapacitySummary));
    }

    public void ClearContext()
    {
        _loadVersion++;
        _specialtyVersion++;

        _schoolId = null;
        _academicYearId = null;

        SchoolName = string.Empty;
        AcademicYearName = string.Empty;

        Teachers.Clear();
        Subjects.Clear();
        Curricula.Clear();
        Sections.Clear();
        GradeSubjects.Clear();
        Specialties.Clear();
        Assignments.Clear();

        SelectedTeacher = null;
        SelectedSpecialtySubject = null;
        SelectedCurriculum = null;
        SelectedGradeNumber = 1;
        SelectedSection = null;
        SelectedGradeSubject = null;

        IsLoading = false;
        IsSaving = false;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        NotifyCollections();
        NotifyCapacity();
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

        await LoadAllAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAllAsync();
    }

    private async Task LoadAllAsync()
    {
        if (!_schoolId.HasValue || !_academicYearId.HasValue || IsLoading)
            return;

        var version = ++_loadVersion;
        IsLoading = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            var schoolId = _schoolId.Value;
            var yearId = _academicYearId.Value;

            var teachersTask =
                _httpClient.GetFromJsonAsync<TeacherListApiResponse>(
                    $"api/schools/{schoolId}/teachers?page=1&pageSize=100&isActive=true");

            var subjectsTask =
                _httpClient.GetFromJsonAsync<TeachingSubjectOption[]>(
                    "api/subjects");

            var curriculaTask =
                _httpClient.GetFromJsonAsync<TeachingCurriculumOption[]>(
                    "api/curricula");

            var sectionsTask =
                _httpClient.GetFromJsonAsync<TeachingSectionOption[]>(
                    $"api/schools/{schoolId}/academic-years/{yearId}/sections");

            var assignmentsTask =
                _httpClient.GetFromJsonAsync<TeacherAssignmentItem[]>(
                    $"api/schools/{schoolId}/teacher-teaching/academic-years/{yearId}/assignments");

            await Task.WhenAll(
                teachersTask,
                subjectsTask,
                curriculaTask,
                sectionsTask,
                assignmentsTask);

            if (version != _loadVersion)
                return;

            var previousTeacherId = SelectedTeacher?.Id;
            var previousCurriculumId = SelectedCurriculum?.Id;

            Teachers.Clear();
            foreach (var teacher in teachersTask.Result?.Items
                         ?? Array.Empty<TeachingTeacherOption>())
            {
                if (teacher.IsActive)
                    Teachers.Add(teacher);
            }

            Subjects.Clear();
            foreach (var subject in (subjectsTask.Result
                         ?? Array.Empty<TeachingSubjectOption>())
                         .Where(x => x.IsActive)
                         .OrderBy(x => x.Name))
            {
                Subjects.Add(subject);
            }

            Curricula.Clear();
            foreach (var curriculum in (curriculaTask.Result
                         ?? Array.Empty<TeachingCurriculumOption>())
                         .OrderByDescending(x => x.IsActive))
            {
                Curricula.Add(curriculum);
            }

            Sections.Clear();
            foreach (var section in (sectionsTask.Result
                         ?? Array.Empty<TeachingSectionOption>())
                         .Where(x => x.IsActive)
                         .OrderBy(x => x.GradeNumber)
                         .ThenBy(x => x.Name))
            {
                Sections.Add(section);
            }

            Assignments.Clear();
            foreach (var assignment in assignmentsTask.Result
                         ?? Array.Empty<TeacherAssignmentItem>())
            {
                Assignments.Add(assignment);
            }

            SelectedTeacher =
                Teachers.FirstOrDefault(x => x.Id == previousTeacherId)
                ?? Teachers.FirstOrDefault();

            SelectedCurriculum =
                Curricula.FirstOrDefault(x => x.Id == previousCurriculumId)
                ?? Curricula.FirstOrDefault(x => x.IsActive)
                ?? Curricula.FirstOrDefault();

            SelectedSection =
                Sections.FirstOrDefault(x => x.GradeNumber == SelectedGradeNumber)
                ?? Sections.FirstOrDefault();

            SelectedSpecialtySubject ??= Subjects.FirstOrDefault();

            NotifyCollections();
            NotifyCapacity();

            await LoadGradeSubjectsAsync();
            await LoadSpecialtiesAsync();
        }
        catch (HttpRequestException)
        {
            if (version == _loadVersion)
                ErrorMessage = "ارتباط با سرور برقرار نشد. اجرای API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            if (version == _loadVersion)
                ErrorMessage = "زمان دریافت اطلاعات به پایان رسید.";
        }
        catch (JsonException)
        {
            if (version == _loadVersion)
                ErrorMessage = "ساختار اطلاعات دریافتی از سرور معتبر نیست.";
        }
        catch (Exception)
        {
            if (version == _loadVersion)
                ErrorMessage = "دریافت اطلاعات تخصص و تقسیم تدریس انجام نشد.";
        }
        finally
        {
            if (version == _loadVersion)
                IsLoading = false;
        }
    }

    private async Task LoadSpecialtiesAsync()
    {
        var version = ++_specialtyVersion;
        Specialties.Clear();
        NotifyCollections();

        if (!_schoolId.HasValue || SelectedTeacher is null)
            return;

        try
        {
            var result =
                await _httpClient.GetFromJsonAsync<TeacherSpecialtyItem[]>(
                    $"api/schools/{_schoolId.Value}/teacher-teaching/teachers/{SelectedTeacher.Id}/specialties");

            if (version != _specialtyVersion)
                return;

            foreach (var item in result ?? Array.Empty<TeacherSpecialtyItem>())
                Specialties.Add(item);

            NotifyCollections();
        }
        catch (Exception)
        {
            if (version == _specialtyVersion)
                ErrorMessage = "دریافت تخصص‌های استاد انجام نشد.";
        }
    }

    private async Task LoadGradeSubjectsAsync()
    {
        GradeSubjects.Clear();
        SelectedGradeSubject = null;
        NotifyCollections();

        if (SelectedCurriculum is null)
            return;

        try
        {
            var result =
                await _httpClient.GetFromJsonAsync<TeachingGradeSubjectOption[]>(
                    $"api/curricula/{SelectedCurriculum.Id}/grades/{SelectedGradeNumber}/subjects");

            var assignedGradeSubjectIds = SelectedSection is null
                ? new HashSet<Guid>()
                : Assignments
                    .Where(x =>
                        x.IsActive &&
                        x.ClassSectionId == SelectedSection.Id)
                    .Select(x => x.GradeSubjectId)
                    .ToHashSet();

            foreach (var item in result ?? Array.Empty<TeachingGradeSubjectOption>())
            {
                if (!assignedGradeSubjectIds.Contains(item.Id))
                    GradeSubjects.Add(item);
            }

            NotifyCollections();
        }
        catch (Exception)
        {
            ErrorMessage = "دریافت مضامین نصاب این صنف انجام نشد.";
        }
    }

    [RelayCommand]
    private async Task AddSpecialtyAsync()
    {
        if (_schoolId is null || SelectedTeacher is null || IsSaving)
            return;

        if (SelectedSpecialtySubject is null)
        {
            ErrorMessage = "مضمون تخصص را انتخاب کنید.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"api/schools/{_schoolId.Value}/teacher-teaching/teachers/{SelectedTeacher.Id}/specialties",
                new { SubjectId = SelectedSpecialtySubject.Id });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "ثبت تخصص استاد انجام نشد.");
                return;
            }

            SuccessMessage = "تخصص استاد با موفقیت ثبت شد.";
            await LoadSpecialtiesAsync();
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
    private async Task DeactivateSpecialtyAsync(TeacherSpecialtyItem? specialty)
    {
        if (_schoolId is null || SelectedTeacher is null ||
            specialty is null || IsSaving)
            return;

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.DeleteAsync(
                $"api/schools/{_schoolId.Value}/teacher-teaching/teachers/{SelectedTeacher.Id}/specialties/{specialty.Id}");

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "غیرفعال‌سازی تخصص انجام نشد.");
                return;
            }

            SuccessMessage = "تخصص غیرفعال شد.";
            await LoadSpecialtiesAsync();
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
    private async Task AddAssignmentAsync()
    {
        if (_schoolId is null || _academicYearId is null ||
            SelectedTeacher is null || IsSaving)
            return;

        if (SelectedSection is null || SelectedGradeSubject is null)
        {
            ErrorMessage = "بخش صنفی و مضمون نصاب را انتخاب کنید.";
            return;
        }

        if (SelectedSection.GradeNumber != SelectedGradeNumber)
        {
            ErrorMessage = "صنف انتخاب‌شده با بخش صنفی مطابقت ندارد.";
            return;
        }

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"api/schools/{_schoolId.Value}/teacher-teaching/teachers/{SelectedTeacher.Id}/assignments",
                new
                {
                    AcademicYearId = _academicYearId.Value,
                    ClassSectionId = SelectedSection.Id,
                    GradeSubjectId = SelectedGradeSubject.Id
                });

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "تخصیص مضمون به استاد انجام نشد.");
                return;
            }

            SuccessMessage =
                $"مضمون «{SelectedGradeSubject.SubjectName}» با موفقیت به استاد تخصیص یافت.";

            await ReloadAssignmentsAsync();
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
    private async Task DeactivateAssignmentAsync(TeacherAssignmentItem? assignment)
    {
        if (_schoolId is null || _academicYearId is null ||
            assignment is null || IsSaving)
            return;

        IsSaving = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            using var response = await _httpClient.DeleteAsync(
                $"api/schools/{_schoolId.Value}/teacher-teaching/academic-years/{_academicYearId.Value}/assignments/{assignment.Id}");

            if (!response.IsSuccessStatusCode)
            {
                ErrorMessage = await ReadErrorAsync(
                    response, "لغو تخصیص تدریس انجام نشد.");
                return;
            }

            SuccessMessage = "تخصیص تدریس لغو شد.";
            await ReloadAssignmentsAsync();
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

    private async Task ReloadAssignmentsAsync()
    {
        if (_schoolId is null || _academicYearId is null)
            return;

        var result =
            await _httpClient.GetFromJsonAsync<TeacherAssignmentItem[]>(
                $"api/schools/{_schoolId.Value}/teacher-teaching/academic-years/{_academicYearId.Value}/assignments");

        Assignments.Clear();

        foreach (var item in result ?? Array.Empty<TeacherAssignmentItem>())
            Assignments.Add(item);

        NotifyCollections();
        NotifyCapacity();
    }

    private async Task<string> ReadErrorAsync(
        HttpResponseMessage response,
        string fallback)
    {
        try
        {
            var payload =
                await response.Content.ReadFromJsonAsync<ApiErrorResponse>();

            if (!string.IsNullOrWhiteSpace(payload?.Message))
                return payload.Message;

            var raw = await response.Content.ReadAsStringAsync();

            if (!string.IsNullOrWhiteSpace(raw))
            {
                using var document = JsonDocument.Parse(raw);
                if (document.RootElement.TryGetProperty("message", out var message))
                    return message.GetString() ?? fallback;
            }
        }
        catch
        {
            // از پیام عمومی استفاده می‌شود.
        }

        return fallback;
    }

    private void NotifyCollections()
    {
        OnPropertyChanged(nameof(HasTeachers));
        OnPropertyChanged(nameof(HasSpecialties));
        OnPropertyChanged(nameof(HasAssignments));
        OnPropertyChanged(nameof(HasGradeSubjects));
    }

    private sealed record TeacherListApiResponse(
        TeachingTeacherOption[] Items,
        int TotalCount,
        int Page,
        int PageSize);

    private sealed record ApiErrorResponse(string? Message);
}
