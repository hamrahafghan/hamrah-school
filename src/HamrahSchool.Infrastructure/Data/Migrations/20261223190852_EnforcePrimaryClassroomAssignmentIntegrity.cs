using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforcePrimaryClassroomAssignmentIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Validate legacy groups before changing their relational constraints.
            // Temporary guard objects disappear with the migration connection.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__PrimaryGroupIntegrityGuard" ("Value" INTEGER);
                CREATE TEMP TRIGGER "__PrimaryGroupIntegrityGuardTrigger"
                BEFORE INSERT ON "__PrimaryGroupIntegrityGuard"
                WHEN EXISTS (
                    SELECT 1
                    FROM "PrimaryClassroomAssignmentGroups" AS grp
                    JOIN "ClassSections" AS section ON section."Id" = grp."ClassSectionId"
                    WHERE grp."AcademicYearId" <> section."AcademicYearId"
                )
                OR EXISTS (
                    SELECT 1
                    FROM "PrimaryClassroomAssignmentGroups" AS grp
                    WHERE grp."IsActive" = 1
                      AND NOT EXISTS (
                          SELECT 1 FROM "TeacherAssignments" AS ta
                          WHERE ta."PrimaryClassroomAssignmentGroupId" = grp."Id"
                            AND ta."AcademicYearId" = grp."AcademicYearId"
                            AND ta."ClassSectionId" = grp."ClassSectionId"
                            AND ta."TeacherId" = grp."TeacherId"
                            AND ta."IsActive" = 1
                      )
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Cannot continue: primary group data is inconsistent');
                END;
                INSERT INTO "__PrimaryGroupIntegrityGuard" VALUES (1);
                DROP TRIGGER "__PrimaryGroupIntegrityGuardTrigger";
                DROP TABLE "__PrimaryGroupIntegrityGuard";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
