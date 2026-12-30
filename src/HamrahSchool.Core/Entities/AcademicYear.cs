using System.ComponentModel.DataAnnotations.Schema;
using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class AcademicYear
{
    public Guid Id { get; private set; }

    public Guid SchoolId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateOnly StartDate { get; private set; }

    public DateOnly? TeachingEndDate { get; private set; }

    public DateOnly? OrdinaryExamStartDate { get; private set; }

    public DateOnly? OrdinaryExamEndDate { get; private set; }

    public DateOnly? ResultsEntryDeadline { get; private set; }

    public DateOnly? ResultsApprovalDeadline { get; private set; }

    public DateOnly? ConditionalExamStartDate { get; private set; }

    public DateOnly? ConditionalExamEndDate { get; private set; }

    public DateOnly ClosureDate { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public AcademicYearStatus Status { get; private set; }

    [NotMapped]
    public bool IsActive => Status == AcademicYearStatus.Active;

    [NotMapped]
    public DateOnly EndDate => ClosureDate;


    // سازنده خصوصی مخصوص Entity Framework Core
    private AcademicYear()
    {
    }


    // سازنده سازگار با ساختار قبلی
    public AcademicYear(
        Guid schoolId,
        string name,
        DateOnly startDate,
        DateOnly endDate)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مکتب معتبر نیست.",
                nameof(schoolId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "نام سال تعلیمی الزامی است.",
                nameof(name));

        if (startDate == default || endDate == default)
            throw new ArgumentException(
                "تاریخ شروع و ختم سال تعلیمی الزامی است.");

        if (endDate <= startDate)
            throw new ArgumentException(
                "تاریخ ختم سال باید بعد از تاریخ شروع باشد.");

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        Name = name.Trim();
        StartDate = startDate;
        ClosureDate = endDate;

        TeachingEndDate = null;
        OrdinaryExamStartDate = null;
        OrdinaryExamEndDate = null;
        ResultsEntryDeadline = null;
        ResultsApprovalDeadline = null;
        ConditionalExamStartDate = null;
        ConditionalExamEndDate = null;

        Status = AcademicYearStatus.Upcoming;
        CreatedAtUtc = DateTime.UtcNow;
    }


    // سازنده کامل همراه با تاریخ‌های تقویم تعلیمی
    public AcademicYear(
        Guid schoolId,
        string name,
        DateOnly startDate,
        DateOnly teachingEndDate,
        DateOnly ordinaryExamStartDate,
        DateOnly ordinaryExamEndDate,
        DateOnly resultsEntryDeadline,
        DateOnly resultsApprovalDeadline,
        DateOnly conditionalExamStartDate,
        DateOnly conditionalExamEndDate,
        DateOnly closureDate)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مکتب معتبر نیست.",
                nameof(schoolId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "نام سال تعلیمی الزامی است.",
                nameof(name));

        ValidateCalendarDates(
            startDate,
            teachingEndDate,
            ordinaryExamStartDate,
            ordinaryExamEndDate,
            resultsEntryDeadline,
            resultsApprovalDeadline,
            conditionalExamStartDate,
            conditionalExamEndDate,
            closureDate);

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        Name = name.Trim();

        StartDate = startDate;
        TeachingEndDate = teachingEndDate;

        OrdinaryExamStartDate = ordinaryExamStartDate;
        OrdinaryExamEndDate = ordinaryExamEndDate;

        ResultsEntryDeadline = resultsEntryDeadline;
        ResultsApprovalDeadline = resultsApprovalDeadline;

        ConditionalExamStartDate = conditionalExamStartDate;
        ConditionalExamEndDate = conditionalExamEndDate;

        ClosureDate = closureDate;

        Status = AcademicYearStatus.Upcoming;
        CreatedAtUtc = DateTime.UtcNow;
    }


    // تغییر تمام تاریخ‌های تقویم تعلیمی
    public void ChangeCalendarDates(
        DateOnly startDate,
        DateOnly teachingEndDate,
        DateOnly ordinaryExamStartDate,
        DateOnly ordinaryExamEndDate,
        DateOnly resultsEntryDeadline,
        DateOnly resultsApprovalDeadline,
        DateOnly conditionalExamStartDate,
        DateOnly conditionalExamEndDate,
        DateOnly closureDate)
    {
        EnsureNotClosed();

        ValidateCalendarDates(
            startDate,
            teachingEndDate,
            ordinaryExamStartDate,
            ordinaryExamEndDate,
            resultsEntryDeadline,
            resultsApprovalDeadline,
            conditionalExamStartDate,
            conditionalExamEndDate,
            closureDate);

        StartDate = startDate;
        TeachingEndDate = teachingEndDate;

        OrdinaryExamStartDate = ordinaryExamStartDate;
        OrdinaryExamEndDate = ordinaryExamEndDate;

        ResultsEntryDeadline = resultsEntryDeadline;
        ResultsApprovalDeadline = resultsApprovalDeadline;

        ConditionalExamStartDate = conditionalExamStartDate;
        ConditionalExamEndDate = conditionalExamEndDate;

        ClosureDate = closureDate;
    }


    // تغییر تاریخ‌ها با ساختار قدیمی
    public void ChangeDates(
        DateOnly startDate,
        DateOnly endDate)
    {
        EnsureNotClosed();

        if (startDate == default || endDate == default)
            throw new ArgumentException(
                "تاریخ شروع و ختم سال تعلیمی الزامی است.");

        if (endDate <= startDate)
            throw new ArgumentException(
                "تاریخ ختم سال باید بعد از تاریخ شروع باشد.");

        StartDate = startDate;
        ClosureDate = endDate;
    }


    // فعال‌سازی سال تعلیمی
    public void Activate()
    {
        if (Status == AcademicYearStatus.Closed)
            throw new InvalidOperationException(
                "سال تعلیمی بسته‌شده از این مسیر قابل فعال‌سازی نیست.");

        if (Status == AcademicYearStatus.Superseded)
            throw new InvalidOperationException(
                "سال تعلیمی جایگزین‌شده قابل فعال‌سازی مجدد نیست.");

        Status = AcademicYearStatus.Active;
    }


    // جایگزین‌شدن سال فعال با سال جدید
    public void Supersede()
    {
        if (Status != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "فقط سال تعلیمی فعال قابل جایگزین‌شدن است.");

        Status = AcademicYearStatus.Superseded;
    }


    // بستن سال تعلیمی
    public void Close()
    {
        if (Status != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "فقط سال تعلیمی فعال قابل بسته‌شدن است.");

        Status = AcademicYearStatus.Closed;
    }

    // بستن سال تعلیمی که پیش از فعال‌شدن، تاریخ آن سپری شده است
    public void Expire()
    {
        if (Status != AcademicYearStatus.Upcoming)
            throw new InvalidOperationException(
                "فقط سال تعلیمی در انتظار قابل منقضی‌شدن است.");

        Status = AcademicYearStatus.Closed;
    }

    // بررسی قرارداشتن یک تاریخ در محدوده سال تعلیمی
    public bool ContainsDate(DateOnly date)
    {
        return date >= StartDate &&
               date <= ClosureDate;
    }

    private void EnsureNotClosed()
    {
        if (Status == AcademicYearStatus.Closed)
            throw new InvalidOperationException(
                "سال تعلیمی بسته‌شده دائمی است و قابل تغییر نیست.");
    }

    // اعتبارسنجی تاریخ‌های تقویم تعلیمی
    private static void ValidateCalendarDates(
        DateOnly startDate,
        DateOnly teachingEndDate,
        DateOnly ordinaryExamStartDate,
        DateOnly ordinaryExamEndDate,
        DateOnly resultsEntryDeadline,
        DateOnly resultsApprovalDeadline,
        DateOnly conditionalExamStartDate,
        DateOnly conditionalExamEndDate,
        DateOnly closureDate)
    {
        var dates = new[]
        {
            teachingEndDate,
            ordinaryExamStartDate,
            ordinaryExamEndDate,
            resultsEntryDeadline,
            resultsApprovalDeadline,
            conditionalExamStartDate,
            conditionalExamEndDate
        };

        if (startDate == default ||
            closureDate == default ||
            dates.Any(date => date == default))
        {
            throw new ArgumentException(
                "تمام تاریخ‌های تقویم تعلیمی باید مشخص باشند.");
        }

        if (closureDate <= startDate)
        {
            throw new ArgumentException(
                "تاریخ ختم سال باید بعد از تاریخ شروع باشد.");
        }

        if (dates.Any(date =>
                date < startDate ||
                date > closureDate))
        {
            throw new ArgumentException(
                "تمام تاریخ‌های آموزشی باید در محدوده سال تعلیمی باشند.");
        }

        if (ordinaryExamEndDate < ordinaryExamStartDate)
        {
            throw new ArgumentException(
                "تاریخ پایان امتحان عادی نمی‌تواند قبل از شروع آن باشد.");
        }

        if (conditionalExamEndDate < conditionalExamStartDate)
        {
            throw new ArgumentException(
                "تاریخ پایان امتحان مشروط نمی‌تواند قبل از شروع آن باشد.");
        }
    }
}