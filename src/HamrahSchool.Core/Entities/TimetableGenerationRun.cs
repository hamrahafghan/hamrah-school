using HamrahSchool.Core.Enums;

namespace HamrahSchool.Core.Entities;

public sealed class TimetableGenerationRun
{
    public Guid Id { get; private set; }
    public Guid SchoolId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid? TimetableVersionId { get; private set; }
    public Guid? RequestedByUserId { get; private set; }
    public TimetableGenerationLifecycleStatus LifecycleStatus { get; private set; }
    public TimetableSolverStatus? SolverStatus { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public TimeSpan? Duration { get; private set; }
    public string? FailureReason { get; private set; }
    public string? SolverDetails { get; private set; }
    public int ErrorCount { get; private set; }
    public int WarningCount { get; private set; }
    public int InformationCount { get; private set; }

    private TimetableGenerationRun()
    {
    }

    public TimetableGenerationRun(
        Guid schoolId,
        Guid academicYearId,
        Guid? timetableVersionId,
        Guid? requestedByUserId)
    {
        if (schoolId == Guid.Empty)
            throw new ArgumentException(
                "شناسه مکتب الزامی است.");

        if (academicYearId == Guid.Empty)
            throw new ArgumentException(
                "شناسه سال تعلیمی الزامی است.");

        if (timetableVersionId.HasValue &&
            timetableVersionId.Value == Guid.Empty)
        {
            throw new ArgumentException(
                "شناسه نسخه جدول اوقات معتبر نیست.");
        }

        if (requestedByUserId.HasValue &&
            requestedByUserId.Value == Guid.Empty)
        {
            throw new ArgumentException(
                "شناسه درخواست‌کننده معتبر نیست.");
        }

        Id = Guid.NewGuid();
        SchoolId = schoolId;
        AcademicYearId = academicYearId;
        TimetableVersionId = timetableVersionId;
        RequestedByUserId = requestedByUserId;
        LifecycleStatus = TimetableGenerationLifecycleStatus.Running;
        SolverStatus = null;
        StartedAtUtc = DateTime.UtcNow;
        CompletedAtUtc = null;
        Duration = null;
        FailureReason = null;
        SolverDetails = null;
        ErrorCount = 0;
        WarningCount = 0;
        InformationCount = 0;
    }

    public void Complete(
        TimetableSolverStatus solverStatus,
        int errorCount,
        int warningCount,
        int informationCount,
        string? solverDetails)
    {
        EnsureRunning();

        if (!Enum.IsDefined(solverStatus))
            throw new ArgumentException(
                "وضعیت حل‌کننده معتبر نیست.");

        if (solverStatus == TimetableSolverStatus.Infeasible &&
            errorCount <= 0)
        {
            throw new ArgumentException(
                "نتیجه Infeasible باید حداقل یک خطای مدل داشته باشد.");
        }

        if (solverStatus == TimetableSolverStatus.ModelInvalid &&
            errorCount <= 0)
        {
            throw new ArgumentException(
                "نتیجه ModelInvalid باید حداقل یک خطا داشته باشد.");
        }

        ValidateCounts(
            errorCount,
            warningCount,
            informationCount);

        CompleteTerminal(
            TimetableGenerationLifecycleStatus.Completed,
            solverStatus,
            errorCount,
            warningCount,
            informationCount,
            null,
            solverDetails);
    }

    public void CompleteOptimal(
        int warningCount,
        int informationCount,
        string? solverDetails)
    {
        Complete(
            TimetableSolverStatus.Optimal,
            0,
            warningCount,
            informationCount,
            solverDetails);
    }

    public void CompleteFeasible(
        int warningCount,
        int informationCount,
        string? solverDetails)
    {
        Complete(
            TimetableSolverStatus.Feasible,
            0,
            warningCount,
            informationCount,
            solverDetails);
    }

    public void CompleteInfeasible(
        int errorCount,
        int warningCount,
        int informationCount,
        string? solverDetails)
    {
        Complete(
            TimetableSolverStatus.Infeasible,
            errorCount,
            warningCount,
            informationCount,
            solverDetails);
    }

    public void CompleteUnknown(
        int errorCount,
        int warningCount,
        int informationCount,
        string reason,
        string? solverDetails)
    {
        EnsureRunning();
        ValidateReason(reason);

        CompleteTerminal(
            TimetableGenerationLifecycleStatus.Completed,
            TimetableSolverStatus.Unknown,
            errorCount,
            warningCount,
            informationCount,
            reason.Trim(),
            solverDetails);
    }

    public void CompleteModelInvalid(
        int errorCount,
        int warningCount,
        int informationCount,
        string reason,
        string? solverDetails)
    {
        ValidateReason(reason);

        Complete(
            TimetableSolverStatus.ModelInvalid,
            errorCount,
            warningCount,
            informationCount,
            solverDetails);

        FailureReason = reason.Trim();
    }

    public void CompleteTimedOut(
        int warningCount,
        int informationCount,
        string reason,
        string? solverDetails)
    {
        EnsureRunning();
        ValidateReason(reason);
        ValidateCounts(0, warningCount, informationCount);

        CompleteTerminal(
            TimetableGenerationLifecycleStatus.Completed,
            TimetableSolverStatus.TimedOut,
            0,
            warningCount,
            informationCount,
            reason.Trim(),
            solverDetails);
    }

    public void Cancel(string reason)
    {
        EnsureRunning();
        ValidateReason(reason);

        CompleteTerminal(
            TimetableGenerationLifecycleStatus.Cancelled,
            null,
            0,
            0,
            0,
            reason.Trim(),
            null);
    }

    public void Fail(
        string reason,
        int errorCount,
        int warningCount,
        int informationCount,
        string? solverDetails)
    {
        EnsureRunning();
        ValidateReason(reason);
        ValidateCounts(
            errorCount,
            warningCount,
            informationCount);

        CompleteTerminal(
            TimetableGenerationLifecycleStatus.Failed,
            null,
            errorCount,
            warningCount,
            informationCount,
            reason.Trim(),
            solverDetails);
    }

    public void EnsureRunning()
    {
        if (LifecycleStatus !=
            TimetableGenerationLifecycleStatus.Running)
        {
            throw new InvalidOperationException(
                "اجرای تولید قبلاً به وضعیت پایانی رسیده است.");
        }
    }

    public void EnsureCanStart(
        AcademicYearStatus academicYearStatus,
        TimetableVersionStatus? timetableVersionStatus)
    {
        if (academicYearStatus != AcademicYearStatus.Active)
            throw new InvalidOperationException(
                "تولید جدول اوقات فقط برای سال تعلیمی فعال مجاز است.");

        if (timetableVersionStatus.HasValue &&
            timetableVersionStatus is not (
                TimetableVersionStatus.Draft or
                TimetableVersionStatus.Generated))
        {
            throw new InvalidOperationException(
                "تولید فقط برای نسخه Draft یا Generated مجاز است.");
        }
    }

    private void CompleteTerminal(
        TimetableGenerationLifecycleStatus lifecycleStatus,
        TimetableSolverStatus? solverStatus,
        int errorCount,
        int warningCount,
        int informationCount,
        string? failureReason,
        string? solverDetails)
    {
        ValidateCounts(
            errorCount,
            warningCount,
            informationCount);

        var completedAtUtc = DateTime.UtcNow;

        LifecycleStatus = lifecycleStatus;
        SolverStatus = solverStatus;
        CompletedAtUtc = completedAtUtc;
        Duration = completedAtUtc - StartedAtUtc;
        FailureReason =
            string.IsNullOrWhiteSpace(failureReason)
                ? null
                : failureReason.Trim();
        SolverDetails =
            string.IsNullOrWhiteSpace(solverDetails)
                ? null
                : solverDetails.Trim();
        ErrorCount = errorCount;
        WarningCount = warningCount;
        InformationCount = informationCount;
    }

    private static void ValidateCounts(
        int errorCount,
        int warningCount,
        int informationCount)
    {
        if (errorCount < 0 ||
            warningCount < 0 ||
            informationCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                "تعداد خطا، هشدار یا اطلاعات نمی‌تواند منفی باشد.");
        }
    }

    private static void ValidateReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException(
                "دلیل وضعیت پایانی تولید الزامی است.");

        if (reason.Trim().Length > 1000)
            throw new ArgumentException(
                "دلیل وضعیت پایانی بیش از ۱۰۰۰ حرف نمی‌تواند باشد.");
    }
}
