namespace HamrahSchool.Core.Entities;

public class SchoolUserMembershipStatusHistory
{
    public Guid Id { get; set; }

    public Guid MembershipId { get; set; }

    // وضعیت قبلی؛ برای ثبت اولین وضعیت می‌تواند null باشد.
    public bool? PreviousIsActive { get; set; }

    // وضعیت جدید
    public bool NewIsActive { get; set; }

    // زمان تغییر وضعیت به UTC
    public DateTime ChangedAtUtc { get; set; }

    // کاربری که تغییر را انجام داده است
    public Guid? ChangedByUserId { get; set; }

    // دلیل تغییر وضعیت
    public string? Reason { get; set; }
}