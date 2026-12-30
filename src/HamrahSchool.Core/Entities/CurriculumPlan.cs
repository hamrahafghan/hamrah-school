using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Core.Entities;

public class CurriculumPlan
{
    public Guid Id { get; private set; }

    public Guid? SchoolId { get; private set; }

    public Guid? AcademicYearId { get; private set; }

    public int? VersionNumber { get; private set; }

    public CurriculumPlanStatus Status { get; private set; }

    public Guid? PreviousVersionPlanId { get; private set; }

    public Guid? CopiedFromPlanId { get; private set; }

    public Guid? SupersededByPlanId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string EffectiveFromAcademicYear { get; private set; } = string.Empty;

    [NotMapped]
    public bool IsActive
    {
        get => Status == CurriculumPlanStatus.Approved;
        private set { }
    }

    [NotMapped]
    public bool IsApproved
    {
        get => Status == CurriculumPlanStatus.Approved;
        private set { }
    }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? SubmittedAtUtc { get; private set; }

    public DateTime? ApprovedAtUtc { get; private set; }

    public DateTime? RejectedAtUtc { get; private set; }

    public DateTime? SupersededAtUtc { get; private set; }

    private CurriculumPlan()
    {
    }

    public CurriculumPlan(
        Guid schoolId,
        AcademicYear academicYear,
        int versionNumber,
        string name,
        CurriculumPlan? previousVersionPlan = null,
        CurriculumPlan? copiedFromPlan = null,
        DateTime? createdAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(academicYear);

        if (schoolId == Guid.Empty)
            throw new ArgumentException("شناسه مکتب معتبر نیست.", nameof(schoolId));

        if (academicYear.SchoolId != schoolId)
            throw new ArgumentException(
                "سال تعلیمی به این مکتب تعلق ندارد.",
                nameof(academicYear));

        if (versionNumber < 1)
            throw new ArgumentOutOfRangeException(
                nameof(versionNumber),
                "شماره نسخه باید مثبت باشد.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نصاب درسی الزامی است.", nameof(name));

        if (createdAtUtc is { Kind: not DateTimeKind.Utc })
            throw new ArgumentException(
                "زمان ایجاد نصاب باید UTC باشد.",
                nameof(createdAtUtc));

        EnsureAcademicYearCanBeEdited(academicYear);
        ValidateLineage(
            schoolId,
            academicYear.Id,
            versionNumber,
            previousVersionPlan,
            copiedFromPlan);

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        AcademicYearId = academicYear.Id;
        VersionNumber = versionNumber;
        PreviousVersionPlanId = previousVersionPlan?.Id;
        CopiedFromPlanId = copiedFromPlan?.Id;
        Name = ValidateName(name);
        EffectiveFromAcademicYear = academicYear.Name;
        Status = CurriculumPlanStatus.Draft;
        CreatedAtUtc = createdAtUtc ?? DateTime.UtcNow;
    }

    [Obsolete(
        "ساخت نصاب بدون School و AcademicYear پشتیبانی نمی‌شود. از سازنده scoped استفاده کنید.")]
    public CurriculumPlan(string name, string effectiveFromAcademicYear)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نصاب درسی الزامی است.");

        if (string.IsNullOrWhiteSpace(effectiveFromAcademicYear))
            throw new ArgumentException("سال تعلیمی الزامی است.");

        throw new InvalidOperationException(
            "ساخت نصاب بدون شناسه مکتب و سال تعلیمی مجاز نیست.");
    }

    public CurriculumPlanAuditEvent CreateAuditEvent(
        CurriculumPlanTransitionContext context,
        string? changeSetJson = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureScopedIdentity();

        return CreateEvent(
            CurriculumPlanAuditEventType.Created,
            null,
            Status,
            context,
            changeSetJson: changeSetJson);
    }

    public CurriculumPlanAuditEvent ChangeName(
        string name,
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context)
    {
        EnsureEditable(academicYear);
        ArgumentNullException.ThrowIfNull(context);

        var normalizedName = ValidateName(name);
        var previousName = Name;
        Name = normalizedName;

        return CreateEvent(
            CurriculumPlanAuditEventType.ContentChanged,
            Status,
            Status,
            context,
            changeSetJson: JsonSerializer.Serialize(new
            {
                field = nameof(Name),
                before = previousName,
                after = normalizedName
            }));
    }

    public CurriculumPlanAuditEvent RecordContentChange(
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context,
        string changeSetJson)
    {
        EnsureEditable(academicYear);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(changeSetJson) ||
            changeSetJson.Length > 2000)
        {
            throw new ArgumentException(
                "شرح تغییر الزامی و حداکثر ۲۰۰۰ حرف است.",
                nameof(changeSetJson));
        }

        return CreateEvent(
            CurriculumPlanAuditEventType.ContentChanged,
            Status,
            Status,
            context,
            changeSetJson: changeSetJson);
    }

    public CurriculumPlanAuditEvent Submit(
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context)
    {
        EnsureTransitionAllowed(
            academicYear,
            context,
            CurriculumPlanStatus.Draft,
            requireActiveYear: true);

        Status = CurriculumPlanStatus.Submitted;
        SubmittedAtUtc = context.OccurredAtUtc;

        return CreateEvent(
            CurriculumPlanAuditEventType.Submitted,
            CurriculumPlanStatus.Draft,
            Status,
            context);
    }

    public CurriculumPlanAuditEvent ReturnForCorrection(
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context)
    {
        EnsureTransitionAllowed(
            academicYear,
            context,
            CurriculumPlanStatus.Submitted,
            requireActiveYear: true);

        Status = CurriculumPlanStatus.Draft;

        return CreateEvent(
            CurriculumPlanAuditEventType.ReturnedForCorrection,
            CurriculumPlanStatus.Submitted,
            Status,
            context);
    }

    public CurriculumPlanAuditEvent Reject(
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context)
    {
        EnsureTransitionAllowed(
            academicYear,
            context,
            CurriculumPlanStatus.Submitted,
            requireActiveYear: true);

        Status = CurriculumPlanStatus.Rejected;
        RejectedAtUtc = context.OccurredAtUtc;

        return CreateEvent(
            CurriculumPlanAuditEventType.Rejected,
            CurriculumPlanStatus.Submitted,
            Status,
            context);
    }

    public IReadOnlyList<CurriculumPlanAuditEvent> Approve(
        AcademicYear academicYear,
        CurriculumPlan? currentlyApprovedPlan,
        CurriculumPlanTransitionContext context)
    {
        EnsureTransitionAllowed(
            academicYear,
            context,
            CurriculumPlanStatus.Submitted,
            requireActiveYear: true);

        if (currentlyApprovedPlan is not null)
        {
            if (ReferenceEquals(this, currentlyApprovedPlan) ||
                currentlyApprovedPlan.Status != CurriculumPlanStatus.Approved ||
                currentlyApprovedPlan.SchoolId != SchoolId ||
                currentlyApprovedPlan.AcademicYearId != AcademicYearId ||
            currentlyApprovedPlan.VersionNumber is not int previousVersion ||
            VersionNumber is not int currentVersion ||
            previousVersion >= currentVersion ||
                currentlyApprovedPlan.SupersededByPlanId.HasValue)
            {
                throw new InvalidOperationException(
                    "نسخه تأییدشده قبلی با این نصاب سازگار نیست.");
            }
        }

        var events = new List<CurriculumPlanAuditEvent>(currentlyApprovedPlan is null ? 1 : 2);

        if (currentlyApprovedPlan is not null)
        {
            currentlyApprovedPlan.Status = CurriculumPlanStatus.Superseded;
            currentlyApprovedPlan.SupersededByPlanId = Id;
            currentlyApprovedPlan.SupersededAtUtc = context.OccurredAtUtc;

            events.Add(currentlyApprovedPlan.CreateEvent(
                CurriculumPlanAuditEventType.Superseded,
                CurriculumPlanStatus.Approved,
                CurriculumPlanStatus.Superseded,
                context));
        }

        Status = CurriculumPlanStatus.Approved;
        ApprovedAtUtc = context.OccurredAtUtc;

        events.Add(CreateEvent(
            CurriculumPlanAuditEventType.Approved,
            CurriculumPlanStatus.Submitted,
            Status,
            context));

        return events.AsReadOnly();
    }

    public CurriculumPlanAuditEvent SupersedeBy(
        CurriculumPlan successor,
        CurriculumPlanTransitionContext context)
    {
        ArgumentNullException.ThrowIfNull(successor);
        ArgumentNullException.ThrowIfNull(context);
        EnsureScopedIdentity();

        if (Status != CurriculumPlanStatus.Approved ||
            successor.Status != CurriculumPlanStatus.Submitted ||
            successor.SchoolId != SchoolId ||
            successor.AcademicYearId != AcademicYearId ||
            successor.PreviousVersionPlanId != Id ||
            VersionNumber is not int currentVersion ||
            successor.VersionNumber != currentVersion + 1 ||
            SupersededByPlanId.HasValue)
        {
            throw new InvalidOperationException(
                "فقط نسخه تأییدشده قبلی با نسخه اصلاحی مستقیم قابل جایگزینی است.");
        }

        Status = CurriculumPlanStatus.Superseded;
        SupersededByPlanId = successor.Id;
        SupersededAtUtc = context.OccurredAtUtc;

        return CreateEvent(
            CurriculumPlanAuditEventType.Superseded,
            CurriculumPlanStatus.Approved,
            Status,
            context);
    }

    public void MakeDraft()
    {
        if (Status != CurriculumPlanStatus.Draft)
            throw new InvalidOperationException(
                "فقط نسخه پیش‌نویس می‌تواند در وضعیت Draft باقی بماند.");
    }

    public void ApproveAndActivate()
    {
        throw new InvalidOperationException(
            "تأیید مستقیم مجاز نیست؛ نصاب باید با actor، سال باز و علت از Submitted تأیید شود.");
    }

    public void Deactivate()
    {
        throw new InvalidOperationException(
            "فعال‌سازی یا غیرفعال‌سازی مستقل از وضعیت Plan پشتیبانی نمی‌شود.");
    }

    public void Activate()
    {
        throw new InvalidOperationException(
            "فعال‌سازی مستقل از گردش‌کار وضعیت Plan پشتیبانی نمی‌شود.");
    }

    public void EnsureEditable()
    {
        throw new InvalidOperationException(
            "برای بررسی ویرایش نصاب، AcademicYear متعلق به آن الزامی است.");
    }

    public void EnsureEditable(AcademicYear academicYear)
    {
        ArgumentNullException.ThrowIfNull(academicYear);
        EnsureAcademicYearMatches(academicYear);
        EnsureAcademicYearCanBeEdited(academicYear);
        EnsureDraftStatus();
    }

    public void EnsureGradeSubjectsEditable(AcademicYear academicYear)
    {
        EnsureEditable(academicYear);
    }

    private CurriculumPlanAuditEvent CreateEvent(
        CurriculumPlanAuditEventType eventType,
        CurriculumPlanStatus? fromStatus,
        CurriculumPlanStatus toStatus,
        CurriculumPlanTransitionContext context,
        string? changeSetJson = null)
    {
        EnsureScopedIdentity();

        return new CurriculumPlanAuditEvent(
            Guid.NewGuid(),
            Id,
            SchoolId!.Value,
            AcademicYearId!.Value,
            VersionNumber!.Value,
            eventType,
            fromStatus,
            toStatus,
            context.ActorId,
            context.OccurredAtUtc,
            context.Reason,
            context.CorrelationId,
            ChangeSetJson: changeSetJson);
    }

    private void EnsureTransitionAllowed(
        AcademicYear academicYear,
        CurriculumPlanTransitionContext context,
        CurriculumPlanStatus expectedStatus,
        bool requireActiveYear)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(academicYear);
        EnsureScopedIdentity();
        EnsureAcademicYearMatches(academicYear);

        if (requireActiveYear && academicYear.Status != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "ارسال یا تأیید نصاب فقط در سال تعلیمی فعال مجاز است.");

        if (Status != expectedStatus)
            throw new InvalidOperationException(
                $"انتقال از وضعیت {Status} مجاز نیست.");
    }

    private void EnsureAcademicYearMatches(AcademicYear academicYear)
    {
        if (academicYear.Id != AcademicYearId ||
            academicYear.SchoolId != SchoolId)
        {
            throw new InvalidOperationException(
                "سال تعلیمی به مکتب این نصاب تعلق ندارد.");
        }
    }

    private void EnsureScopedIdentity()
    {
        if (SchoolId is null ||
            AcademicYearId is null ||
            VersionNumber is null or < 1)
        {
            throw new InvalidOperationException(
                "نصاب قدیمی تا تعیین مکتب، سال تعلیمی و شماره نسخه قابل استفاده نیست.");
        }
    }

    private void EnsureDraftStatus()
    {
        if (Status != CurriculumPlanStatus.Draft)
            throw new InvalidOperationException(
                "فقط نصاب در وضعیت Draft قابل ویرایش است.");
    }

    private static void EnsureAcademicYearCanBeEdited(AcademicYear academicYear)
    {
        if (academicYear.Status is AcademicYearStatus.Closed or AcademicYearStatus.Superseded)
            throw new InvalidOperationException(
                "نصاب سال تعلیمی بسته یا جایگزین‌شده قابل تغییر نیست.");
    }

    private static void ValidateLineage(
        Guid schoolId,
        Guid academicYearId,
        int versionNumber,
        CurriculumPlan? previousVersionPlan,
        CurriculumPlan? copiedFromPlan)
    {
        if (previousVersionPlan is not null && copiedFromPlan is not null)
            throw new ArgumentException(
                "نسخه نمی‌تواند هم‌زمان نسخه اصلاحی و کپی سال جدید باشد.");

        if (previousVersionPlan is not null)
        {
            if (versionNumber < 2 ||
                previousVersionPlan.SchoolId != schoolId ||
                previousVersionPlan.AcademicYearId != academicYearId ||
                previousVersionPlan.VersionNumber != versionNumber - 1 ||
                previousVersionPlan.Status is not (
                    CurriculumPlanStatus.Approved or
                    CurriculumPlanStatus.Rejected or
                    CurriculumPlanStatus.Superseded))
            {
                throw new ArgumentException(
                    "نسخه قبلی باید متعلق به همان مکتب و سال و بلافاصله پیش از این نسخه باشد.",
                    nameof(previousVersionPlan));
            }
        }
        else if (versionNumber != 1)
        {
            throw new ArgumentException(
                "نسخه‌های بعدی باید نسخه قبلی صریح داشته باشند.",
                nameof(previousVersionPlan));
        }

        if (copiedFromPlan is not null &&
            (versionNumber != 1 ||
             copiedFromPlan.SchoolId != schoolId ||
             copiedFromPlan.AcademicYearId == academicYearId ||
             copiedFromPlan.Status != CurriculumPlanStatus.Approved))
        {
            throw new ArgumentException(
                "منبع کپی باید نصاب تأییدشده همان مکتب در سال دیگری باشد.",
                nameof(copiedFromPlan));
        }
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام نصاب درسی الزامی است.", nameof(name));

        var normalizedName = name.Trim();
        if (normalizedName.Length > 200)
            throw new ArgumentException(
                "نام نصاب درسی نباید بیشتر از ۲۰۰ حرف باشد.",
                nameof(name));

        return normalizedName;
    }
}
