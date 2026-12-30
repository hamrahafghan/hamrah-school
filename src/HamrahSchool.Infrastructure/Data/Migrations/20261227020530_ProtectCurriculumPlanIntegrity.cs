using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations;

public sealed partial class ProtectCurriculumPlanIntegrity
    : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER IF NOT EXISTS "TR_ClassSections_CurriculumPlanScope_Insert"
            BEFORE INSERT ON "ClassSections"
            WHEN NEW."CurriculumPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS plan
                    JOIN "AcademicYears" AS year
                        ON year."Id" = NEW."AcademicYearId"
                    WHERE plan."Id" = NEW."CurriculumPlanId"
                        AND plan."AcademicYearId" = NEW."AcademicYearId"
                        AND plan."SchoolId" = year."SchoolId"
                )
            BEGIN
                SELECT RAISE(
                    ABORT,
                    'ClassSection CurriculumPlan must match its School and AcademicYear');
            END;

            CREATE TRIGGER IF NOT EXISTS "TR_ClassSections_CurriculumPlanScope_Update"
            BEFORE UPDATE OF "CurriculumPlanId", "AcademicYearId"
            ON "ClassSections"
            WHEN NEW."CurriculumPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS plan
                    JOIN "AcademicYears" AS year
                        ON year."Id" = NEW."AcademicYearId"
                    WHERE plan."Id" = NEW."CurriculumPlanId"
                        AND plan."AcademicYearId" = NEW."AcademicYearId"
                        AND plan."SchoolId" = year."SchoolId"
                )
            BEGIN
                SELECT RAISE(
                    ABORT,
                    'ClassSection CurriculumPlan must match its School and AcademicYear');
            END;

            CREATE TRIGGER IF NOT EXISTS "TR_CurriculumPlans_PreserveClassSectionScope"
            BEFORE UPDATE OF "SchoolId", "AcademicYearId"
            ON "CurriculumPlans"
            WHEN EXISTS (
                SELECT 1
                FROM "ClassSections" AS section
                JOIN "AcademicYears" AS year
                    ON year."Id" = section."AcademicYearId"
                WHERE section."CurriculumPlanId" = OLD."Id"
                    AND (
                        NEW."AcademicYearId" IS NULL
                        OR NEW."SchoolId" IS NULL
                        OR NEW."AcademicYearId" <> section."AcademicYearId"
                        OR NEW."SchoolId" <> year."SchoolId"
                    )
            )
            BEGIN
                SELECT RAISE(
                    ABORT,
                    'CurriculumPlan scope cannot change while ClassSections reference it');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ValidateLineage_Insert"
            BEFORE INSERT ON "CurriculumPlans"
            WHEN (
                NEW."PreviousVersionPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS previous
                    WHERE previous."Id" = NEW."PreviousVersionPlanId"
                        AND previous."SchoolId" = NEW."SchoolId"
                        AND previous."AcademicYearId" = NEW."AcademicYearId"
                        AND previous."VersionNumber" = NEW."VersionNumber" - 1
                        AND previous."Status" IN (2, 3, 4)
                )
            ) OR (
                NEW."CopiedFromPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS source
                    WHERE source."Id" = NEW."CopiedFromPlanId"
                        AND source."SchoolId" = NEW."SchoolId"
                        AND source."AcademicYearId" <> NEW."AcademicYearId"
                        AND source."Status" = 2
                        AND NEW."VersionNumber" = 1
                )
            )
            BEGIN
                SELECT RAISE(ABORT, 'CurriculumPlan lineage is invalid');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ValidateLineage_Update"
            BEFORE UPDATE OF
                "SchoolId", "AcademicYearId", "VersionNumber",
                "PreviousVersionPlanId", "CopiedFromPlanId"
            ON "CurriculumPlans"
            WHEN (
                NEW."PreviousVersionPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS previous
                    WHERE previous."Id" = NEW."PreviousVersionPlanId"
                        AND previous."SchoolId" = NEW."SchoolId"
                        AND previous."AcademicYearId" = NEW."AcademicYearId"
                        AND previous."VersionNumber" = NEW."VersionNumber" - 1
                        AND previous."Status" IN (2, 3, 4)
                )
            ) OR (
                NEW."CopiedFromPlanId" IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans" AS source
                    WHERE source."Id" = NEW."CopiedFromPlanId"
                        AND source."SchoolId" = NEW."SchoolId"
                        AND source."AcademicYearId" <> NEW."AcademicYearId"
                        AND source."Status" = 2
                        AND NEW."VersionNumber" = 1
                )
            )
            BEGIN
                SELECT RAISE(ABORT, 'CurriculumPlan lineage is invalid');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ProtectTerminal_Update"
            BEFORE UPDATE ON "CurriculumPlans"
            WHEN OLD."Status" IN (2, 3, 4)
                AND NOT (
                    OLD."Status" = 2
                    AND NEW."Status" = 4
                    AND OLD."SupersededByPlanId" IS NULL
                    AND OLD."SupersededAtUtc" IS NULL
                    AND NEW."SupersededByPlanId" IS NOT NULL
                    AND NEW."SupersededAtUtc" IS NOT NULL
                    AND NEW."Id" IS OLD."Id"
                    AND NEW."SchoolId" IS OLD."SchoolId"
                    AND NEW."AcademicYearId" IS OLD."AcademicYearId"
                    AND NEW."VersionNumber" IS OLD."VersionNumber"
                    AND NEW."PreviousVersionPlanId" IS OLD."PreviousVersionPlanId"
                    AND NEW."CopiedFromPlanId" IS OLD."CopiedFromPlanId"
                    AND NEW."Name" IS OLD."Name"
                    AND NEW."EffectiveFromAcademicYear" IS OLD."EffectiveFromAcademicYear"
                    AND NEW."CreatedAtUtc" IS OLD."CreatedAtUtc"
                    AND NEW."SubmittedAtUtc" IS OLD."SubmittedAtUtc"
                    AND NEW."ApprovedAtUtc" IS OLD."ApprovedAtUtc"
                    AND NEW."RejectedAtUtc" IS OLD."RejectedAtUtc"
                    AND NEW."IsActive" IS OLD."IsActive"
                    AND NEW."IsApproved" IS OLD."IsApproved"
                    AND EXISTS (
                        SELECT 1
                        FROM "CurriculumPlans" AS successor
                        WHERE successor."Id" = NEW."SupersededByPlanId"
                            AND successor."PreviousVersionPlanId" = OLD."Id"
                            AND successor."SchoolId" = OLD."SchoolId"
                            AND successor."AcademicYearId" = OLD."AcademicYearId"
                            AND successor."VersionNumber" = OLD."VersionNumber" + 1
                    )
                )
            BEGIN
                SELECT RAISE(ABORT, 'Approved, Rejected and Superseded plans are immutable');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ProtectTerminal_Delete"
            BEFORE DELETE ON "CurriculumPlans"
            WHEN OLD."Status" IN (2, 3, 4)
            BEGIN
                SELECT RAISE(ABORT, 'Approved, Rejected and Superseded plans cannot be deleted');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ProtectClosedYear_Update"
            BEFORE UPDATE ON "CurriculumPlans"
            WHEN EXISTS (
                SELECT 1
                FROM "AcademicYears" AS year
                WHERE year."Id" = OLD."AcademicYearId"
                    AND year."SchoolId" = OLD."SchoolId"
                    AND year."Status" IN (3, 4)
            )
            BEGIN
                SELECT RAISE(ABORT, 'A CurriculumPlan in a closed or superseded year cannot change');
            END;

            CREATE TRIGGER "TR_CurriculumPlans_ProtectClosedYear_Delete"
            BEFORE DELETE ON "CurriculumPlans"
            WHEN EXISTS (
                SELECT 1
                FROM "AcademicYears" AS year
                WHERE year."Id" = OLD."AcademicYearId"
                    AND year."SchoolId" = OLD."SchoolId"
                    AND year."Status" IN (3, 4)
            )
            BEGIN
                SELECT RAISE(ABORT, 'A CurriculumPlan in a closed or superseded year cannot be deleted');
            END;

            CREATE TRIGGER "TR_GradeSubjects_RequireEditablePlan_Insert"
            BEFORE INSERT ON "GradeSubjects"
            WHEN NOT EXISTS (
                SELECT 1
                FROM "CurriculumPlans" AS plan
                JOIN "AcademicYears" AS year
                    ON year."Id" = plan."AcademicYearId"
                    AND year."SchoolId" = plan."SchoolId"
                WHERE plan."Id" = NEW."CurriculumPlanId"
                    AND plan."Status" = 0
                    AND year."Status" NOT IN (3, 4)
            )
            BEGIN
                SELECT RAISE(ABORT, 'GradeSubject requires an editable Draft plan and year');
            END;

            CREATE TRIGGER "TR_GradeSubjects_RequireEditablePlan_Update"
            BEFORE UPDATE ON "GradeSubjects"
            WHEN NOT EXISTS (
                SELECT 1
                FROM "CurriculumPlans" AS plan
                JOIN "AcademicYears" AS year
                    ON year."Id" = plan."AcademicYearId"
                    AND year."SchoolId" = plan."SchoolId"
                WHERE plan."Id" = OLD."CurriculumPlanId"
                    AND plan."Status" = 0
                    AND year."Status" NOT IN (3, 4)
            ) OR NOT EXISTS (
                SELECT 1
                FROM "CurriculumPlans" AS plan
                JOIN "AcademicYears" AS year
                    ON year."Id" = plan."AcademicYearId"
                    AND year."SchoolId" = plan."SchoolId"
                WHERE plan."Id" = NEW."CurriculumPlanId"
                    AND plan."Status" = 0
                    AND year."Status" NOT IN (3, 4)
            )
            BEGIN
                SELECT RAISE(ABORT, 'GradeSubject requires an editable Draft plan and year');
            END;

            CREATE TRIGGER "TR_GradeSubjects_RequireEditablePlan_Delete"
            BEFORE DELETE ON "GradeSubjects"
            WHEN NOT EXISTS (
                SELECT 1
                FROM "CurriculumPlans" AS plan
                JOIN "AcademicYears" AS year
                    ON year."Id" = plan."AcademicYearId"
                    AND year."SchoolId" = plan."SchoolId"
                WHERE plan."Id" = OLD."CurriculumPlanId"
                    AND plan."Status" = 0
                    AND year."Status" NOT IN (3, 4)
            )
            BEGIN
                SELECT RAISE(ABORT, 'GradeSubject requires an editable Draft plan and year');
            END;

            CREATE TRIGGER "TR_AcademicYears_ProtectClosed_Update"
            BEFORE UPDATE ON "AcademicYears"
            WHEN OLD."Status" = 3
            BEGIN
                SELECT RAISE(ABORT, 'Closed academic years cannot be changed');
            END;

            CREATE TRIGGER "TR_AcademicYears_ProtectClosed_Delete"
            BEFORE DELETE ON "AcademicYears"
            WHEN OLD."Status" = 3
            BEGIN
                SELECT RAISE(ABORT, 'Closed academic years cannot be deleted');
            END;

            CREATE TRIGGER "TR_CurriculumPlanAuditEvents_ValidateScope_Insert"
            BEFORE INSERT ON "CurriculumPlanAuditEvents"
            WHEN NOT EXISTS (
                SELECT 1
                FROM "CurriculumPlans" AS plan
                JOIN "AcademicYears" AS year
                    ON year."Id" = NEW."AcademicYearId"
                    AND year."SchoolId" = NEW."SchoolId"
                WHERE plan."Id" = NEW."PlanId"
                    AND plan."SchoolId" = NEW."SchoolId"
                    AND plan."AcademicYearId" = NEW."AcademicYearId"
                    AND plan."VersionNumber" = NEW."VersionNumber"
                    AND plan."Status" = NEW."ToStatus"
            )
            BEGIN
                SELECT RAISE(ABORT, 'CurriculumPlan audit scope does not match its plan');
            END;

            CREATE TRIGGER "TR_CurriculumPlanAuditEvents_Immutable_Update"
            BEFORE UPDATE ON "CurriculumPlanAuditEvents"
            BEGIN
                SELECT RAISE(ABORT, 'CurriculumPlan audit events are immutable');
            END;

            CREATE TRIGGER "TR_CurriculumPlanAuditEvents_Immutable_Delete"
            BEFORE DELETE ON "CurriculumPlanAuditEvents"
            BEGIN
                SELECT RAISE(ABORT, 'CurriculumPlan audit events are immutable');
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ValidateLineage_Insert";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ValidateLineage_Update";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ProtectTerminal_Update";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ProtectTerminal_Delete";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ProtectClosedYear_Update";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlans_ProtectClosedYear_Delete";
            DROP TRIGGER IF EXISTS "TR_GradeSubjects_RequireEditablePlan_Insert";
            DROP TRIGGER IF EXISTS "TR_GradeSubjects_RequireEditablePlan_Update";
            DROP TRIGGER IF EXISTS "TR_GradeSubjects_RequireEditablePlan_Delete";
            DROP TRIGGER IF EXISTS "TR_AcademicYears_ProtectClosed_Update";
            DROP TRIGGER IF EXISTS "TR_AcademicYears_ProtectClosed_Delete";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlanAuditEvents_ValidateScope_Insert";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlanAuditEvents_Immutable_Update";
            DROP TRIGGER IF EXISTS "TR_CurriculumPlanAuditEvents_Immutable_Delete";
            """);
    }
}
