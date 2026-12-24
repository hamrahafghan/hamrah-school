using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPrimaryClassroomAssignmentGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fail before creating any groups if the legacy data has more than one
            // active teacher in a primary section. No teacher is selected implicitly.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__PrimaryAssignmentMigrationGuard" ("Value" INTEGER);
                CREATE TEMP TRIGGER "__PrimaryAssignmentMigrationGuardTrigger"
                BEFORE INSERT ON "__PrimaryAssignmentMigrationGuard"
                WHEN EXISTS (
                    SELECT 1
                    FROM "TeacherAssignments" AS ta
                    JOIN "ClassSections" AS cs ON cs."Id" = ta."ClassSectionId"
                    JOIN "Grades" AS g ON g."Id" = cs."GradeId"
                    WHERE g."GradeNumber" BETWEEN 1 AND 3
                      AND ta."AcademicYearId" <> cs."AcademicYearId"
                )
                OR EXISTS (
                    SELECT 1
                    FROM "TeacherAssignments" AS ta
                    JOIN "ClassSections" AS cs ON cs."Id" = ta."ClassSectionId"
                    JOIN "Grades" AS g ON g."Id" = cs."GradeId"
                    WHERE g."GradeNumber" BETWEEN 1 AND 3
                      AND ta."IsActive" = 1
                    GROUP BY ta."AcademicYearId", ta."ClassSectionId"
                    HAVING COUNT(DISTINCT ta."TeacherId") > 1
                )
                BEGIN
                    SELECT RAISE(ABORT, 'Cannot migrate primary assignments: inconsistent year or multiple active teachers in a primary section');
                END;
                INSERT INTO "__PrimaryAssignmentMigrationGuard" VALUES (1);
                DROP TRIGGER "__PrimaryAssignmentMigrationGuardTrigger";
                DROP TABLE "__PrimaryAssignmentMigrationGuard";
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "PrimaryClassroomAssignmentGroupId",
                table: "TeacherAssignments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PrimaryClassroomAssignmentGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClassSectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeacherId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrimaryClassroomAssignmentGroups", x => x.Id);
                    table.UniqueConstraint(
                        "AK_PrimaryClassroomAssignmentGroups_Id_AcademicYearId_ClassSectionId_TeacherId",
                        x => new { x.Id, x.AcademicYearId, x.ClassSectionId, x.TeacherId });
                    table.ForeignKey(
                        name: "FK_PrimaryClassroomAssignmentGroups_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrimaryClassroomAssignmentGroups_ClassSections_ClassSectionId",
                        column: x => x.ClassSectionId,
                        principalTable: "ClassSections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PrimaryClassroomAssignmentGroups_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve every historical primary assignment and partition history by
            // year, section, and teacher. Only the sole current teacher's group is active.
            migrationBuilder.Sql("""
                INSERT INTO "PrimaryClassroomAssignmentGroups"
                    ("Id", "AcademicYearId", "ClassSectionId", "TeacherId", "CreatedAtUtc", "IsActive")
                SELECT
                    lower(hex(randomblob(4))) || '-' || lower(hex(randomblob(2))) || '-4' ||
                    substr(lower(hex(randomblob(2))), 2) || '-a' ||
                    substr(lower(hex(randomblob(2))), 2) || '-' || lower(hex(randomblob(6))),
                    ta."AcademicYearId", ta."ClassSectionId", ta."TeacherId",
                    strftime('%Y-%m-%d %H:%M:%f', 'now'),
                    CASE WHEN EXISTS (
                        SELECT 1 FROM "TeacherAssignments" AS active_ta
                        WHERE active_ta."AcademicYearId" = ta."AcademicYearId"
                          AND active_ta."ClassSectionId" = ta."ClassSectionId"
                          AND active_ta."TeacherId" = ta."TeacherId"
                          AND active_ta."IsActive" = 1
                    ) THEN 1 ELSE 0 END
                FROM "TeacherAssignments" AS ta
                JOIN "ClassSections" AS cs ON cs."Id" = ta."ClassSectionId"
                JOIN "Grades" AS g ON g."Id" = cs."GradeId"
                WHERE g."GradeNumber" BETWEEN 1 AND 3
                GROUP BY ta."AcademicYearId", ta."ClassSectionId", ta."TeacherId";

                UPDATE "TeacherAssignments"
                SET "PrimaryClassroomAssignmentGroupId" = (
                    SELECT grp."Id"
                    FROM "PrimaryClassroomAssignmentGroups" AS grp
                    WHERE grp."AcademicYearId" = "TeacherAssignments"."AcademicYearId"
                      AND grp."ClassSectionId" = "TeacherAssignments"."ClassSectionId"
                      AND grp."TeacherId" = "TeacherAssignments"."TeacherId"
                )
                WHERE "ClassSectionId" IN (
                    SELECT cs."Id"
                    FROM "ClassSections" AS cs
                    JOIN "Grades" AS g ON g."Id" = cs."GradeId"
                    WHERE g."GradeNumber" BETWEEN 1 AND 3
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherAssignments_PrimaryClassroomAssignmentGroupId_AcademicYearId_ClassSectionId_TeacherId",
                table: "TeacherAssignments",
                columns: new[] { "PrimaryClassroomAssignmentGroupId", "AcademicYearId", "ClassSectionId", "TeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_AcademicYearId_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups",
                columns: new[] { "AcademicYearId", "ClassSectionId" },
                unique: true,
                filter: "\"IsActive\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups",
                column: "ClassSectionId");

            migrationBuilder.CreateIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_TeacherId",
                table: "PrimaryClassroomAssignmentGroups",
                column: "TeacherId");

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherAssignments_PrimaryClassroomAssignmentGroups_PrimaryClassroomAssignmentGroupId_AcademicYearId_ClassSectionId_TeacherId",
                table: "TeacherAssignments",
                columns: new[] { "PrimaryClassroomAssignmentGroupId", "AcademicYearId", "ClassSectionId", "TeacherId" },
                principalTable: "PrimaryClassroomAssignmentGroups",
                principalColumns: new[] { "Id", "AcademicYearId", "ClassSectionId", "TeacherId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TeacherAssignments_PrimaryClassroomAssignmentGroups_PrimaryClassroomAssignmentGroupId_AcademicYearId_ClassSectionId_TeacherId",
                table: "TeacherAssignments");

            migrationBuilder.DropIndex(
                name: "IX_TeacherAssignments_PrimaryClassroomAssignmentGroupId_AcademicYearId_ClassSectionId_TeacherId",
                table: "TeacherAssignments");

            migrationBuilder.DropTable(name: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.DropColumn(
                name: "PrimaryClassroomAssignmentGroupId",
                table: "TeacherAssignments");
        }
    }
}
