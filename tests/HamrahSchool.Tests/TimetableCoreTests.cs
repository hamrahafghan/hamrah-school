using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Core.Services;
using HamrahSchool.Core.ValueObjects;

namespace HamrahSchool.Tests;

public sealed class TimetableCoreTests
{
    [Fact]
    public void TimetableSettings_ShouldUseApprovedDefaultsAndOwnShifts()
    {
        var schoolId = Guid.NewGuid();
        var settings = new TimetableSettings(schoolId);
        var shift = CreateShift(settings, schoolId, " Morning ");

        settings.AddShift(shift);

        Assert.Equal(6, settings.SchoolDayCount);
        Assert.Equal(45, settings.PeriodDurationMinutes);
        Assert.True(settings.IsActive);
        Assert.NotNull(settings.UpdatedAtUtc);
        Assert.Same(shift, Assert.Single(settings.Shifts));
        Assert.Equal(" Morning ", shift.Name);
        Assert.Equal("morning", shift.NormalizedName);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    public void TimetableSettings_ShouldRejectNonSixDayWeek(int days)
    {
        var settings = new TimetableSettings(Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => settings.ChangeSchoolDayCount(days));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(60)]
    public void TimetableSettings_ShouldRejectNon45MinutePeriod(int minutes)
    {
        var settings = new TimetableSettings(Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => settings.ChangePeriodDurationMinutes(minutes));
    }

    [Fact]
    public void TimetableSettings_ShouldRejectEmptySchoolId()
    {
        Assert.Throws<ArgumentException>(
            () => new TimetableSettings(Guid.Empty));
    }

    [Fact]
    public void TimetableSettings_ShouldRejectDuplicateNormalizedShiftNames()
    {
        var schoolId = Guid.NewGuid();
        var settings = new TimetableSettings(schoolId);
        settings.AddShift(CreateShift(settings, schoolId, "Morning"));

        Assert.Throws<InvalidOperationException>(
            () => settings.AddShift(CreateShift(
                settings,
                schoolId,
                "  MORNING  ",
                sortOrder: 2)));
    }

    [Fact]
    public void TimetableShiftName_ShouldEnforceSchoolWideUniquenessAcrossSettings()
    {
        var schoolId = Guid.NewGuid();
        var firstSettings = new TimetableSettings(schoolId);
        var secondSettings = new TimetableSettings(schoolId);
        var first = CreateShift(firstSettings, schoolId, "Morning");
        var second = CreateShift(secondSettings, schoolId, "  MORNING  ");

        Assert.Throws<InvalidOperationException>(
            () => TimetableSettings.EnsureSchoolWideShiftNamesAreUnique(
                [first, second]));

        var otherSchoolSettings = new TimetableSettings(Guid.NewGuid());
        var otherSchoolShift = CreateShift(
            otherSchoolSettings,
            otherSchoolSettings.SchoolId,
            "Morning");

        TimetableSettings.EnsureSchoolWideShiftNamesAreUnique(
            [first, otherSchoolShift]);
    }

    [Fact]
    public void TimetableSettings_ShouldRejectRenameCollisionWithoutChangingName()
    {
        var schoolId = Guid.NewGuid();
        var settings = new TimetableSettings(schoolId);
        var first = CreateShift(settings, schoolId, "Morning");
        var otherSettings = new TimetableSettings(schoolId);
        var other = CreateShift(otherSettings, schoolId, "Afternoon");
        settings.AddShift(first);

        Assert.Throws<InvalidOperationException>(
            () => settings.UpdateShift(
                first.Id,
                " AFTERNOON ",
                first.StartTime,
                first.EndTime,
                1,
                [first, other]));

        Assert.Equal("Morning", first.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\u00A0\u3000 ")]
    public void TimetableShift_ShouldRejectNullEmptyOrWhitespaceName(string? name)
    {
        var settings = new TimetableSettings(Guid.NewGuid());

        Assert.ThrowsAny<ArgumentException>(
            () => new TimetableShift(
                settings.Id,
                settings.SchoolId,
                name!,
                null,
                null,
                1));
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldCollapseUnicodeWhitespaceAndPreserveDisplay()
    {
        var normalized = ShiftNameCanonicalizerV1.Normalize(
            "\u00A0 Morning\t\u2003 shift \u3000");
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "\u00A0 Morning\t\u2003 shift \u3000",
            null,
            null,
            1);

        Assert.Equal("morning shift", normalized);
        Assert.Equal("\u00A0 Morning\t\u2003 shift \u3000", shift.Name);
        Assert.Equal(normalized, shift.NormalizedName);
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldNormalizeNfcAndLatinCaseInvariantly()
    {
        Assert.Equal(
            ShiftNameCanonicalizerV1.Normalize("Café"),
            ShiftNameCanonicalizerV1.Normalize("Cafe\u0301"));
        Assert.Equal("café", ShiftNameCanonicalizerV1.Normalize("CAFÉ"));
        Assert.Equal(
            ShiftNameCanonicalizerV1.Normalize("Straße"),
            ShiftNameCanonicalizerV1.Normalize("STRASSE"));
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldUseUnicode151FullLatinCaseFolding()
    {
        Assert.Equal("15.1.0", ShiftNameCanonicalizerV1.UnicodeVersion);
        Assert.Equal("a\u02BE", ShiftNameCanonicalizerV1.Normalize("\u1E9A"));
        Assert.Equal(
            ShiftNameCanonicalizerV1.Normalize("\u1100\u1161"),
            ShiftNameCanonicalizerV1.Normalize("\uAC00"));
        Assert.Equal(
            "\u00E0\u0315",
            ShiftNameCanonicalizerV1.Normalize("a\u0315\u0300"));
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldNotCaseFoldNonLatinScripts()
    {
        Assert.NotEqual(
            ShiftNameCanonicalizerV1.Normalize("\u03A3"),
            ShiftNameCanonicalizerV1.Normalize("\u03C3"));
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldRejectInvalidUtf16()
    {
        var invalidInputs = new[]
        {
            "\uD800",
            "\uDC00",
            "\uD800A",
            "\uDC00\uD800"
        };

        foreach (var input in invalidInputs)
        {
            Assert.Throws<ArgumentException>(
                () => ShiftNameCanonicalizerV1.Normalize(input));
        }
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldAcceptValidSurrogatePair()
    {
        Assert.Equal(
            "café \U0001F600",
            ShiftNameCanonicalizerV1.Normalize("CAFÉ \U0001F600"));
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldMatchAllUnicode151NfcVectors()
    {
        const string resourceName =
            "HamrahSchool.Tests.Data.NormalizationTest-15.1.0.txt.gz";
        const string expectedCorpusSha256 =
            "871238e37e3be0696ec2bd0891119a041b052da1a84485eda05a5438724b223e";
        const int expectedVectorCount = 19074;
        const int relationsPerVector = 5;

        using var compressedCorpus = typeof(TimetableCoreTests)
            .Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                "Unicode 15.1 NormalizationTest corpus is missing.");
        using var gzip = new GZipStream(
            compressedCorpus,
            CompressionMode.Decompress);
        using var corpusBuffer = new MemoryStream();
        gzip.CopyTo(corpusBuffer);
        var corpusBytes = corpusBuffer.ToArray();
        var corpusSha256 = Convert.ToHexString(
                SHA256.HashData(corpusBytes))
            .ToLowerInvariant();

        Assert.Equal(expectedCorpusSha256, corpusSha256);

        using var reader = new StringReader(
            new UTF8Encoding(false, true).GetString(corpusBytes));
        var vectorCount = 0;
        var relationCount = 0;
        var mismatches = new List<string>();

        while (reader.ReadLine() is { } line)
        {
            var commentIndex = line.IndexOf('#');
            var data = (commentIndex < 0 ? line : line[..commentIndex]).Trim();
            if (data.Length == 0 || data[0] == '@')
                continue;

            var columns = data.Split(';');
            if (columns.Length < 5)
                throw new InvalidOperationException(
                    $"Malformed Unicode 15.1 NFC vector at row {vectorCount + 1}.");

            var sources = new[] { 0, 1, 2, 3, 4 };
            var targets = new[] { 1, 1, 1, 3, 3 };
            for (var relation = 0; relation < relationsPerVector; relation++)
            {
                var input = DecodeCodePoints(columns[sources[relation]]);
                var expected = DecodeCodePoints(columns[targets[relation]]);
                var actual = ShiftNameCanonicalizerV1.NormalizeNfc(input);
                relationCount++;

                if (!StringComparer.Ordinal.Equals(actual, expected))
                {
                    if (mismatches.Count < 10)
                    {
                        mismatches.Add(
                            $"row {vectorCount + 1}, relation {relation + 1}");
                    }
                }
            }

            vectorCount++;
        }

        Assert.Equal(expectedVectorCount, vectorCount);
        Assert.Equal(expectedVectorCount * relationsPerVector, relationCount);
        Assert.True(
            mismatches.Count == 0,
            $"NFC conformance mismatches: {string.Join(", ", mismatches)}");

        static string DecodeCodePoints(string column)
        {
            var result = new StringBuilder();
            foreach (var codePoint in column.Split(
                         ' ',
                         StringSplitOptions.RemoveEmptyEntries))
            {
                var value = int.Parse(
                    codePoint,
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture);
                result.Append(new Rune(value).ToString());
            }

            return result.ToString();
        }
    }

    [Fact]
    public void ShiftNameCanonicalizer_ShouldPreserveDariPashtoAndArabicDistinctions()
    {
        Assert.NotEqual(
            ShiftNameCanonicalizerV1.Normalize("ی"),
            ShiftNameCanonicalizerV1.Normalize("ي"));
        Assert.NotEqual(
            ShiftNameCanonicalizerV1.Normalize("ک"),
            ShiftNameCanonicalizerV1.Normalize("ك"));
    }

    [Fact]
    public void TimetableShift_ShouldRejectMissingTimePair()
    {
        Assert.Throws<ArgumentException>(
            () => new TimetableShift(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "صبح",
                new TimeOnly(8, 0),
                null,
                1));
    }

    [Theory]
    [InlineData(44)]
    [InlineData(46)]
    public void TimetablePeriod_ShouldRequire45Minutes(int duration)
    {
        var start = new TimeOnly(8, 0);

        Assert.Throws<ArgumentException>(
            () => new TimetablePeriod(
                Guid.NewGuid(),
                1,
                start,
                start.AddMinutes(duration)));
    }

    [Fact]
    public void TimetableShift_ShouldOwnPeriodsAndEnforceSchedule()
    {
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "صبح",
            new TimeOnly(8, 0),
            new TimeOnly(10, 0),
            1);
        var first = new TimetablePeriod(
            shift.Id,
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 45));
        var adjacent = new TimetablePeriod(
            shift.Id,
            2,
            new TimeOnly(8, 45),
            new TimeOnly(9, 30));

        shift.AddPeriod(first);
        shift.AddPeriod(adjacent);
        shift.ValidateSchedule();

        Assert.Throws<InvalidOperationException>(
            () => shift.AddPeriod(new TimetablePeriod(
                shift.Id,
                3,
                new TimeOnly(8, 30),
                new TimeOnly(9, 15))));
    }

    [Fact]
    public void TimetableShift_ShouldRejectBreakOverlappingActivePeriod()
    {
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "صبح",
            null,
            null,
            1);
        shift.AddPeriod(new TimetablePeriod(
            shift.Id,
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 45)));

        Assert.Throws<InvalidOperationException>(
            () => shift.AddBreak(new TimetableBreak(
                shift.Id,
                "وقفه",
                new TimeOnly(8, 30),
                new TimeOnly(9, 0),
                1)));
    }

    [Fact]
    public void TimetableShift_ShouldRejectDuplicatePeriodNumbers()
    {
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "صبح",
            null,
            null,
            1);
        shift.AddPeriod(new TimetablePeriod(
            shift.Id,
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 45)));

        Assert.Throws<InvalidOperationException>(
            () => shift.AddPeriod(new TimetablePeriod(
                shift.Id,
                1,
                new TimeOnly(8, 45),
                new TimeOnly(9, 30))));
    }

    [Fact]
    public void TimetableShift_ShouldKeepPeriodUnchangedWhenScheduleUpdateConflicts()
    {
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "صبح",
            null,
            null,
            1);
        shift.AddPeriod(new TimetablePeriod(
            shift.Id,
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 45)));
        var second = new TimetablePeriod(
            shift.Id,
            2,
            new TimeOnly(8, 45),
            new TimeOnly(9, 30));
        shift.AddPeriod(second);

        Assert.Throws<InvalidOperationException>(
            () => shift.UpdatePeriod(
                second.Id,
                2,
                new TimeOnly(8, 30),
                new TimeOnly(9, 15)));

        Assert.Equal(new TimeOnly(8, 45), shift.Periods[1].StartTime);
        Assert.Equal(new TimeOnly(9, 30), shift.Periods[1].EndTime);
    }

    [Fact]
    public void TimetableShift_ShouldRejectBreakUpdateOverlappingLesson()
    {
        var shift = new TimetableShift(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "صبح",
            null,
            null,
            1);
        shift.AddPeriod(new TimetablePeriod(
            shift.Id,
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 45)));
        var breakTime = new TimetableBreak(
            shift.Id,
            "وقفه",
            new TimeOnly(8, 45),
            new TimeOnly(9, 0),
            1);
        shift.AddBreak(breakTime);

        Assert.Throws<InvalidOperationException>(
            () => shift.UpdateBreak(
                breakTime.Id,
                "وقفه جدید",
                new TimeOnly(8, 30),
                new TimeOnly(9, 0),
                1));

        Assert.Equal(new TimeOnly(8, 45), shift.Breaks[0].StartTime);
    }

    [Fact]
    public void TimetableEntryDraft_ShouldRequireExactlyOneValidSource()
    {
        var fixture = CreateFixture(gradeNumber: 1);

        Assert.Throws<ArgumentException>(
            () => CreateDraft(
                fixture,
                TimetableSchoolDay.Day1,
                1,
                teacherAssignmentId: Guid.NewGuid()));
    }

    [Fact]
    public void ClassSectionShiftAssignment_ShouldRequireSchoolAndActiveYearForChanges()
    {
        Assert.Throws<ArgumentException>(
            () => new ClassSectionShiftAssignment(
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()));

        var assignment = new ClassSectionShiftAssignment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(
            () => assignment.ChangeShift(
                Guid.NewGuid(),
                AcademicYearStatus.Closed));
        Assert.Throws<InvalidOperationException>(
            () => assignment.ChangeShift(
                Guid.NewGuid(),
                AcademicYearStatus.Superseded));
    }

    [Fact]
    public void ClassSupervisorAssignment_ShouldRequireSchoolAndTeacherAssignment()
    {
        Assert.Throws<ArgumentException>(
            () => new ClassSupervisorAssignment(
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()));
        Assert.Throws<ArgumentException>(
            () => new ClassSupervisorAssignment(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.Empty));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(37)]
    public void TimetableSnapshotTeacherCapacity_ShouldRejectOutOfRange(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new TimetableSnapshotTeacherCapacity(
                Guid.NewGuid(),
                "T-01",
                "استاد",
                capacity));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(36)]
    public void TimetableSnapshotTeacherCapacity_ShouldAcceptValidValues(int capacity)
    {
        var fact = new TimetableSnapshotTeacherCapacity(
            Guid.NewGuid(),
            "T-01",
            "استاد",
            capacity);

        Assert.Equal(capacity, fact.WeeklyTeachingHours);
    }

    [Fact]
    public void TimetableSnapshot_ShouldContainOnlyImmutableSources()
    {
        var fixture = CreateFixture();
        var snapshot = fixture.Snapshot;

        Assert.Equal(fixture.SettingsId, snapshot.TimetableSettingsId);
        Assert.Equal(fixture.SectionId, Assert.Single(snapshot.Sections).ClassSectionId);
        Assert.DoesNotContain(
            typeof(TimetableSnapshot).GetProperties(),
            property => property.Name == "Entries");
        Assert.DoesNotContain(
            typeof(TimetableSnapshot).Assembly.GetTypes(),
            type => type.Name == "TimetableSnapshotEntry");
        Assert.StartsWith("v1:sha256:", snapshot.SourceFingerprint);
        Assert.Equal(
            snapshot.SourceFingerprint,
            TimetableSourceFingerprint.Compute(snapshot));
    }

    [Fact]
    public void TimetableInputBuilder_ShouldRejectSectionWithoutCurriculumPlan()
    {
        var fixture = CreateFixture(includeCurriculumPlan: false);

        var result = new TimetableInputBuilder().Build(fixture.Snapshot);
        var readiness = new TimetableReadinessValidator().Validate(
            fixture.Snapshot,
            AcademicYearStatus.Active);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error =>
            error.Code == TimetableInputBuildErrorCode.InvalidSnapshot &&
            error.Message.Contains("نصاب درسی مشخص ندارد"));
        Assert.Contains(readiness.Issues, issue =>
            issue.Code == TimetableReadinessIssueCode.MissingCurriculumPlan);
    }

    [Fact]
    public void TimetableSnapshot_ShouldDefensivelyCopySourceCollections()
    {
        var fixture = CreateFixture();
        var sourceShifts = fixture.Snapshot.Shifts.ToList();
        var copied = CopySnapshot(
            fixture.Snapshot,
            shifts: sourceShifts);
        sourceShifts.Clear();

        Assert.Single(copied.Shifts);
        Assert.Throws<NotSupportedException>(
            () => ((IList<TimetableSnapshotShift>)copied.Shifts).Clear());
    }

    [Fact]
    public void TimetableSourceFingerprint_ShouldBeCanonicalAndExcludeCaptureMetadata()
    {
        var fixture = CreateFixture(includeUnusedCapacity: true);
        var snapshot = fixture.Snapshot;
        var reordered = CopySnapshot(
            snapshot,
            capacities: snapshot.TeacherCapacities.Reverse().ToArray(),
            capturedAtUtc: snapshot.CapturedAtUtc.AddDays(3));

        Assert.Equal(snapshot.SourceFingerprint, reordered.SourceFingerprint);

        var changedCapacities = snapshot.TeacherCapacities
            .Select(capacity => capacity.TeacherId == fixture.TeacherId
                ? new TimetableSnapshotTeacherCapacity(
                    capacity.TeacherId,
                    capacity.TeacherNumber,
                    capacity.TeacherName,
                    capacity.WeeklyTeachingHours - 1)
                : capacity)
            .ToArray();
        var changed = CopySnapshot(snapshot, capacities: changedCapacities);

        Assert.NotEqual(snapshot.SourceFingerprint, changed.SourceFingerprint);

        var changedSectionName = CopySnapshot(
            snapshot,
            sections: snapshot.Sections.Select(item => item.ClassSectionId == fixture.SectionId
                ? new TimetableSnapshotSection(
                    item.SchoolId, item.AcademicYearId, item.ClassSectionId,
                    item.GradeNumber, item.SectionName + " تغییر",
                    item.CurriculumPlanId, item.CurriculumPlanName,
                    item.CurriculumPlanVersionNumber)
                : item).ToArray());
        Assert.NotEqual(snapshot.SourceFingerprint, changedSectionName.SourceFingerprint);

        var changedPlanName = CopySnapshot(
            snapshot,
            sections: snapshot.Sections.Select(item => item.ClassSectionId == fixture.SectionId
                ? new TimetableSnapshotSection(
                    item.SchoolId, item.AcademicYearId, item.ClassSectionId,
                    item.GradeNumber, item.SectionName,
                    item.CurriculumPlanId, item.CurriculumPlanName + " تغییر",
                    item.CurriculumPlanVersionNumber)
                : item).ToArray());
        Assert.NotEqual(snapshot.SourceFingerprint, changedPlanName.SourceFingerprint);

        var changedPlanVersion = CopySnapshot(
            snapshot,
            sections: snapshot.Sections.Select(item => item.ClassSectionId == fixture.SectionId
                ? new TimetableSnapshotSection(
                    item.SchoolId, item.AcademicYearId, item.ClassSectionId,
                    item.GradeNumber, item.SectionName,
                    item.CurriculumPlanId, item.CurriculumPlanName,
                    item.CurriculumPlanVersionNumber + 1)
                : item).ToArray());
        Assert.NotEqual(snapshot.SourceFingerprint, changedPlanVersion.SourceFingerprint);

        var changedCapacityStatus = CopySnapshot(
            snapshot,
            capacities: snapshot.TeacherCapacities.Select(capacity => capacity.TeacherId == fixture.TeacherId
                ? new TimetableSnapshotTeacherCapacity(
                    capacity.TeacherId, capacity.TeacherNumber,
                    capacity.TeacherName, capacity.WeeklyTeachingHours,
                    !capacity.IsActive)
                : capacity).ToArray());
        Assert.NotEqual(snapshot.SourceFingerprint, changedCapacityStatus.SourceFingerprint);
    }

    [Fact]
    public void TimetableSourceFingerprint_ShouldRequireVersionedLowercaseSha256()
    {
        var fingerprint = CreateFixture().Snapshot.SourceFingerprint;

        Assert.True(TimetableSourceFingerprint.IsValid(fingerprint));
        Assert.False(TimetableSourceFingerprint.IsValid(
            fingerprint.ToUpperInvariant()));
        Assert.False(TimetableSourceFingerprint.IsValid("v1:sha256:abc"));
    }

    [Fact]
    public void TimetableSourceFingerprint_ShouldUsePinnedCanonicalUnicodeNormalization()
    {
        var fixture = CreateFixture();
        var sourceShift = fixture.Snapshot.Shifts[0];
        var sectionShift = fixture.Snapshot.SectionShifts[0];
        var composedShift = new TimetableSnapshotShift(
            sourceShift.TimetableSettingsId,
            sourceShift.SchoolId,
            sourceShift.TimetableShiftId,
            "Café",
            sourceShift.SortOrder,
            sourceShift.StartTime,
            sourceShift.EndTime,
            sourceShift.Periods,
            sourceShift.IsActive);
        var composedSectionShift = new TimetableSnapshotClassSectionShift(
            sectionShift.ClassSectionShiftAssignmentId,
            sectionShift.SchoolId,
            sectionShift.AcademicYearId,
            sectionShift.ClassSectionId,
            sectionShift.TimetableShiftId,
            "Café",
            sectionShift.GradeNumber,
            sectionShift.IsActive);
        var composedSnapshot = CopySnapshot(
            fixture.Snapshot,
            shifts: [composedShift],
            sectionShifts: [composedSectionShift]);
        var decomposedShift = new TimetableSnapshotShift(
            sourceShift.TimetableSettingsId,
            sourceShift.SchoolId,
            sourceShift.TimetableShiftId,
            "Cafe\u0301",
            sourceShift.SortOrder,
            sourceShift.StartTime,
            sourceShift.EndTime,
            sourceShift.Periods,
            sourceShift.IsActive);
        var decomposedSectionShift = new TimetableSnapshotClassSectionShift(
            sectionShift.ClassSectionShiftAssignmentId,
            sectionShift.SchoolId,
            sectionShift.AcademicYearId,
            sectionShift.ClassSectionId,
            sectionShift.TimetableShiftId,
            "Cafe\u0301",
            sectionShift.GradeNumber,
            sectionShift.IsActive);
        var decomposedSnapshot = CopySnapshot(
            fixture.Snapshot,
            shifts: [decomposedShift],
            sectionShifts: [decomposedSectionShift]);

        Assert.Equal(
            composedSnapshot.SourceFingerprint,
            decomposedSnapshot.SourceFingerprint);
    }

    [Fact]
    public void TimetableApproval_ShouldRemainBoundToPriorSnapshotAndFingerprint()
    {
        var fixture = CreateFixture();
        var approval = new TimetableApproval(
            fixture.Snapshot.SnapshotId,
            fixture.Snapshot.SourceFingerprint,
            Guid.NewGuid(),
            DateTime.UtcNow,
            "تأیید");
        var changedSnapshot = CopySnapshot(fixture.Snapshot, breaks:
        [
            new TimetableSnapshotBreak(
                Guid.NewGuid(),
                fixture.ShiftId,
                "وقفه",
                new TimeOnly(13, 0),
                new TimeOnly(13, 30),
                null,
                isActive: false)
        ]);

        Assert.Throws<ArgumentException>(
            () => new TimetableSourceDriftAuditEvent(
                Guid.NewGuid(),
                TimetableVersionStatus.Approved,
                fixture.Snapshot.SnapshotId,
                changedSnapshot.SourceFingerprint,
                fixture.Snapshot.SourceFingerprint,
                "تغییر منابع",
                Guid.NewGuid(),
                DateTime.UtcNow,
                approval));
    }

    [Fact]
    public void TimetableSnapshotValidator_ShouldRequireShiftAssignmentForEverySection()
    {
        var fixture = CreateFixture();
        var snapshot = CopySnapshot(fixture.Snapshot, sectionShifts: []);

        var result = new TimetableSnapshotValidator().Validate(snapshot);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("تخصیص شیفت فعال", StringComparison.Ordinal));
    }

    [Fact]
    public void TimetableReadinessValidator_ShouldReportSectionWithoutShift()
    {
        var fixture = CreateFixture();
        var snapshot = CopySnapshot(fixture.Snapshot, sectionShifts: []);

        var report = new TimetableReadinessValidator().Validate(
            snapshot,
            AcademicYearStatus.Active);

        Assert.Contains(report.Issues, issue =>
            issue.Code == TimetableReadinessIssueCode.MissingShiftAssignment &&
            issue.ClassSectionId == fixture.SectionId);
    }

    [Fact]
    public void TimetableSnapshotValidator_ShouldRejectAssignmentFromAnotherSchool()
    {
        var fixture = CreateFixture();
        var assignment = Assert.Single(fixture.Snapshot.TeacherAssignments);
        var foreignSchoolAssignment = new TimetableSnapshotTeacherAssignment(
            assignment.TeacherAssignmentId,
            Guid.NewGuid(),
            assignment.AcademicYearId,
            assignment.ClassSectionId,
            assignment.GradeSubjectId,
            assignment.SubjectId,
            assignment.TeacherId,
            assignment.TeacherNumber,
            assignment.TeacherName,
            assignment.IsActive);
        var snapshot = CopySnapshot(
            fixture.Snapshot,
            teacherAssignments: [foreignSchoolAssignment]);

        var result = new TimetableSnapshotValidator().Validate(snapshot);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("مکتب دیگری", StringComparison.Ordinal));
    }

    [Fact]
    public void TimetableSnapshotValidator_ShouldAcceptValidSourceGraph()
    {
        var fixture = CreateFixture();

        var result = new TimetableSnapshotValidator().Validate(
            fixture.Snapshot,
            fixture.SettingsId);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Theory]
    [InlineData(1, 4, 24)]
    [InlineData(2, 4, 24)]
    [InlineData(3, 4, 24)]
    [InlineData(4, 5, 30)]
    [InlineData(5, 5, 30)]
    [InlineData(6, 5, 30)]
    [InlineData(7, 6, 36)]
    [InlineData(8, 6, 36)]
    [InlineData(9, 6, 36)]
    [InlineData(10, 6, 36)]
    [InlineData(11, 6, 36)]
    [InlineData(12, 6, 36)]
    public void TimetableInputBuilder_ShouldBuildValidatedGradeInput(
        int gradeNumber,
        int sessionsPerDay,
        int sessionsPerWeek)
    {
        var fixture = CreateFixture(gradeNumber);

        var result = new TimetableInputBuilder().Build(fixture.Snapshot);

        Assert.True(
            result.IsSuccess,
            string.Join(Environment.NewLine, result.Errors.Select(error =>
                $"{error.Code}: {error.Message}")));
        var input = Assert.IsType<TimetableInput>(result.Input);
        var section = Assert.Single(input.Sections);
        var assignment = Assert.Single(input.TeachingAssignments);
        var teacher = Assert.Single(input.Teachers);

        Assert.Equal(fixture.Snapshot.SourceFingerprint, input.SourceFingerprint);
        Assert.Equal(6, input.SchoolDayCount);
        Assert.Equal(45, input.PeriodDurationMinutes);
        Assert.Equal(sessionsPerDay, section.SessionsPerDay);
        Assert.Equal(sessionsPerWeek, section.SessionsPerWeek);
        Assert.Equal(sessionsPerWeek, assignment.WeeklySessions);
        Assert.Equal(sessionsPerWeek, teacher.AssignedWeeklySessions);
        Assert.Equal(36, teacher.WeeklyCapacity);
        Assert.Equal(36 - sessionsPerWeek, teacher.RemainingWeeklyCapacity);
        Assert.Equal(
            ShiftNameCanonicalizerV1.Normalize(section.ShiftName),
            section.NormalizedShiftName);

        var firstPeriods = input.SupervisorFirstPeriods;
        Assert.Equal(6, firstPeriods.Count);
        Assert.Equal(
            Enum.GetValues<TimetableSchoolDay>(),
            firstPeriods.Select(period => period.SchoolDay));
        Assert.All(firstPeriods, period =>
        {
            Assert.Equal(1, period.PeriodNumber);
            Assert.Equal(fixture.TeacherId, period.TeacherId);
        });

        if (gradeNumber <= 3)
        {
            Assert.Equal(
                TimetableEntrySourceKind.PrimaryClassroomAssignment,
                assignment.SourceKind);
            Assert.Equal(fixture.PrimaryGroupId,
                assignment.PrimaryClassroomAssignmentGroupId);
            Assert.All(firstPeriods, period =>
            {
                Assert.Equal(
                    TimetableEntrySourceKind.PrimaryClassroomAssignment,
                    period.SourceKind);
                Assert.Equal(
                    fixture.PrimaryGroupId,
                    period.PrimaryClassroomAssignmentGroupId);
                Assert.Null(period.GradeSubjectId);
            });
        }
        else
        {
            Assert.Equal(
                TimetableEntrySourceKind.TeacherAssignment,
                assignment.SourceKind);
            Assert.Equal(fixture.TeacherAssignmentId,
                assignment.TeacherAssignmentId);
            Assert.All(firstPeriods, period =>
            {
                Assert.Equal(
                    TimetableEntrySourceKind.TeacherAssignment,
                    period.SourceKind);
                Assert.Equal(
                    fixture.TeacherAssignmentId,
                    period.TeacherAssignmentId);
                Assert.Equal(fixture.GradeSubjectId, period.GradeSubjectId);
            });
        }
    }

    [Fact]
    public void TimetableInputBuilder_ShouldReturnDeterministicImmutableInput()
    {
        var fixture = CreateFixture(gradeNumber: 7);
        var originalFingerprint = fixture.Snapshot.SourceFingerprint;
        var builder = new TimetableInputBuilder();

        var first = Assert.IsType<TimetableInput>(
            builder.Build(fixture.Snapshot).Input);
        var second = Assert.IsType<TimetableInput>(
            builder.Build(fixture.Snapshot).Input);

        Assert.Equal(first.Sections, second.Sections);
        Assert.Equal(first.Shifts, second.Shifts);
        Assert.Equal(first.Periods, second.Periods);
        Assert.Equal(first.TeachingAssignments, second.TeachingAssignments);
        Assert.Equal(first.Teachers, second.Teachers);
        Assert.Equal(
            first.SupervisorFirstPeriods,
            second.SupervisorFirstPeriods);
        Assert.Throws<NotSupportedException>(
            () => ((IList<TimetableInputSection>)first.Sections).Clear());
        Assert.Throws<NotSupportedException>(
            () => ((IList<TimetableInputTeachingAssignment>)
                first.TeachingAssignments).Clear());
        Assert.Equal(originalFingerprint, fixture.Snapshot.SourceFingerprint);
        Assert.Single(fixture.Snapshot.TeacherAssignments);
        Assert.Single(fixture.Snapshot.Sections);
    }

    [Fact]
    public void TimetableInputBuilder_ShouldUseCanonicalShiftName()
    {
        var fixture = CreateFixture(gradeNumber: 7);
        var sourceShift = Assert.Single(fixture.Snapshot.Shifts);
        var sourceSectionShift = Assert.Single(fixture.Snapshot.SectionShifts);
        var shift = new TimetableSnapshotShift(
            sourceShift.TimetableSettingsId,
            sourceShift.SchoolId,
            sourceShift.TimetableShiftId,
            "Morning",
            sourceShift.SortOrder,
            sourceShift.StartTime,
            sourceShift.EndTime,
            sourceShift.Periods,
            sourceShift.IsActive);
        var sectionShift = new TimetableSnapshotClassSectionShift(
            sourceSectionShift.ClassSectionShiftAssignmentId,
            sourceSectionShift.SchoolId,
            sourceSectionShift.AcademicYearId,
            sourceSectionShift.ClassSectionId,
            sourceSectionShift.TimetableShiftId,
            "Morning",
            sourceSectionShift.GradeNumber,
            sourceSectionShift.IsActive);
        var snapshot = CopySnapshot(
            fixture.Snapshot,
            shifts: [shift],
            sectionShifts: [sectionShift]);

        var result = new TimetableInputBuilder().Build(snapshot);

        Assert.True(
            result.IsSuccess,
            string.Join(Environment.NewLine, result.Errors.Select(error =>
                $"{error.Code}: {error.Message}")));
        var sectionInput = Assert.Single(
            Assert.IsType<TimetableInput>(result.Input).Sections);
        Assert.Equal("Morning", sectionInput.ShiftName);
        Assert.Equal(
            ShiftNameCanonicalizerV1.Normalize("Morning"),
            sectionInput.NormalizedShiftName);
        Assert.Equal("morning", sectionInput.NormalizedShiftName);
    }

    [Fact]
    public void TimetableInputBuilder_ShouldRejectMissingAndDuplicateAssignments()
    {
        var fixture = CreateFixture(gradeNumber: 7);
        var missingAssignmentSnapshot = CopySnapshot(
            fixture.Snapshot,
            teacherAssignments: []);

        var missingResult = new TimetableInputBuilder().Build(
            missingAssignmentSnapshot);

        Assert.False(missingResult.IsSuccess);
        Assert.Null(missingResult.Input);
        Assert.Contains(missingResult.Errors, error =>
            error.Code ==
            TimetableInputBuildErrorCode.MissingTeacherAssignment);

        var sourceAssignment = Assert.Single(fixture.Snapshot.TeacherAssignments);
        var duplicateAssignment = new TimetableSnapshotTeacherAssignment(
            Guid.NewGuid(),
            sourceAssignment.SchoolId,
            sourceAssignment.AcademicYearId,
            sourceAssignment.ClassSectionId,
            sourceAssignment.GradeSubjectId,
            sourceAssignment.SubjectId,
            sourceAssignment.TeacherId,
            sourceAssignment.TeacherNumber,
            sourceAssignment.TeacherName,
            isActive: true);
        var duplicateAssignmentSnapshot = CopySnapshot(
            fixture.Snapshot,
            teacherAssignments:
                [sourceAssignment, duplicateAssignment]);

        var duplicateResult = new TimetableInputBuilder().Build(
            duplicateAssignmentSnapshot);

        Assert.False(duplicateResult.IsSuccess);
        Assert.Contains(duplicateResult.Errors, error =>
            error.Code ==
            TimetableInputBuildErrorCode.DuplicateTeacherAssignment);
    }

    [Fact]
    public void TimetableSnapshotSupervisor_ShouldSupportBothSourceKinds()
    {
        var schoolId = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();
        var primaryGroupId = Guid.NewGuid();
        var teacherAssignmentId = Guid.NewGuid();
        var classSupervisorAssignmentId = Guid.NewGuid();

        var primarySupervisor = new TimetableSnapshotSupervisor(
            null,
            schoolId,
            yearId,
            sectionId,
            teacherId,
            TimetableEntrySourceKind.PrimaryClassroomAssignment,
            primaryGroupId,
            null,
            "استاد ابتدایی",
            true);

        Assert.Null(primarySupervisor.ClassSupervisorAssignmentId);
        Assert.Equal(primaryGroupId,
            primarySupervisor.PrimaryClassroomAssignmentGroupId);
        Assert.Null(primarySupervisor.TeacherAssignmentId);

        var secondarySupervisor = new TimetableSnapshotSupervisor(
            classSupervisorAssignmentId,
            schoolId,
            yearId,
            sectionId,
            teacherId,
            TimetableEntrySourceKind.TeacherAssignment,
            null,
            teacherAssignmentId,
            "استاد مضمون",
            true);

        Assert.Equal(classSupervisorAssignmentId,
            secondarySupervisor.ClassSupervisorAssignmentId);
        Assert.Null(secondarySupervisor.PrimaryClassroomAssignmentGroupId);
        Assert.Equal(teacherAssignmentId,
            secondarySupervisor.TeacherAssignmentId);

        Assert.Throws<ArgumentException>(() =>
            new TimetableSnapshotSupervisor(
                classSupervisorAssignmentId,
                schoolId,
                yearId,
                sectionId,
                teacherId,
                TimetableEntrySourceKind.PrimaryClassroomAssignment,
                primaryGroupId,
                null,
                "استاد ابتدایی",
                true));

        Assert.Throws<ArgumentException>(() =>
            new TimetableSnapshotSupervisor(
                null,
                schoolId,
                yearId,
                sectionId,
                teacherId,
                TimetableEntrySourceKind.TeacherAssignment,
                null,
                teacherAssignmentId,
                "استاد مضمون",
                true));

        Assert.Throws<ArgumentException>(() =>
            new TimetableSnapshotSupervisor(
                null,
                schoolId,
                yearId,
                sectionId,
                teacherId,
                TimetableEntrySourceKind.PrimaryClassroomAssignment,
                null,
                null,
                "استاد ابتدایی",
                true));
    }

    [Fact]
    public void TimetableInputBuilder_ShouldRejectInvalidOrMultipleSupervisors()
    {
        var fixture = CreateFixture(gradeNumber: 7);
        var missingSupervisorSnapshot = CopySnapshot(
            fixture.Snapshot,
            supervisors: []);

        var missingResult = new TimetableInputBuilder().Build(
            missingSupervisorSnapshot);

        Assert.False(missingResult.IsSuccess);
        Assert.Contains(missingResult.Errors, error =>
            error.Code == TimetableInputBuildErrorCode.InvalidSupervisor);

        var supervisor = Assert.Single(fixture.Snapshot.Supervisors);
        var duplicateSupervisor = new TimetableSnapshotSupervisor(
            Guid.NewGuid(),
            supervisor.SchoolId,
            supervisor.AcademicYearId,
            supervisor.ClassSectionId,
            supervisor.TeacherId,
            supervisor.SourceKind,
            supervisor.PrimaryClassroomAssignmentGroupId,
            supervisor.TeacherAssignmentId,
            supervisor.TeacherName,
            isActive: true);
        var multipleSupervisorsSnapshot = CopySnapshot(
            fixture.Snapshot,
            supervisors: [supervisor, duplicateSupervisor]);

        var multipleResult = new TimetableInputBuilder().Build(
            multipleSupervisorsSnapshot);

        Assert.False(multipleResult.IsSuccess);
        Assert.Contains(multipleResult.Errors, error =>
            error.Code == TimetableInputBuildErrorCode.InvalidSupervisor);
    }

    [Fact]
    public void TimetableInputBuilder_ShouldRequireOnePrimaryClassroomAssignment()
    {
        var fixture = CreateFixture(gradeNumber: 1);
        var missingAssignmentSnapshot = CopySnapshot(
            fixture.Snapshot,
            primaryAssignments: []);

        var missingResult = new TimetableInputBuilder().Build(
            missingAssignmentSnapshot);

        Assert.False(missingResult.IsSuccess);
        Assert.Contains(missingResult.Errors, error =>
            error.Code ==
            TimetableInputBuildErrorCode.MissingPrimaryAssignment);

        var primaryAssignment = Assert.Single(
            fixture.Snapshot.PrimaryAssignments);
        var duplicateAssignment = new TimetableSnapshotPrimaryAssignment(
            Guid.NewGuid(),
            primaryAssignment.SchoolId,
            primaryAssignment.AcademicYearId,
            primaryAssignment.ClassSectionId,
            primaryAssignment.TeacherId,
            primaryAssignment.TeacherNumber,
            primaryAssignment.TeacherName,
            isActive: true);
        var multipleAssignmentsSnapshot = CopySnapshot(
            fixture.Snapshot,
            primaryAssignments:
                [primaryAssignment, duplicateAssignment]);

        var multipleResult = new TimetableInputBuilder().Build(
            multipleAssignmentsSnapshot);

        Assert.False(multipleResult.IsSuccess);
        Assert.Contains(multipleResult.Errors, error =>
            error.Code ==
            TimetableInputBuildErrorCode.InvalidPrimaryAssignment);
    }

    [Fact]
    public void TimetableInputBuilder_ShouldRejectImpossibleCapacityAndCurriculum()
    {
        var overCapacityFixture = CreateFixture(
            gradeNumber: 7,
            teacherCapacity: 35);

        var capacityResult = new TimetableInputBuilder().Build(
            overCapacityFixture.Snapshot);

        Assert.False(capacityResult.IsSuccess);
        Assert.Contains(capacityResult.Errors, error =>
            error.Code == TimetableInputBuildErrorCode.TeacherCapacityExceeded);

        var fixture = CreateFixture(gradeNumber: 7);
        var sourceSubject = Assert.Single(fixture.Snapshot.CurriculumSubjects);
        var insufficientCurriculum = new TimetableSnapshotGradeSubject(
            sourceSubject.CurriculumPlanId,
            sourceSubject.GradeSubjectId,
            sourceSubject.SubjectId,
            sourceSubject.SubjectCode,
            sourceSubject.SubjectName,
            sourceSubject.GradeNumber,
            sourceSubject.WeeklyHours - 1,
            isActive: true);
        var invalidCurriculumSnapshot = CopySnapshot(
            fixture.Snapshot,
            curriculumSubjects: [insufficientCurriculum]);

        var curriculumResult = new TimetableInputBuilder().Build(
            invalidCurriculumSnapshot);

        Assert.False(curriculumResult.IsSuccess);
        Assert.Contains(curriculumResult.Errors, error =>
            error.Code ==
            TimetableInputBuildErrorCode.CurriculumSessionCountMismatch);
    }

    [Fact]
    public void TimetableInputBuilder_ShouldShareTeacherCapacityAcrossShifts()
    {
        var fixture = CreateFixture(gradeNumber: 7);
        var source = fixture.Snapshot;
        var sourceShift = Assert.Single(source.Shifts);
        var sourceSection = Assert.Single(source.Sections);
        var sourceSectionShift = Assert.Single(source.SectionShifts);
        var sourceAssignment = Assert.Single(source.TeacherAssignments);
        var sourceSupervisor = Assert.Single(source.Supervisors);
        var secondShiftId = Guid.NewGuid();
        var secondSectionId = Guid.NewGuid();
        var secondAssignmentId = Guid.NewGuid();
        var secondPeriods = sourceShift.Periods
            .Select(period => new TimetableSnapshotPeriod(
                Guid.NewGuid(),
                secondShiftId,
                period.PeriodNumber,
                period.StartTime,
                period.EndTime,
                period.IsActive))
            .ToArray();
        var secondShift = new TimetableSnapshotShift(
            sourceShift.TimetableSettingsId,
            sourceShift.SchoolId,
            secondShiftId,
            "عصر",
            2,
            sourceShift.StartTime,
            sourceShift.EndTime,
            secondPeriods,
            isActive: true);
        var secondSectionShift = new TimetableSnapshotClassSectionShift(
            Guid.NewGuid(),
            source.SchoolId,
            source.AcademicYearId,
            secondSectionId,
            secondShiftId,
            "عصر",
            7,
            isActive: true);
        var secondAssignment = new TimetableSnapshotTeacherAssignment(
            secondAssignmentId,
            source.SchoolId,
            source.AcademicYearId,
            secondSectionId,
            sourceAssignment.GradeSubjectId,
            sourceAssignment.SubjectId,
            sourceAssignment.TeacherId,
            sourceAssignment.TeacherNumber,
            sourceAssignment.TeacherName,
            isActive: true);
        var secondSupervisor = new TimetableSnapshotSupervisor(
            Guid.NewGuid(),
            source.SchoolId,
            source.AcademicYearId,
            secondSectionId,
            secondAssignment.TeacherId,
            TimetableEntrySourceKind.TeacherAssignment,
            null,
            secondAssignmentId,
            sourceSupervisor.TeacherName,
            isActive: true);
        var snapshot = new TimetableSnapshot(
            Guid.NewGuid(),
            source.TimetableVersionId,
            source.SchoolId,
            source.AcademicYearId,
            source.Settings,
            [sourceShift, secondShift],
            source.Breaks,
            source.CurriculumSubjects,
            source.TeacherCapacities,
            [sourceAssignment, secondAssignment],
            source.PrimaryAssignments,
            [sourceSupervisor, secondSupervisor],
            [
                sourceSection,
                new TimetableSnapshotSection(
                    source.SchoolId,
                    source.AcademicYearId,
                    secondSectionId,
                    sourceSection.GradeNumber,
                    sourceSection.SectionName,
                    sourceSection.CurriculumPlanId,
                    sourceSection.CurriculumPlanName,
                    sourceSection.CurriculumPlanVersionNumber)
            ],
            [
                sourceSectionShift,
                secondSectionShift
            ]);

        var result = new TimetableInputBuilder().Build(snapshot);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error =>
            error.Code == TimetableInputBuildErrorCode.TeacherCapacityExceeded &&
            error.TeacherId == fixture.TeacherId &&
            error.Message.Contains("72", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1, 24)]
    [InlineData(4, 30)]
    [InlineData(7, 36)]
    public void TimetableSolutionValidator_ShouldAcceptExactSixDayTotals(
        int gradeNumber,
        int expectedSessions)
    {
        var fixture = CreateFixture(gradeNumber);
        Assert.Equal(expectedSessions, fixture.Drafts.Count);

        var version = CreateVersion(fixture);
        AddDrafts(version, fixture);
        var result = new TimetableSolutionValidator().ValidateEntries(
            fixture.Snapshot,
            version.Entries,
            version.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void TimetableSolutionValidator_ShouldRejectMissingDayOrSession()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture);
        AddDrafts(version, fixture);
        version.RemoveEditableEntry(
            version.Entries[^1].Id,
            AcademicYearStatus.Active);

        var result = new TimetableSolutionValidator().ValidateEntries(
            fixture.Snapshot,
            version.Entries,
            version.Id);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("روزانه", StringComparison.Ordinal) ||
            error.Contains("هفتگی", StringComparison.Ordinal));
    }

    [Fact]
    public void TimetableSolutionValidator_ShouldEnforceSharedTeacherCapacity()
    {
        var fixture = CreateFixture(gradeNumber: 7, teacherCapacity: 35);
        var version = CreateVersion(fixture);
        AddDrafts(version, fixture);

        var result = new TimetableSolutionValidator().ValidateEntries(
            fixture.Snapshot,
            version.Entries,
            version.Id);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("ظرفیت مشترک", StringComparison.Ordinal));
    }

    [Fact]
    public void TimetableSolutionValidator_ShouldRejectTeacherOverlapAcrossSlots()
    {
        var fixture = CreateFixture(gradeNumber: 1);
        var conflictedDrafts = fixture.Drafts.ToList();
        var first = fixture.Drafts[0];
        var secondPeriod = fixture.Snapshot.Shifts[0].Periods[1];
        conflictedDrafts.Add(new TimetableEntryDraft(
            first.ClassSectionId,
            first.ClassSectionShiftAssignmentId,
            first.TimetableShiftId,
            secondPeriod.TimetablePeriodId,
            first.GradeSubjectId,
            first.SubjectId,
            first.TeacherId,
            first.SchoolDay,
            first.SourceKind,
            first.TeacherAssignmentId,
            first.PrimaryClassroomAssignmentGroupId,
            secondPeriod.PeriodNumber,
            new TimeOnly(8, 30),
            new TimeOnly(9, 15),
            first.ShiftName,
            first.SubjectName,
            first.TeacherName,
            false));
        var proposal = new TimetableProposal(
            Guid.NewGuid(),
            fixture.Snapshot.SourceFingerprint,
            conflictedDrafts);

        var result = new TimetableSolutionValidator().ValidateProposal(
            fixture.Snapshot,
            proposal);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.Contains("استاد", StringComparison.Ordinal) &&
            error.Contains("هم‌پوشانی", StringComparison.Ordinal));
    }

    [Fact]
    public void TimetableVersion_ShouldOwnAndEditEntriesOnlyInDraftOrGenerated()
    {
        var fixture = CreateFixture(gradeNumber: 1);
        var version = CreateVersion(fixture);
        var entryId = version.AddEditableEntry(
            fixture.Drafts[0],
            AcademicYearStatus.Active);
        var entry = Assert.Single(version.Entries);

        Assert.Equal(version.Id, entry.TimetableVersionId);
        Assert.Equal(version.SchoolId, entry.SchoolId);
        Assert.Equal(version.AcademicYearId, entry.AcademicYearId);

        version.ReplaceEditableEntry(
            entryId,
            CreateDraft(fixture, TimetableSchoolDay.Day2, 2),
            AcademicYearStatus.Active);
        Assert.NotEqual(entryId, version.Entries[0].Id);

        version.RemoveEditableEntry(
            version.Entries[0].Id,
            AcademicYearStatus.Active);
        Assert.Empty(version.Entries);
    }

    [Fact]
    public void TimetableVersion_ShouldSelectProposalSubmitApproveAndPublish()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture);
        var principalId = Guid.NewGuid();
        var supervisorId = Guid.NewGuid();
        var proposal = CreateProposal(fixture);

        version.SelectGeneratedProposal(
            principalId,
            fixture.Snapshot,
            proposal,
            AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Generated, version.Status);
        Assert.Equal(fixture.Snapshot, version.Snapshot);
        Assert.All(version.Entries, entry =>
            Assert.Equal(version.Id, entry.TimetableVersionId));

        version.SubmitForReview(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Submitted, version.Status);

        version.Approve(
            supervisorId,
            "تصویب شد",
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Approved, version.Status);
        Assert.Equal(fixture.Snapshot.SnapshotId, version.CurrentApproval!.SnapshotId);
        Assert.Equal(
            fixture.Snapshot.SourceFingerprint,
            version.CurrentApproval.SourceFingerprint);
        Assert.Single(version.ApprovalHistory);

        version.Publish(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Published, version.Status);
        Assert.True(version.IsImmutable());

        Assert.Throws<InvalidOperationException>(
            () => version.AddEditableEntry(
                fixture.Drafts[0],
                AcademicYearStatus.Active));
        Assert.Throws<InvalidOperationException>(
            () => version.Rename("نسخه دیگر"));

        var publishedSnapshot = version.Snapshot;
        version.Archive(principalId, AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Archived, version.Status);
        Assert.Same(publishedSnapshot, version.Snapshot);
    }

    [Fact]
    public void TimetableVersion_ShouldRejectSnapshotWithWrongContext()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture, schoolId: Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(
            () => version.SelectGeneratedProposal(
                Guid.NewGuid(),
                fixture.Snapshot,
                CreateProposal(fixture),
                AcademicYearStatus.Active));
    }

    [Fact]
    public void TimetableVersion_ShouldRejectSnapshotWithDifferentSettingsIdentity()
    {
        var fixture = CreateFixture();
        var wrongSettingsSnapshot = CopySnapshot(
            fixture.Snapshot,
            settings: new TimetableSnapshotSettings(Guid.NewGuid(), 6, 45));

        Assert.Throws<InvalidOperationException>(
            () => CreateVersion(fixture).SelectGeneratedProposal(
                Guid.NewGuid(),
                wrongSettingsSnapshot,
                new TimetableProposal(
                    Guid.NewGuid(),
                    wrongSettingsSnapshot.SourceFingerprint,
                    fixture.Drafts),
                AcademicYearStatus.Active));
    }

    [Fact]
    public void TimetableVersion_ShouldRejectClosedOrSupersededAcademicYear()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture);

        Assert.Throws<InvalidOperationException>(
            () => version.SelectGeneratedProposal(
                Guid.NewGuid(),
                fixture.Snapshot,
                CreateProposal(fixture),
                AcademicYearStatus.Closed));
        Assert.Throws<InvalidOperationException>(
            () => version.SubmitForReview(
                Guid.NewGuid(),
                fixture.Snapshot.SourceFingerprint,
                AcademicYearStatus.Superseded));
    }

    [Fact]
    public void TimetableVersion_ShouldReturnStaleSubmittedToDraftAndReapprove()
    {
        var fixture = CreateFixture();
        var changedSnapshot = CopySnapshot(
            fixture.Snapshot,
            breaks:
            [
                new TimetableSnapshotBreak(
                    Guid.NewGuid(),
                    fixture.ShiftId,
                    "وقفه جدید",
                    new TimeOnly(13, 0),
                    new TimeOnly(13, 30),
                    null,
                    isActive: false)
            ]);
        var version = CreateVersion(fixture);
        var principalId = Guid.NewGuid();
        var supervisorId = Guid.NewGuid();

        version.SelectGeneratedProposal(
            principalId,
            fixture.Snapshot,
            CreateProposal(fixture),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);

        Assert.Throws<InvalidOperationException>(
            () => version.Approve(
                supervisorId,
                null,
                changedSnapshot.SourceFingerprint,
                AcademicYearStatus.Active));

        Assert.Equal(TimetableVersionStatus.Draft, version.Status);
        Assert.Same(fixture.Snapshot, version.Snapshot);
        var drift = Assert.Single(version.SourceDriftEvents);
        Assert.Equal(
            TimetableSourceDriftAuditEvent.EventTypeName,
            drift.EventType);
        Assert.Equal(TimetableVersionStatus.Submitted, drift.PriorStatus);
        Assert.Equal(fixture.Snapshot.SnapshotId, drift.PriorSnapshotId);
        Assert.Equal(fixture.Snapshot.SourceFingerprint, drift.PriorSourceFingerprint);
        Assert.Equal(changedSnapshot.SourceFingerprint, drift.CurrentSourceFingerprint);
        Assert.NotEqual(Guid.Empty, drift.ActorId);

        version.ReplaceSourceSnapshotAfterRevalidation(
            changedSnapshot,
            AcademicYearStatus.Active,
            principalId,
            "ثبت مجدد Snapshot پس از اعتبارسنجی منابع.");
        version.SelectGeneratedProposal(
            principalId,
            changedSnapshot,
            new TimetableProposal(
                Guid.NewGuid(),
                changedSnapshot.SourceFingerprint,
                fixture.Drafts),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            changedSnapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Approve(
            supervisorId,
            null,
            changedSnapshot.SourceFingerprint,
            AcademicYearStatus.Active);

        Assert.Equal(TimetableVersionStatus.Approved, version.Status);
        Assert.Equal(changedSnapshot.SnapshotId, version.CurrentApproval!.SnapshotId);
    }

    [Fact]
    public void TimetableVersion_ShouldInvalidateApprovedSnapshotOnFingerprintDrift()
    {
        var fixture = CreateFixture();
        var changedSnapshot = CopySnapshot(
            fixture.Snapshot,
            breaks:
            [
                new TimetableSnapshotBreak(
                    Guid.NewGuid(),
                    fixture.ShiftId,
                    "وقفه جدید",
                    new TimeOnly(13, 0),
                    new TimeOnly(13, 30),
                    null,
                    isActive: false)
            ]);
        var version = CreateVersion(fixture);
        var principalId = Guid.NewGuid();
        var supervisorId = Guid.NewGuid();

        version.SelectGeneratedProposal(
            principalId,
            fixture.Snapshot,
            CreateProposal(fixture),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Approve(
            supervisorId,
            "تصویب اولیه",
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        var previousApproval = version.CurrentApproval;

        Assert.Throws<InvalidOperationException>(
            () => version.Publish(
                principalId,
                changedSnapshot.SourceFingerprint,
                AcademicYearStatus.Active));

        Assert.Equal(TimetableVersionStatus.Draft, version.Status);
        Assert.Null(version.CurrentApproval);
        Assert.Same(previousApproval, Assert.Single(version.ApprovalHistory));
        var drift = Assert.Single(version.SourceDriftEvents);
        Assert.Same(previousApproval, drift.InvalidatedApproval);
        Assert.Equal(TimetableVersionStatus.Approved, drift.PriorStatus);
        Assert.False(string.IsNullOrWhiteSpace(drift.Reason));

        version.ReplaceSourceSnapshotAfterRevalidation(
            changedSnapshot,
            AcademicYearStatus.Active,
            principalId,
            "ثبت مجدد Snapshot پس از اعتبارسنجی منابع.");
        version.SelectGeneratedProposal(
            principalId,
            changedSnapshot,
            new TimetableProposal(
                Guid.NewGuid(),
                changedSnapshot.SourceFingerprint,
                fixture.Drafts),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            changedSnapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Approve(
            supervisorId,
            "تأیید مجدد",
            changedSnapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Publish(
            principalId,
            changedSnapshot.SourceFingerprint,
            AcademicYearStatus.Active);

        Assert.Equal(TimetableVersionStatus.Published, version.Status);
        Assert.Equal(2, version.ApprovalHistory.Count);
    }

    [Fact]
    public void TimetableVersion_ShouldKeepHumanRejectionDistinctFromSourceDrift()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture);
        var principalId = Guid.NewGuid();
        var supervisorId = Guid.NewGuid();

        version.SelectGeneratedProposal(
            principalId,
            fixture.Snapshot,
            CreateProposal(fixture),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Reject(
            supervisorId,
            "نیازمند اصلاح",
            AcademicYearStatus.Active);

        Assert.Equal(TimetableVersionStatus.Rejected, version.Status);
        Assert.Equal("نیازمند اصلاح", version.RejectionReason);
        Assert.Empty(version.SourceDriftEvents);

        version.ReturnRejectedVersionToDraft(
            principalId,
            AcademicYearStatus.Active);
        Assert.Equal(TimetableVersionStatus.Draft, version.Status);
        Assert.Empty(version.SourceDriftEvents);
    }

    [Fact]
    public void TimetableVersion_ShouldNotReplaceSnapshotAfterPublication()
    {
        var fixture = CreateFixture();
        var version = CreateVersion(fixture);
        var principalId = Guid.NewGuid();
        version.SelectGeneratedProposal(
            principalId,
            fixture.Snapshot,
            CreateProposal(fixture),
            AcademicYearStatus.Active);
        version.SubmitForReview(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Approve(
            Guid.NewGuid(),
            null,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);
        version.Publish(
            principalId,
            fixture.Snapshot.SourceFingerprint,
            AcademicYearStatus.Active);

        Assert.Throws<InvalidOperationException>(
            () => version.ReplaceSourceSnapshotAfterRevalidation(
                CopySnapshot(fixture.Snapshot),
                AcademicYearStatus.Active,
                Guid.NewGuid(),
                "آزمایش رد جایگزینی Snapshot نسخه منتشرشده."));
        Assert.Same(fixture.Snapshot, version.Snapshot);
    }

    [Fact]
    public void TimetableReadinessIssue_ShouldRequireUtcAndNonEmptyIdentifiers()
    {
        Assert.Throws<ArgumentException>(
            () => new TimetableReadinessIssue(
                TimetableReadinessIssueCode.MissingShift,
                TimetableReadinessSeverity.Error,
                "شیفت ناموجود",
                "هیچ شیفتی تعریف نشده است.",
                Guid.Empty,
                Guid.NewGuid()));
        Assert.Throws<ArgumentException>(
            () => new TimetableReadinessIssue(
                TimetableReadinessIssueCode.MissingPeriod,
                TimetableReadinessSeverity.Error,
                "دوره ناموجود",
                "دوره تعریف نشده است.",
                Guid.NewGuid(),
                Guid.NewGuid(),
                detectedAtUtc: DateTime.SpecifyKind(
                    DateTime.UtcNow,
                    DateTimeKind.Unspecified)));
    }

    [Fact]
    public void TimetableReadinessReport_ShouldDeriveCountsAndDefensivelyCopyIssues()
    {
        var schoolId = Guid.NewGuid();
        var yearId = Guid.NewGuid();
        var issues = new List<TimetableReadinessIssue>
        {
            new(
                TimetableReadinessIssueCode.MissingShift,
                TimetableReadinessSeverity.Error,
                "شیفت ناموجود",
                "هیچ شیفتی تعریف نشده است.",
                schoolId,
                yearId),
            new(
                TimetableReadinessIssueCode.MissingPeriod,
                TimetableReadinessSeverity.Warning,
                "دوره پیشنهادی",
                "دوره اختیاری موجود نیست.",
                schoolId,
                yearId)
        };

        var report = new TimetableReadinessReport(schoolId, yearId, issues);
        issues.Clear();

        Assert.False(report.IsReady);
        Assert.Equal(1, report.ErrorCount);
        Assert.Equal(1, report.WarningCount);
        Assert.Equal(0, report.InformationCount);
        Assert.Equal(2, report.Issues.Count);
        Assert.Throws<NotSupportedException>(
            () => ((IList<TimetableReadinessIssue>)report.Issues).Clear());
    }

    [Fact]
    public void TimetableReadinessValidator_ShouldReportInvalidYearAndMissingConfiguration()
    {
        var fixture = CreateFixture(includeEmptySources: true);

        var report = new TimetableReadinessValidator().Validate(
            fixture.Snapshot,
            AcademicYearStatus.Closed);

        Assert.False(report.IsReady);
        Assert.Contains(report.Issues, issue =>
            issue.Code == TimetableReadinessIssueCode.InvalidAcademicYearStatus);
        Assert.Contains(report.Issues, issue =>
            issue.Code == TimetableReadinessIssueCode.MissingShift);
    }

    [Fact]
    public void TimetableGenerationRun_ShouldSeparateLifecycleAndSolverStatus()
    {
        var run = new TimetableGenerationRun(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            Guid.NewGuid());

        run.Complete(TimetableSolverStatus.Optimal, 0, 1, 0, "حل موفق");

        Assert.Equal(TimetableGenerationLifecycleStatus.Completed, run.LifecycleStatus);
        Assert.Equal(TimetableSolverStatus.Optimal, run.SolverStatus);
        Assert.NotNull(run.CompletedAtUtc);
        Assert.Throws<InvalidOperationException>(() => run.Cancel("لغو"));
    }

    [Fact]
    public void TimetableGenerationRun_TimedOutMustNotBeInfeasible()
    {
        var run = CreateRun();
        run.CompleteTimedOut(0, 0, "مهلت حل تمام شد.", null);

        Assert.Equal(TimetableSolverStatus.TimedOut, run.SolverStatus);
        Assert.NotEqual(TimetableSolverStatus.Infeasible, run.SolverStatus);
    }

    [Fact]
    public void TimetableGenerationRun_ShouldRejectClosedOrSupersededYearAndNonEditableVersion()
    {
        var run = CreateRun();

        Assert.Throws<InvalidOperationException>(
            () => run.EnsureCanStart(AcademicYearStatus.Closed, null));
        Assert.Throws<InvalidOperationException>(
            () => run.EnsureCanStart(AcademicYearStatus.Superseded, null));
        Assert.Throws<InvalidOperationException>(
            () => run.EnsureCanStart(
                AcademicYearStatus.Active,
                TimetableVersionStatus.Submitted));
        Assert.Throws<InvalidOperationException>(
            () => run.EnsureCanStart(
                AcademicYearStatus.Active,
                TimetableVersionStatus.Published));

        run.EnsureCanStart(
            AcademicYearStatus.Active,
            TimetableVersionStatus.Generated);
    }

    [Fact]
    public void TimetableGenerationRun_CancelledAndFailedAreTerminal()
    {
        var cancelled = CreateRun();
        cancelled.Cancel("لغو شد");
        Assert.Equal(TimetableGenerationLifecycleStatus.Cancelled, cancelled.LifecycleStatus);
        Assert.Throws<InvalidOperationException>(
            () => cancelled.Fail("خطا", 1, 0, 0, null));

        var failed = CreateRun();
        failed.Fail("خطای اجرا", 1, 0, 0, null);
        Assert.Equal(TimetableGenerationLifecycleStatus.Failed, failed.LifecycleStatus);
        Assert.Throws<InvalidOperationException>(
            () => failed.Cancel("لغو"));
    }

    [Fact]
    public void TimetableGenerationRun_UnknownCanCompleteRunningOnly()
    {
        var run = CreateRun();
        run.CompleteUnknown(0, 0, 0, "نتیجه قطعی نیست.", null);

        Assert.Equal(TimetableSolverStatus.Unknown, run.SolverStatus);
        Assert.Equal(TimetableGenerationLifecycleStatus.Completed, run.LifecycleStatus);
        Assert.Throws<InvalidOperationException>(
            () => run.CompleteUnknown(0, 0, 0, "تلاش مجدد غیرمجاز.", null));
    }

    [Fact]
    public void TimetableGenerationQuality_ShouldBeSoftAndAllowConsecutiveSessions()
    {
        var quality = new TimetableGenerationQualityResult(
        [
            new TimetableSubjectDistributionResult(
                Guid.NewGuid(),
                Guid.NewGuid(),
                4,
                2,
                2)
        ]);

        Assert.True(quality.IsSoftPreference);
        Assert.True(quality.ConsecutiveSessionsAllowed);
        Assert.True(quality.SubjectDistribution[0].IsSpreadAcrossDifferentDays);
    }

    private static TimetableShift CreateShift(
        TimetableSettings settings,
        Guid schoolId,
        string name,
        int sortOrder = 1)
    {
        return new TimetableShift(
            settings.Id,
            schoolId,
            name,
            new TimeOnly(8, 0),
            new TimeOnly(12, 30),
            sortOrder);
    }

    private static TimetableVersion CreateVersion(
        Fixture fixture,
        Guid? schoolId = null)
    {
        return new TimetableVersion(
            fixture.SettingsId,
            schoolId ?? fixture.SchoolId,
            fixture.AcademicYearId,
            1,
            "نسخه اول",
            id: fixture.VersionId);
    }

    private static TimetableGenerationRun CreateRun()
    {
        return new TimetableGenerationRun(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null);
    }

    private static TimetableProposal CreateProposal(Fixture fixture) =>
        new(
            Guid.NewGuid(),
            fixture.Snapshot.SourceFingerprint,
            fixture.Drafts);

    private static void AddDrafts(TimetableVersion version, Fixture fixture)
    {
        foreach (var draft in fixture.Drafts)
            version.AddEditableEntry(draft, AcademicYearStatus.Active);
    }

    private static TimetableEntryDraft CreateDraft(
        Fixture fixture,
        TimetableSchoolDay day,
        int periodNumber,
        Guid? teacherAssignmentId = null)
    {
        var period = fixture.Snapshot.Shifts[0].Periods
            .Single(item => item.PeriodNumber == periodNumber);
        var primary = fixture.GradeNumber is >= 1 and <= 3;

        return new TimetableEntryDraft(
            fixture.SectionId,
            fixture.SectionShiftAssignmentId,
            fixture.ShiftId,
            period.TimetablePeriodId,
            fixture.GradeSubjectId,
            fixture.SubjectId,
            fixture.TeacherId,
            day,
            primary
                ? TimetableEntrySourceKind.PrimaryClassroomAssignment
                : TimetableEntrySourceKind.TeacherAssignment,
            teacherAssignmentId ??
                (primary ? null : fixture.TeacherAssignmentId),
            primary ? fixture.PrimaryGroupId : null,
            period.PeriodNumber,
            period.StartTime,
            period.EndTime,
            "صبح",
            "ریاضی",
            "استاد نمونه",
            periodNumber == 1);
    }

    private static Fixture CreateFixture(
        int gradeNumber = 7,
        int? teacherCapacity = null,
        bool includeUnusedCapacity = false,
        bool includeFingerprintBreak = false,
        bool includeEmptySources = false,
        bool includeCurriculumPlan = true)
    {
        var schoolId = Guid.NewGuid();
        var academicYearId = Guid.NewGuid();
        var settingsId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var shiftId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        var sectionShiftAssignmentId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var gradeSubjectId = Guid.NewGuid();
        Guid? curriculumPlanId = includeCurriculumPlan
            ? Guid.NewGuid()
            : null;
        var teacherId = Guid.NewGuid();
        var teacherAssignmentId = Guid.NewGuid();
        var primaryGroupId = Guid.NewGuid();
        var supervisorAssignmentId = Guid.NewGuid();
        var periodsPerDay = gradeNumber switch
        {
            >= 1 and <= 3 => 4,
            >= 4 and <= 6 => 5,
            _ => 6
        };
        var total = periodsPerDay * 6;
        var periods = Enumerable.Range(1, periodsPerDay)
            .Select(number =>
            {
                var start = new TimeOnly(8, 0).AddMinutes((number - 1) * 45);
                return new TimetableSnapshotPeriod(
                    Guid.NewGuid(),
                    shiftId,
                    number,
                    start,
                    start.AddMinutes(45));
            })
            .ToArray();
        var shift = new TimetableSnapshotShift(
            settingsId,
            schoolId,
            shiftId,
            "صبح",
            1,
            new TimeOnly(8, 0),
            new TimeOnly(8, 0).AddMinutes(periodsPerDay * 45),
            periods);
        var settings = new TimetableSnapshotSettings(settingsId, 6, 45);
        var subject = new TimetableSnapshotGradeSubject(
            curriculumPlanId ?? Guid.NewGuid(),
            gradeSubjectId,
            subjectId,
            "MATH",
            "ریاضی",
            gradeNumber,
            total,
            true);
        var capacity = teacherCapacity ?? 36;
        var teacherCapacityFact = new TimetableSnapshotTeacherCapacity(
            teacherId,
            "T-01",
            "استاد نمونه",
            capacity);
        var capacities = new List<TimetableSnapshotTeacherCapacity>
        {
            teacherCapacityFact
        };

        if (includeUnusedCapacity)
        {
            capacities.Add(new TimetableSnapshotTeacherCapacity(
                Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                "T-02",
                "استاد دیگر",
                24));
        }

        var primary = gradeNumber is >= 1 and <= 3;
        var assignments = primary
            ? Array.Empty<TimetableSnapshotTeacherAssignment>()
            : new[]
            {
                new TimetableSnapshotTeacherAssignment(
                    teacherAssignmentId,
                    schoolId,
                    academicYearId,
                    sectionId,
                    gradeSubjectId,
                    subjectId,
                    teacherId,
                    "T-01",
                    "استاد نمونه",
                    true)
            };
        var primaryAssignments = primary
            ? new[]
            {
                new TimetableSnapshotPrimaryAssignment(
                    primaryGroupId,
                    schoolId,
                    academicYearId,
                    sectionId,
                    teacherId,
                    "T-01",
                    "استاد نمونه",
                    true)
            }
            : Array.Empty<TimetableSnapshotPrimaryAssignment>();
        var supervisors = primary
            ? Array.Empty<TimetableSnapshotSupervisor>()
            : new[]
            {
                new TimetableSnapshotSupervisor(
                    supervisorAssignmentId,
                    schoolId,
                    academicYearId,
                    sectionId,
                    teacherId,
                    TimetableEntrySourceKind.TeacherAssignment,
                    null,
                    teacherAssignmentId,
                    "استاد نمونه",
                    true)
            };
        var sectionShift = new TimetableSnapshotClassSectionShift(
            sectionShiftAssignmentId,
            schoolId,
            academicYearId,
            sectionId,
            shiftId,
            "صبح",
            gradeNumber,
            true);
        var breaks = includeFingerprintBreak
            ? new[]
            {
                new TimetableSnapshotBreak(
                    Guid.NewGuid(),
                    shiftId,
                    "وقفه",
                    new TimeOnly(13, 0),
                    new TimeOnly(13, 30),
                    null,
                    isActive: false)
            }
            : Array.Empty<TimetableSnapshotBreak>();

        if (includeEmptySources)
        {
            var emptySnapshot = new TimetableSnapshot(
                Guid.NewGuid(),
                versionId,
                schoolId,
                academicYearId,
                settings,
                Array.Empty<TimetableSnapshotShift>(),
                Array.Empty<TimetableSnapshotBreak>(),
                Array.Empty<TimetableSnapshotGradeSubject>(),
                Array.Empty<TimetableSnapshotTeacherCapacity>(),
                Array.Empty<TimetableSnapshotTeacherAssignment>(),
                Array.Empty<TimetableSnapshotPrimaryAssignment>(),
                Array.Empty<TimetableSnapshotSupervisor>(),
                Array.Empty<TimetableSnapshotSection>(),
                Array.Empty<TimetableSnapshotClassSectionShift>());

            return new Fixture(
                emptySnapshot,
                versionId,
                schoolId,
                academicYearId,
                settingsId,
                gradeNumber,
                shiftId,
                sectionId,
                sectionShiftAssignmentId,
                gradeSubjectId,
                subjectId,
                teacherId,
                teacherAssignmentId,
                primaryGroupId,
                Array.Empty<TimetableEntryDraft>());
        }

        var snapshot = new TimetableSnapshot(
            Guid.NewGuid(),
            versionId,
            schoolId,
            academicYearId,
            settings,
            [shift],
            breaks,
            [subject],
            capacities,
            assignments,
            primaryAssignments,
            supervisors,
            [new TimetableSnapshotSection(
                schoolId,
                academicYearId,
                sectionId,
                gradeNumber,
                "صنف نمونه",
                curriculumPlanId,
                curriculumPlanId.HasValue ? "نصاب نمونه" : null,
                curriculumPlanId.HasValue ? 1 : 0)],
            [sectionShift]);
        var drafts = Enumerable.Range(0, total)
            .Select(index =>
            {
                var day = (TimetableSchoolDay)(index / periodsPerDay + 1);
                var period = periods[index % periodsPerDay];
                return new TimetableEntryDraft(
                    sectionId,
                    sectionShiftAssignmentId,
                    shiftId,
                    period.TimetablePeriodId,
                    gradeSubjectId,
                    subjectId,
                    teacherId,
                    day,
                    primary
                        ? TimetableEntrySourceKind.PrimaryClassroomAssignment
                        : TimetableEntrySourceKind.TeacherAssignment,
                    primary ? null : teacherAssignmentId,
                    primary ? primaryGroupId : null,
                    period.PeriodNumber,
                    period.StartTime,
                    period.EndTime,
                    "صبح",
                    "ریاضی",
                    "استاد نمونه",
                    period.PeriodNumber == 1);
            })
            .ToArray();

        return new Fixture(
            snapshot,
            versionId,
            schoolId,
            academicYearId,
            settingsId,
            gradeNumber,
            shiftId,
            sectionId,
            sectionShiftAssignmentId,
            gradeSubjectId,
            subjectId,
            teacherId,
            teacherAssignmentId,
            primaryGroupId,
            drafts);
    }

    private static TimetableSnapshot CopySnapshot(
        TimetableSnapshot source,
        IReadOnlyList<TimetableSnapshotTeacherCapacity>? capacities = null,
        IReadOnlyList<TimetableSnapshotSection>? sections = null,
        IReadOnlyList<TimetableSnapshotBreak>? breaks = null,
        IReadOnlyList<TimetableSnapshotShift>? shifts = null,
        IReadOnlyList<TimetableSnapshotTeacherAssignment>? teacherAssignments = null,
        IReadOnlyList<TimetableSnapshotGradeSubject>? curriculumSubjects = null,
        IReadOnlyList<TimetableSnapshotPrimaryAssignment>? primaryAssignments = null,
        IReadOnlyList<TimetableSnapshotSupervisor>? supervisors = null,
        IReadOnlyList<TimetableSnapshotClassSectionShift>? sectionShifts = null,
        TimetableSnapshotSettings? settings = null,
        DateTime? capturedAtUtc = null)
    {
        return new TimetableSnapshot(
            Guid.NewGuid(),
            source.TimetableVersionId,
            source.SchoolId,
            source.AcademicYearId,
            settings ?? source.Settings,
            shifts ?? source.Shifts,
            breaks ?? source.Breaks,
            curriculumSubjects ?? source.CurriculumSubjects.Reverse().ToArray(),
            capacities ?? source.TeacherCapacities,
            teacherAssignments ?? source.TeacherAssignments.Reverse().ToArray(),
            primaryAssignments ?? source.PrimaryAssignments.Reverse().ToArray(),
            supervisors ?? source.Supervisors.Reverse().ToArray(),
            sections ?? source.Sections.Reverse().ToArray(),
            sectionShifts ?? source.SectionShifts.Reverse().ToArray(),
            capturedAtUtc ?? DateTime.UtcNow.AddMinutes(1));
    }

    private sealed record Fixture(
        TimetableSnapshot Snapshot,
        Guid VersionId,
        Guid SchoolId,
        Guid AcademicYearId,
        Guid SettingsId,
        int GradeNumber,
        Guid ShiftId,
        Guid SectionId,
        Guid SectionShiftAssignmentId,
        Guid GradeSubjectId,
        Guid SubjectId,
        Guid TeacherId,
        Guid TeacherAssignmentId,
        Guid PrimaryGroupId,
        IReadOnlyList<TimetableEntryDraft> Drafts);
}
