namespace HamrahSchool.Core.Entities;

public class StudentSchoolRecordStatusHistory
{
    public Guid Id { get; private set; }

    public Guid StudentSchoolRecordId { get; private set; }

    public StudentSchoolRecordStatus? PreviousStatus { get; private set; }

    public StudentSchoolRecordStatus NewStatus { get; private set; }

    public DateTime ChangedAtUtc { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid? ChangedByUserId { get; private set; }

    private StudentSchoolRecordStatusHistory()
    {
    }

    public StudentSchoolRecordStatusHistory(
        Guid studentSchoolRecordId,
        StudentSchoolRecordStatus? previousStatus,
        StudentSchoolRecordStatus newStatus,
        string reason,
        Guid? changedByUserId = null)
    {
        if (studentSchoolRecordId == Guid.Empty)
            throw new ArgumentException("پرونده شاگرد معتبر نیست.");

        if (!Enum.IsDefined(newStatus))
            throw new ArgumentException("وضعیت جدید پرونده معتبر نیست.");

        if (previousStatus.HasValue &&
            !Enum.IsDefined(previousStatus.Value))
            throw new ArgumentException("وضعیت قبلی پرونده معتبر نیست.");

        if (previousStatus == newStatus)
            throw new ArgumentException(
                "وضعیت قبلی و جدید نمی‌توانند یکسان باشند.");

        if (changedByUserId == Guid.Empty)
            throw new ArgumentException("شناسه کاربر معتبر نیست.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("ثبت دلیل تغییر وضعیت الزامی است.");

        if (reason.Trim().Length > 500)
            throw new ArgumentException(
                "دلیل تغییر وضعیت نمی‌تواند بیشتر از ۵۰۰ حرف باشد.");

        Id = Guid.NewGuid();
        StudentSchoolRecordId = studentSchoolRecordId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedAtUtc = DateTime.UtcNow;
        Reason = reason.Trim();
        ChangedByUserId = changedByUserId;
    }
}
