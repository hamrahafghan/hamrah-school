using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public class AcademicYearStatusHistory
{
    public Guid Id { get; private set; }

    public Guid AcademicYearId { get; private set; }

    public AcademicYearStatus? PreviousStatus { get; private set; }

    public AcademicYearStatus NewStatus { get; private set; }

    public DateTime ChangedAtUtc { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    // تا زمان نهایی‌شدن سیستم کاربران، اختیاری باقی می‌ماند.
    public Guid? ChangedByUserId { get; private set; }

    private AcademicYearStatusHistory()
    {
    }

    public AcademicYearStatusHistory(
        Guid academicYearId,
        AcademicYearStatus? previousStatus,
        AcademicYearStatus newStatus,
        string reason,
        Guid? changedByUserId = null)
    {
        if (academicYearId == Guid.Empty)
            throw new ArgumentException(
                "انتخاب سال تعلیمی الزامی است.");

        if (!Enum.IsDefined(newStatus))
            throw new ArgumentException(
                "وضعیت جدید سال تعلیمی معتبر نیست.");

        if (previousStatus.HasValue &&
            !Enum.IsDefined(previousStatus.Value))
        {
            throw new ArgumentException(
                "وضعیت قبلی سال تعلیمی معتبر نیست.");
        }

        if (previousStatus == newStatus)
            throw new ArgumentException(
                "وضعیت قبلی و جدید نمی‌توانند یکسان باشند.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(
                "ثبت دلیل تغییر وضعیت الزامی است.");

        if (reason.Trim().Length > 500)
            throw new ArgumentException(
                "دلیل تغییر وضعیت نمی‌تواند بیشتر از ۵۰۰ حرف باشد.");

        Id = Guid.NewGuid();
        AcademicYearId = academicYearId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedAtUtc = DateTime.UtcNow;
        Reason = reason.Trim();
        ChangedByUserId = changedByUserId;
    }
}