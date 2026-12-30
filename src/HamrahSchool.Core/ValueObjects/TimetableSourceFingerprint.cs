using HamrahSchool.Core.Enums;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace HamrahSchool.Core.ValueObjects;

public static class TimetableSourceFingerprint
{
    private const string Prefix = "v1:sha256:";

    public static string Compute(TimetableSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var records = new List<FingerprintRecord>();
        Add(records, "context", $"{snapshot.SchoolId:D}:{snapshot.AcademicYearId:D}",
            snapshot.SchoolId.ToString("D"),
            snapshot.AcademicYearId.ToString("D"));
        Add(records, "settings", snapshot.TimetableSettingsId.ToString("D"),
            snapshot.TimetableSettingsId.ToString("D"),
            Number(snapshot.Settings.SchoolDayCount),
            Number(snapshot.Settings.PeriodDurationMinutes),
            Boolean(snapshot.Settings.IsActive));

        foreach (var section in snapshot.Sections)
        {
            Add(records, "section", section.ClassSectionId.ToString("D"),
                section.SchoolId.ToString("D"),
                section.AcademicYearId.ToString("D"),
                section.CurriculumPlanId?.ToString("D") ?? string.Empty,
                Number(section.GradeNumber),
                section.SectionName,
                section.CurriculumPlanName,
                Number(section.CurriculumPlanVersionNumber));
        }

        foreach (var shift in snapshot.Shifts)
        {
            Add(records, "shift", shift.TimetableShiftId.ToString("D"),
                shift.TimetableSettingsId.ToString("D"),
                shift.SchoolId.ToString("D"),
                shift.Name,
                shift.NormalizedName,
                Number(shift.SortOrder),
                Time(shift.StartTime),
                Time(shift.EndTime),
                Boolean(shift.IsActive));

            foreach (var period in shift.Periods)
            {
                Add(records, "period", period.TimetablePeriodId.ToString("D"),
                    period.TimetableShiftId.ToString("D"),
                    Number(period.PeriodNumber),
                    Time(period.StartTime),
                    Time(period.EndTime),
                    Boolean(period.IsActive));
            }
        }

        foreach (var breakTime in snapshot.Breaks)
        {
            Add(records, "break", breakTime.TimetableBreakId.ToString("D"),
                breakTime.TimetableShiftId.ToString("D"),
                breakTime.Name,
                Time(breakTime.StartTime),
                Time(breakTime.EndTime),
                Number(breakTime.AfterPeriodNumber),
                Boolean(breakTime.IsActive));
        }

        foreach (var subject in snapshot.CurriculumSubjects)
        {
            Add(records, "grade-subject", subject.GradeSubjectId.ToString("D"),
                subject.CurriculumPlanId.ToString("D"),
                subject.SubjectId.ToString("D"),
                subject.SubjectCode,
                subject.SubjectName,
                Number(subject.GradeNumber),
                Number(subject.WeeklyHours),
                Boolean(subject.IsActive));
        }

        foreach (var capacity in snapshot.TeacherCapacities)
        {
            Add(records, "teacher-capacity", capacity.TeacherId.ToString("D"),
                capacity.TeacherNumber,
                capacity.TeacherName,
                Number(capacity.WeeklyTeachingHours),
                Boolean(capacity.IsActive));
        }

        foreach (var assignment in snapshot.TeacherAssignments)
        {
            Add(records, "teacher-assignment",
                assignment.TeacherAssignmentId.ToString("D"),
                assignment.SchoolId.ToString("D"),
                assignment.AcademicYearId.ToString("D"),
                assignment.ClassSectionId.ToString("D"),
                assignment.GradeSubjectId.ToString("D"),
                assignment.SubjectId.ToString("D"),
                assignment.TeacherId.ToString("D"),
                assignment.TeacherNumber,
                assignment.TeacherName,
                Boolean(assignment.IsActive));
        }

        foreach (var assignment in snapshot.PrimaryAssignments)
        {
            Add(records, "primary-assignment",
                assignment.PrimaryClassroomAssignmentGroupId.ToString("D"),
                assignment.SchoolId.ToString("D"),
                assignment.AcademicYearId.ToString("D"),
                assignment.ClassSectionId.ToString("D"),
                assignment.TeacherId.ToString("D"),
                assignment.TeacherNumber,
                assignment.TeacherName,
                Boolean(assignment.IsActive));
        }

        foreach (var supervisor in snapshot.Supervisors)
        {
            var sourceId = supervisor.SourceKind switch
            {
                TimetableEntrySourceKind.PrimaryClassroomAssignment =>
                    supervisor.PrimaryClassroomAssignmentGroupId!.Value,
                TimetableEntrySourceKind.TeacherAssignment =>
                    supervisor.ClassSupervisorAssignmentId!.Value,
                _ => throw new InvalidOperationException(
                    "منبع سرپرست برای Fingerprint معتبر نیست.")
            };

            Add(records, "supervisor",
                $"{(int)supervisor.SourceKind}:{sourceId:D}",
                OptionalGuid(supervisor.ClassSupervisorAssignmentId),
                supervisor.SchoolId.ToString("D"),
                supervisor.AcademicYearId.ToString("D"),
                supervisor.ClassSectionId.ToString("D"),
                supervisor.TeacherId.ToString("D"),
                Number((int)supervisor.SourceKind),
                OptionalGuid(supervisor.PrimaryClassroomAssignmentGroupId),
                OptionalGuid(supervisor.TeacherAssignmentId),
                supervisor.TeacherName,
                Boolean(supervisor.IsActive));
        }

        foreach (var assignment in snapshot.SectionShifts)
        {
            Add(records, "section-shift",
                assignment.ClassSectionShiftAssignmentId.ToString("D"),
                assignment.SchoolId.ToString("D"),
                assignment.AcademicYearId.ToString("D"),
                assignment.ClassSectionId.ToString("D"),
                assignment.TimetableShiftId.ToString("D"),
                assignment.ShiftName,
                Number(assignment.GradeNumber),
                Boolean(assignment.IsActive));
        }

        records.Sort(FingerprintRecordComparer.Instance);

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(
                   stream,
                   new UTF8Encoding(false, true),
                   leaveOpen: true))
        {
            writer.Write(records.Count);
            foreach (var record in records)
            {
                WriteField(writer, record.Type);
                WriteField(writer, record.Key);
                writer.Write(record.Fields.Length);
                foreach (var field in record.Fields)
                    WriteField(writer, field);
            }
        }

        var digest = SHA256.HashData(stream.ToArray());
        return $"{Prefix}{Convert.ToHexString(digest).ToLowerInvariant()}";
    }

    public static bool IsValid(string? fingerprint)
    {
        if (fingerprint is null ||
            fingerprint.Length != Prefix.Length + 64 ||
            !fingerprint.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return fingerprint.AsSpan(Prefix.Length).IndexOfAnyExcept(
            "0123456789abcdef") < 0;
    }

    private static void Add(
        ICollection<FingerprintRecord> records,
        string type,
        string key,
        params string?[] fields)
    {
        records.Add(new FingerprintRecord(
            type,
            key,
            fields.Select(Normalize).ToArray()));
    }

    private static string? Normalize(string? value)
    {
        return value is null
            ? null
            : ShiftNameCanonicalizerV1.NormalizeNfc(value);
    }

    private static string Number(int value) =>
        value.ToString(CultureInfo.InvariantCulture);

    private static string? Number(int? value) =>
        value?.ToString(CultureInfo.InvariantCulture);

    private static string Boolean(bool value) => value ? "1" : "0";

    private static string? Time(TimeOnly? value) =>
        value?.Ticks.ToString(CultureInfo.InvariantCulture);

    private static string Time(TimeOnly value) =>
        value.Ticks.ToString(CultureInfo.InvariantCulture);

    private static string? OptionalGuid(Guid? value) =>
        value?.ToString("D");

    private static void WriteField(BinaryWriter writer, string? field)
    {
        writer.Write(field is not null);
        if (field is not null)
            writer.Write(field);
    }

    private sealed record FingerprintRecord(
        string Type,
        string Key,
        string?[] Fields);

    private sealed class FingerprintRecordComparer :
        IComparer<FingerprintRecord>
    {
        public static FingerprintRecordComparer Instance { get; } = new();

        public int Compare(
            FingerprintRecord? left,
            FingerprintRecord? right)
        {
            if (ReferenceEquals(left, right))
                return 0;
            if (left is null)
                return -1;
            if (right is null)
                return 1;

            var typeComparison = StringComparer.Ordinal.Compare(
                left.Type,
                right.Type);
            if (typeComparison != 0)
                return typeComparison;

            var keyComparison = StringComparer.Ordinal.Compare(
                left.Key,
                right.Key);
            if (keyComparison != 0)
                return keyComparison;

            var commonLength = Math.Min(
                left.Fields.Length,
                right.Fields.Length);
            for (var index = 0; index < commonLength; index++)
            {
                var fieldComparison = CompareNullable(
                    left.Fields[index],
                    right.Fields[index]);
                if (fieldComparison != 0)
                    return fieldComparison;
            }

            return left.Fields.Length.CompareTo(right.Fields.Length);
        }

        private static int CompareNullable(string? left, string? right)
        {
            if (left is null)
                return right is null ? 0 : -1;
            if (right is null)
                return 1;

            return StringComparer.Ordinal.Compare(left, right);
        }
    }
}
