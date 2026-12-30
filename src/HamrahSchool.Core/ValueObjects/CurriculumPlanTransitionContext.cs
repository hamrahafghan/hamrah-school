namespace HamrahSchool.Core.ValueObjects;

public sealed record CurriculumPlanTransitionContext
{
    public Guid ActorId { get; }

    public DateTime OccurredAtUtc { get; }

    public string Reason { get; }

    public Guid CorrelationId { get; }

    public CurriculumPlanTransitionContext(
        Guid actorId,
        DateTime occurredAtUtc,
        string reason,
        Guid correlationId)
    {
        if (actorId == Guid.Empty)
            throw new ArgumentException("عامل رویداد الزامی است.", nameof(actorId));

        if (occurredAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException(
                "زمان رویداد باید UTC باشد.",
                nameof(occurredAtUtc));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("علت رویداد الزامی است.", nameof(reason));

        if (reason.Trim().Length > 500)
            throw new ArgumentException(
                "علت رویداد نباید بیشتر از ۵۰۰ حرف باشد.",
                nameof(reason));

        if (correlationId == Guid.Empty)
            throw new ArgumentException(
                "شناسه هم‌بستگی رویداد الزامی است.",
                nameof(correlationId));

        ActorId = actorId;
        OccurredAtUtc = occurredAtUtc;
        Reason = reason.Trim();
        CorrelationId = correlationId;
    }
}
