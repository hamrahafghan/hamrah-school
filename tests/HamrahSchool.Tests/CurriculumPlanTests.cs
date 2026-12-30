using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Tests;

public sealed class CurriculumPlanTests
{
    private static DateTime UtcTime(int minute = 0) =>
        new(2026, 12, 26, 12, minute, 0, DateTimeKind.Utc);

    private static AcademicYear CreateYear(Guid schoolId, bool active = false)
    {
        var year = new AcademicYear(
            schoolId,
            "۱۴۰۵",
            new DateOnly(2026, 3, 21),
            new DateOnly(2027, 3, 20));

        if (active)
            year.Activate();

        return year;
    }

    private static CurriculumPlan CreatePlan(
        Guid schoolId,
        AcademicYear year,
        int versionNumber = 1,
        CurriculumPlan? previousVersionPlan = null,
        CurriculumPlan? copiedFromPlan = null)
    {
        return new CurriculumPlan(
            schoolId,
            year,
            versionNumber,
            $"نصاب نسخه {versionNumber}",
            previousVersionPlan,
            copiedFromPlan,
            UtcTime());
    }

    private static CurriculumPlanTransitionContext Context(
        string reason = "بررسی و تأیید")
    {
        return new CurriculumPlanTransitionContext(
            Guid.NewGuid(),
            UtcTime(),
            reason,
            Guid.NewGuid());
    }

    private static CurriculumPlan ApproveInitialPlan(
        CurriculumPlan plan,
        AcademicYear year)
    {
        plan.Submit(year, Context("ارسال برای تأیید"));
        plan.Approve(year, null, Context());
        return plan;
    }

    [Fact]
    public void Constructor_ShouldBindPlanToSchoolAndAcademicYear()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId);
        var createdAt = UtcTime();

        var plan = new CurriculumPlan(
            schoolId,
            year,
            1,
            " نصاب آزمایشی ",
            createdAtUtc: createdAt);

        Assert.NotEqual(Guid.Empty, plan.Id);
        Assert.Equal(schoolId, plan.SchoolId);
        Assert.Equal(year.Id, plan.AcademicYearId);
        Assert.Equal(1, plan.VersionNumber);
        Assert.Equal(CurriculumPlanStatus.Draft, plan.Status);
        Assert.Equal("نصاب آزمایشی", plan.Name);
        Assert.Equal(year.Name, plan.EffectiveFromAcademicYear);
        Assert.Equal(createdAt, plan.CreatedAtUtc);
    }

    [Fact]
    public void Constructor_ShouldRejectInvalidScopeVersionAndName()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId);

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlan(Guid.Empty, year, 1, "نصاب"));

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlan(Guid.NewGuid(), year, 1, "نصاب"));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CurriculumPlan(schoolId, year, 0, "نصاب"));

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlan(schoolId, year, 1, " "));
    }

    [Fact]
    public void LegacyConstructor_ShouldFailClosedWithoutSchoolAndAcademicYear()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new CurriculumPlan("نصاب", "۱۴۰۵"));
    }

    [Fact]
    public void Constructor_ShouldRequireExplicitPreviousVersion()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId);

        Assert.Throws<ArgumentException>(() =>
            CreatePlan(schoolId, year, versionNumber: 2));
    }

    [Fact]
    public void Constructor_ShouldValidatePreviousVersionScopeAndSequence()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var previous = ApproveInitialPlan(
            CreatePlan(schoolId, year),
            year);

        Assert.Throws<ArgumentException>(() =>
            CreatePlan(
                Guid.NewGuid(),
                year,
                versionNumber: 2,
                previousVersionPlan: previous));

        Assert.Throws<ArgumentException>(() =>
            CreatePlan(
                schoolId,
                year,
                versionNumber: 3,
                previousVersionPlan: previous));
    }

    [Fact]
    public void Constructor_ShouldAllowIndependentCopyFromApprovedPlanInSameSchool()
    {
        var schoolId = Guid.NewGuid();
        var sourceYear = CreateYear(schoolId, active: true);
        var sourcePlan = ApproveInitialPlan(
            CreatePlan(schoolId, sourceYear),
            sourceYear);
        var destinationYear = new AcademicYear(
            schoolId,
            "۱۴۰۶",
            new DateOnly(2027, 3, 21),
            new DateOnly(2028, 3, 20));

        var copy = CreatePlan(
            schoolId,
            destinationYear,
            copiedFromPlan: sourcePlan);

        Assert.NotEqual(sourcePlan.Id, copy.Id);
        Assert.Equal(sourcePlan.Id, copy.CopiedFromPlanId);
        Assert.Null(copy.PreviousVersionPlanId);
        Assert.Equal(CurriculumPlanStatus.Approved, sourcePlan.Status);
        Assert.Equal(CurriculumPlanStatus.Draft, copy.Status);
    }

    [Fact]
    public void Submit_ShouldRequireDraftAndActiveOwnedYear()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var plan = CreatePlan(schoolId, year);
        var context = Context("ارسال برای بررسی");

        var auditEvent = plan.Submit(year, context);

        Assert.Equal(CurriculumPlanStatus.Submitted, plan.Status);
        Assert.Equal(context.OccurredAtUtc, plan.SubmittedAtUtc);
        Assert.Equal(CurriculumPlanAuditEventType.Submitted, auditEvent.EventType);
        Assert.Equal(CurriculumPlanStatus.Draft, auditEvent.FromStatus);
        Assert.Equal(CurriculumPlanStatus.Submitted, auditEvent.ToStatus);
        Assert.Equal(context.ActorId, auditEvent.ActorId);
        Assert.Equal(context.OccurredAtUtc, auditEvent.OccurredAtUtc);
        Assert.Equal(context.Reason, auditEvent.Reason);
        Assert.Equal(context.CorrelationId, auditEvent.CorrelationId);
    }

    [Fact]
    public void Submit_ShouldRejectUpcomingClosedAndSupersededYears()
    {
        var schoolId = Guid.NewGuid();
        var upcomingYear = CreateYear(schoolId);
        var upcomingPlan = CreatePlan(schoolId, upcomingYear);
        Assert.Throws<InvalidOperationException>(() =>
            upcomingPlan.Submit(upcomingYear, Context()));

        var closedYear = CreateYear(schoolId, active: true);
        var closedPlan = CreatePlan(schoolId, closedYear);
        closedYear.Close();
        Assert.Throws<InvalidOperationException>(() =>
            closedPlan.Submit(closedYear, Context()));

        var supersededYear = CreateYear(schoolId, active: true);
        var supersededPlan = CreatePlan(schoolId, supersededYear);
        supersededYear.Supersede();
        Assert.Throws<InvalidOperationException>(() =>
            supersededPlan.Submit(supersededYear, Context()));
    }

    [Fact]
    public void ReturnForCorrection_ShouldReturnSubmittedPlanToDraftWithAudit()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var plan = CreatePlan(schoolId, year);
        plan.Submit(year, Context("ارسال"));
        var context = Context("لطفاً ساعات پایه دهم اصلاح شود");

        var auditEvent = plan.ReturnForCorrection(year, context);

        Assert.Equal(CurriculumPlanStatus.Draft, plan.Status);
        Assert.Equal(
            CurriculumPlanAuditEventType.ReturnedForCorrection,
            auditEvent.EventType);
        Assert.Equal(CurriculumPlanStatus.Submitted, auditEvent.FromStatus);
        Assert.Equal(CurriculumPlanStatus.Draft, auditEvent.ToStatus);
        Assert.Equal(context.Reason, auditEvent.Reason);
    }

    [Fact]
    public void TransitionContext_ShouldRequireActorUtcTimeReasonAndCorrelation()
    {
        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlanTransitionContext(
                Guid.Empty,
                UtcTime(),
                "علت",
                Guid.NewGuid()));

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlanTransitionContext(
                Guid.NewGuid(),
                DateTime.SpecifyKind(UtcTime(), DateTimeKind.Unspecified),
                "علت",
                Guid.NewGuid()));

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlanTransitionContext(
                Guid.NewGuid(),
                UtcTime(),
                " ",
                Guid.NewGuid()));

        Assert.Throws<ArgumentException>(() =>
            new CurriculumPlanTransitionContext(
                Guid.NewGuid(),
                UtcTime(),
                "علت",
                Guid.Empty));
    }

    [Fact]
    public void RejectedPlan_ShouldBeTerminalAndRequireNewVersionForCorrection()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var rejectedPlan = CreatePlan(schoolId, year);
        rejectedPlan.Submit(year, Context("ارسال"));
        var rejection = rejectedPlan.Reject(year, Context("پوشش پایه‌ها کامل نیست"));

        Assert.Equal(CurriculumPlanStatus.Rejected, rejectedPlan.Status);
        Assert.Equal(CurriculumPlanStatus.Rejected, rejection.ToStatus);
        Assert.Equal("پوشش پایه‌ها کامل نیست", rejection.Reason);
        Assert.Throws<InvalidOperationException>(() =>
            rejectedPlan.Submit(year, Context()));
        Assert.Throws<InvalidOperationException>(() =>
            rejectedPlan.ReturnForCorrection(year, Context()));
        Assert.Throws<InvalidOperationException>(() =>
            rejectedPlan.EnsureEditable(year));

        var revision = CreatePlan(
            schoolId,
            year,
            versionNumber: 2,
            previousVersionPlan: rejectedPlan);

        Assert.Equal(CurriculumPlanStatus.Draft, revision.Status);
        Assert.Equal(rejectedPlan.Id, revision.PreviousVersionPlanId);
    }

    [Fact]
    public void Approve_ShouldOnlyTransitionSubmittedPlanInActiveYear()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var plan = CreatePlan(schoolId, year);

        Assert.Throws<InvalidOperationException>(() =>
            plan.Approve(year, null, Context()));

        plan.Submit(year, Context("ارسال"));
        plan.Approve(year, null, Context("تأیید رسمی"));

        Assert.Equal(CurriculumPlanStatus.Approved, plan.Status);
        Assert.True(plan.IsApproved);
        Assert.True(plan.IsActive);
    }

    [Fact]
    public void ApproveRevision_ShouldSupersedePreviousWithoutChangingItsContent()
    {
        var schoolId = Guid.NewGuid();
        var year = CreateYear(schoolId, active: true);
        var previous = ApproveInitialPlan(
            CreatePlan(schoolId, year),
            year);
        var previousId = previous.Id;
        var previousName = previous.Name;
        var previousVersion = previous.VersionNumber;
        var next = CreatePlan(
            schoolId,
            year,
            versionNumber: previousVersion!.Value + 1,
            previousVersionPlan: previous);
        next.Submit(year, Context("ارسال نسخه اصلاحی"));
        var context = Context("تأیید نسخه اصلاحی");

        var events = next.Approve(year, previous, context);

        Assert.Equal(CurriculumPlanStatus.Superseded, previous.Status);
        Assert.Equal(next.Id, previous.SupersededByPlanId);
        Assert.Equal(context.OccurredAtUtc, previous.SupersededAtUtc);
        Assert.Equal(previousId, previous.Id);
        Assert.Equal(previousName, previous.Name);
        Assert.Equal(previousVersion, previous.VersionNumber);
        Assert.Equal(CurriculumPlanStatus.Approved, next.Status);
        Assert.Equal(2, events.Count);
        Assert.Throws<InvalidOperationException>(() =>
            previous.EnsureGradeSubjectsEditable(year));
        Assert.Equal(CurriculumPlanAuditEventType.Superseded, events[0].EventType);
        Assert.Equal(CurriculumPlanAuditEventType.Approved, events[1].EventType);
        Assert.All(events, auditEvent =>
            Assert.Equal(context.CorrelationId, auditEvent.CorrelationId));
    }

    [Fact]
    public void EnsureEditable_ShouldOnlyAllowDraftInMutableYear()
    {
        var schoolId = Guid.NewGuid();
        var activeYear = CreateYear(schoolId, active: true);
        var draft = CreatePlan(schoolId, activeYear);

        Assert.Throws<InvalidOperationException>(() =>
            draft.EnsureEditable());
        draft.EnsureEditable(activeYear);
        draft.EnsureGradeSubjectsEditable(activeYear);

        var otherSchoolYear = CreateYear(Guid.NewGuid(), active: true);
        Assert.Throws<InvalidOperationException>(() =>
            draft.EnsureEditable(otherSchoolYear));

        var approved = ApproveInitialPlan(
            CreatePlan(schoolId, activeYear),
            activeYear);
        Assert.Throws<InvalidOperationException>(() =>
            approved.EnsureGradeSubjectsEditable(activeYear));

        var closedYear = CreateYear(schoolId, active: true);
        var closedYearDraft = CreatePlan(schoolId, closedYear);
        closedYear.Close();
        Assert.Throws<InvalidOperationException>(() =>
            closedYearDraft.EnsureEditable(closedYear));
    }
}
