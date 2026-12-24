using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPrimaryClassroomAssignmentDatabaseGuards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_PrimaryGroups_RequireActiveAssignment_Insert"
                BEFORE INSERT ON "PrimaryClassroomAssignmentGroups"
                WHEN NEW."IsActive" = 1 AND NOT EXISTS (
                    SELECT 1 FROM "TeacherAssignments" AS ta
                    WHERE ta."PrimaryClassroomAssignmentGroupId" = NEW."Id"
                      AND ta."AcademicYearId" = NEW."AcademicYearId"
                      AND ta."ClassSectionId" = NEW."ClassSectionId"
                      AND ta."TeacherId" = NEW."TeacherId"
                      AND ta."IsActive" = 1
                )
                BEGIN SELECT RAISE(ABORT, 'An active primary group requires an active assignment'); END;

                CREATE TRIGGER "TR_PrimaryGroups_RequireActiveAssignment_Update"
                BEFORE UPDATE ON "PrimaryClassroomAssignmentGroups"
                WHEN NEW."IsActive" = 1 AND NOT EXISTS (
                    SELECT 1 FROM "TeacherAssignments" AS ta
                    WHERE ta."PrimaryClassroomAssignmentGroupId" = NEW."Id"
                      AND ta."AcademicYearId" = NEW."AcademicYearId"
                      AND ta."ClassSectionId" = NEW."ClassSectionId"
                      AND ta."TeacherId" = NEW."TeacherId"
                      AND ta."IsActive" = 1
                )
                BEGIN SELECT RAISE(ABORT, 'An active primary group requires an active assignment'); END;

                CREATE TRIGGER "TR_PrimaryAssignments_PreventEmptyActiveGroupUpdate"
                BEFORE UPDATE OF "IsActive", "PrimaryClassroomAssignmentGroupId",
                    "AcademicYearId", "ClassSectionId", "TeacherId"
                ON "TeacherAssignments"
                WHEN OLD."IsActive" = 1
                  AND OLD."PrimaryClassroomAssignmentGroupId" IS NOT NULL
                  AND EXISTS (
                      SELECT 1 FROM "PrimaryClassroomAssignmentGroups" AS grp
                      WHERE grp."Id" = OLD."PrimaryClassroomAssignmentGroupId"
                        AND grp."IsActive" = 1
                  )
                  AND (
                      NEW."IsActive" <> 1
                      OR NEW."PrimaryClassroomAssignmentGroupId" IS NOT OLD."PrimaryClassroomAssignmentGroupId"
                      OR NEW."AcademicYearId" IS NOT OLD."AcademicYearId"
                      OR NEW."ClassSectionId" IS NOT OLD."ClassSectionId"
                      OR NEW."TeacherId" IS NOT OLD."TeacherId"
                  )
                  AND NOT EXISTS (
                      SELECT 1 FROM "TeacherAssignments" AS other
                      WHERE other."Id" <> OLD."Id"
                        AND other."PrimaryClassroomAssignmentGroupId" = OLD."PrimaryClassroomAssignmentGroupId"
                        AND other."AcademicYearId" = OLD."AcademicYearId"
                        AND other."ClassSectionId" = OLD."ClassSectionId"
                        AND other."TeacherId" = OLD."TeacherId"
                        AND other."IsActive" = 1
                  )
                BEGIN SELECT RAISE(ABORT, 'An active primary group must retain an active assignment'); END;

                CREATE TRIGGER "TR_PrimaryAssignments_PreventEmptyActiveGroupDelete"
                BEFORE DELETE ON "TeacherAssignments"
                WHEN OLD."IsActive" = 1
                  AND OLD."PrimaryClassroomAssignmentGroupId" IS NOT NULL
                  AND EXISTS (
                      SELECT 1 FROM "PrimaryClassroomAssignmentGroups" AS grp
                      WHERE grp."Id" = OLD."PrimaryClassroomAssignmentGroupId"
                        AND grp."IsActive" = 1
                  )
                  AND NOT EXISTS (
                      SELECT 1 FROM "TeacherAssignments" AS other
                      WHERE other."Id" <> OLD."Id"
                        AND other."PrimaryClassroomAssignmentGroupId" = OLD."PrimaryClassroomAssignmentGroupId"
                        AND other."AcademicYearId" = OLD."AcademicYearId"
                        AND other."ClassSectionId" = OLD."ClassSectionId"
                        AND other."TeacherId" = OLD."TeacherId"
                        AND other."IsActive" = 1
                  )
                BEGIN SELECT RAISE(ABORT, 'An active primary group must retain an active assignment'); END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_PrimaryGroups_RequireActiveAssignment_Insert";
                DROP TRIGGER IF EXISTS "TR_PrimaryGroups_RequireActiveAssignment_Update";
                DROP TRIGGER IF EXISTS "TR_PrimaryAssignments_PreventEmptyActiveGroupUpdate";
                DROP TRIGGER IF EXISTS "TR_PrimaryAssignments_PreventEmptyActiveGroupDelete";
                """);
        }
    }
}
