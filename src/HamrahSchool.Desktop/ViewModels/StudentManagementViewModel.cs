using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HamrahSchool.Core.Entities;

namespace HamrahSchool.Desktop.ViewModels;

public partial class StudentManagementViewModel : ViewModelBase
{
    private const int PageSize = 100;

    private readonly HttpClient _httpClient;
    private readonly Action<string> _navigate;

    private Guid? _schoolId;
    private Guid? _academicYearId;
    private int _requestVersion;
    private int _contextVersion;
    private bool _hasLoaded;
    private bool _updatingFilters;

    private Dictionary<Guid, ClassSectionApiResponse> _sections = new();

    public event Action<Guid>? StudentSelected;

    public ObservableCollection<StudentListItemViewModel> Students { get; } = new();
    public ObservableCollection<GradeFilterOption> Grades { get; } = new();
    public ObservableCollection<SectionFilterOption> SectionsForSelectedGrade { get; } = new();

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private GradeFilterOption? selectedGrade;

    [ObservableProperty]
    private SectionFilterOption? selectedSection;

    [ObservableProperty]
    private int totalStudents;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool hasNoStudents;

    [ObservableProperty]
    private bool hasMoreStudents;

    [ObservableProperty]
    private string academicYearName = string.Empty;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public int DisplayedStudents => Students.Count;

    public StudentManagementViewModel(
        HttpClient httpClient,
        Action<string> navigate)
    {
        _httpClient = httpClient;
        _navigate = navigate;
    }

    partial void OnSearchTextChanged(string value)
    {
        if (_hasLoaded)
            _ = LoadStudentsAsync();
    }

    partial void OnSelectedGradeChanged(GradeFilterOption? value)
    {
        if (_updatingFilters)
            return;

        RebuildSectionOptions(value?.Id);

        if (_hasLoaded)
            _ = LoadStudentsAsync();
    }

    partial void OnSelectedSectionChanged(SectionFilterOption? value)
    {
        if (!_updatingFilters && _hasLoaded)
            _ = LoadStudentsAsync();
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    public void ClearContext(string message)
    {
        _contextVersion++;
        _requestVersion++;

        _schoolId = null;
        _academicYearId = null;
        _hasLoaded = false;

        _sections.Clear();
        Students.Clear();
        Grades.Clear();
        SectionsForSelectedGrade.Clear();

        _updatingFilters = true;
        SelectedGrade = null;
        SelectedSection = null;
        _updatingFilters = false;

        TotalStudents = 0;
        HasMoreStudents = false;
        IsLoading = false;
        ErrorMessage = string.Empty;
        AcademicYearName = string.Empty;
        HasNoStudents = false;

        OnPropertyChanged(nameof(DisplayedStudents));
        ErrorMessage = message;
    }

    public async Task LoadAsync(
        Guid schoolId,
        AcademicYearOption academicYear)
    {
        var contextVersion = ++_contextVersion;
        _requestVersion++;

        _schoolId = schoolId;
        _academicYearId = academicYear.Id;
        AcademicYearName = academicYear.Name;

        Students.Clear();
        _sections.Clear();

        TotalStudents = 0;
        HasMoreStudents = false;
        HasNoStudents = false;
        ErrorMessage = string.Empty;
        _hasLoaded = false;

        OnPropertyChanged(nameof(DisplayedStudents));

        if (!academicYear.IsActive)
        {
            ErrorMessage =
                "فهرست شاگردان فعلاً فقط برای سال تعلیمی فعال قابل دریافت است.";
            return;
        }

        IsLoading = true;

        try
        {
            var sections = await _httpClient.GetFromJsonAsync<ClassSectionApiResponse[]>(
                $"api/schools/{schoolId}/academic-years/{academicYear.Id}/sections");

            if (contextVersion != _contextVersion)
                return;

            _sections = (sections ?? Array.Empty<ClassSectionApiResponse>())
                .Where(x => x.IsActive)
                .GroupBy(x => x.Id)
                .ToDictionary(x => x.Key, x => x.First());

            BuildGradeOptions();

            _hasLoaded = true;
            await LoadStudentsAsync();
        }
        catch (HttpRequestException)
        {
            if (contextVersion == _contextVersion)
                ErrorMessage = "دریافت اطلاعات صنف‌ها و بخش‌ها ناموفق بود. ارتباط با API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            if (contextVersion == _contextVersion)
                ErrorMessage = "زمان دریافت اطلاعات به پایان رسید.";
        }
        catch (Exception)
        {
            if (contextVersion == _contextVersion)
                ErrorMessage = "در دریافت اطلاعات شاگردان خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            if (contextVersion == _contextVersion)
                IsLoading = false;
        }
    }

    private void BuildGradeOptions()
    {
        _updatingFilters = true;

        Grades.Clear();
        Grades.Add(new GradeFilterOption(Guid.Empty, "همه صنف‌ها", 0));

        var grades = _sections.Values
            .GroupBy(x => x.GradeId)
            .Select(group => group.First())
            .OrderBy(x => x.GradeNumber)
            .ToList();

        foreach (var grade in grades)
        {
            Grades.Add(new GradeFilterOption(
                grade.GradeId,
                grade.GradeName,
                grade.GradeNumber));
        }

        SelectedGrade = Grades.FirstOrDefault();
        RebuildSectionOptions(Guid.Empty);
        SelectedSection = SectionsForSelectedGrade.FirstOrDefault();

        _updatingFilters = false;
    }

    private void RebuildSectionOptions(Guid? gradeId)
    {
        _updatingFilters = true;

        SectionsForSelectedGrade.Clear();
        SectionsForSelectedGrade.Add(
            new SectionFilterOption(Guid.Empty, Guid.Empty, "همه بخش‌ها"));

        var sections = _sections.Values
            .Where(x => !gradeId.HasValue
                        || gradeId.Value == Guid.Empty
                        || x.GradeId == gradeId.Value)
            .OrderBy(x => x.GradeNumber)
            .ThenBy(x => x.Name)
            .ToList();

        foreach (var section in sections)
        {
            SectionsForSelectedGrade.Add(
                new SectionFilterOption(
                    section.Id,
                    section.GradeId,
                    section.Name));
        }

        SelectedSection = SectionsForSelectedGrade.FirstOrDefault();

        _updatingFilters = false;
    }

    private async Task LoadStudentsAsync()
    {
        if (_schoolId is null || _academicYearId is null || !_hasLoaded)
            return;

        var schoolId = _schoolId.Value;
        var requestVersion = ++_requestVersion;
        var contextVersion = _contextVersion;

        IsLoading = true;
        ErrorMessage = string.Empty;
        HasNoStudents = false;

        try
        {
            var query =
                $"api/schools/{schoolId}/students" +
                $"?search={Uri.EscapeDataString(SearchText.Trim())}" +
                $"&academicYearId={_academicYearId.Value}" +
                $"&page=1&pageSize={PageSize}";

            if (SelectedGrade is { Id: var gradeId } && gradeId != Guid.Empty)
                query += $"&gradeId={gradeId}";

            if (SelectedSection is { Id: var sectionId } && sectionId != Guid.Empty)
                query += $"&classSectionId={sectionId}";

            var result =
                await _httpClient.GetFromJsonAsync<StudentListApiResponse>(query);

            if (requestVersion != _requestVersion ||
                contextVersion != _contextVersion)
                return;

            Students.Clear();

            var items = result?.Items ?? new();

            foreach (var student in items)
            {
                _sections.TryGetValue(
                    student.ClassSectionId,
                    out var section);

                Students.Add(new StudentListItemViewModel(
                    student.Id,
                    student.StudentNumber,
                    student.Name,
                    student.FatherName,
                    section?.GradeName ?? "نامشخص",
                    section?.Name ?? "نامشخص",
                    GetRecordStatusName(student.RecordStatus)));
            }

            TotalStudents = result?.TotalCount ?? 0;
            HasMoreStudents = TotalStudents > Students.Count;
            HasNoStudents = Students.Count == 0;

            OnPropertyChanged(nameof(DisplayedStudents));
        }
        catch (HttpRequestException)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "دریافت فهرست شاگردان ناموفق بود. لطفاً ارتباط با API را بررسی کنید.";
        }
        catch (TaskCanceledException)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "زمان دریافت فهرست شاگردان به پایان رسید.";
        }
        catch (Exception)
        {
            if (requestVersion == _requestVersion)
                ErrorMessage = "در دریافت فهرست شاگردان خطای غیرمنتظره رخ داد.";
        }
        finally
        {
            if (requestVersion == _requestVersion &&
                contextVersion == _contextVersion)
                IsLoading = false;
        }
    }

    private static string GetRecordStatusName(StudentSchoolRecordStatus status)
    {
        return status switch
        {
            StudentSchoolRecordStatus.Active => "فعال",
            StudentSchoolRecordStatus.Absent => "غایب (محروم از امتحان)",
            StudentSchoolRecordStatus.Withdrawn => "منصرف‌شده",
            StudentSchoolRecordStatus.Transferred => "انتقال‌یافته",
            StudentSchoolRecordStatus.Graduated => "فارغ‌شده",
            StudentSchoolRecordStatus.Dismissed => "پرونده بسته‌شده",
            _ => "نامشخص"
        };
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_schoolId is null || _academicYearId is null || !_hasLoaded)
            return;

        await LoadStudentsAsync();
    }

    [RelayCommand]
    private void OpenStudent(StudentListItemViewModel? student)
    {
        if (student is not null)
            StudentSelected?.Invoke(student.Id);
    }

    [RelayCommand]
    private void Navigate(string? page)
    {
        if (!string.IsNullOrWhiteSpace(page))
            _navigate(page);
    }

    public sealed record GradeFilterOption(
        Guid Id,
        string Name,
        int GradeNumber);

    public sealed record SectionFilterOption(
        Guid Id,
        Guid GradeId,
        string Name);

    private sealed class StudentListApiResponse
    {
        public List<StudentApiResponse> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    private sealed class StudentApiResponse
    {
        public Guid Id { get; set; }
        public string StudentNumber { get; set; } = string.Empty;
        public Guid ClassSectionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public StudentSchoolRecordStatus RecordStatus { get; set; }
    }

    private sealed class ClassSectionApiResponse
    {
        public Guid Id { get; set; }
        public Guid AcademicYearId { get; set; }
        public string AcademicYearName { get; set; } = string.Empty;
        public Guid GradeId { get; set; }
        public int GradeNumber { get; set; }
        public string GradeName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
