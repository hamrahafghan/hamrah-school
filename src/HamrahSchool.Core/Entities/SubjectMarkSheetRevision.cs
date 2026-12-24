using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class SubjectMarkSheetRevision
{
    private SubjectMarkSheetRevision() { }

    public Guid Id { get; private set; }
    public Guid SubjectMarkSheetId { get; private set; }
    public int RevisionNumber { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public MarkSheetRevisionStatus Status { get; private set; }
    public string? ReturnReason { get; private set; }
    public Guid? ApprovedRevisionId { get; private set; }
    public Guid? SubmittedByUserId { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public DateTime? LockedAtUtc { get; private set; }

    public SubjectMarkSheetRevision(Guid markSheetId, int number, Guid actorId)
    {
        if (markSheetId == Guid.Empty || actorId == Guid.Empty || number < 1)
            throw new ArgumentException("اطلاعات Revision معتبر نیست.");
        Id = Guid.NewGuid(); SubjectMarkSheetId = markSheetId; RevisionNumber = number;
        CreatedByUserId = actorId; CreatedAtUtc = DateTime.UtcNow;
        Status = MarkSheetRevisionStatus.Draft;
    }

    public void Submit(Guid actorId)
    {
        if (Status is not (MarkSheetRevisionStatus.Draft or MarkSheetRevisionStatus.ReturnedForCorrection))
            throw new InvalidOperationException("این Revision قابل ارسال نیست.");
        if (actorId == Guid.Empty) throw new ArgumentException("کاربر معتبر نیست.");
        Status = MarkSheetRevisionStatus.Submitted; SubmittedByUserId = actorId;
        SubmittedAtUtc = DateTime.UtcNow; ReturnReason = null;
    }

    public void ReturnForCorrection(Guid actorId, string reason)
    {
        if (Status != MarkSheetRevisionStatus.Submitted) throw new InvalidOperationException("فقط Revision ارسال‌شده قابل برگشت است.");
        if (actorId == Guid.Empty || string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("کاربر و دلیل برگشت الزامی است.");
        Status = MarkSheetRevisionStatus.ReturnedForCorrection; ReturnReason = reason.Trim();
    }

    public void Approve(Guid actorId)
    {
        if (Status != MarkSheetRevisionStatus.Submitted) throw new InvalidOperationException("فقط Revision ارسال‌شده قابل تأیید است.");
        if (actorId == Guid.Empty) throw new ArgumentException("کاربر معتبر نیست.");
        Status = MarkSheetRevisionStatus.Approved; ApprovedRevisionId = Id;
        ApprovedByUserId = actorId; ApprovedAtUtc = DateTime.UtcNow;
    }

    public void Lock()
    {
        if (Status != MarkSheetRevisionStatus.Approved) throw new InvalidOperationException("فقط Revision تأییدشده قفل می‌شود.");
        Status = MarkSheetRevisionStatus.Locked; LockedAtUtc = DateTime.UtcNow;
    }
}
