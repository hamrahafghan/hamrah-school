using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSubjectMarkSheets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubjectMarkSheets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClassSectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GradeSubjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeacherId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Period = table.Column<int>(type: "INTEGER", nullable: false),
                    WrittenMax = table.Column<int>(type: "INTEGER", nullable: false),
                    OralMax = table.Column<int>(type: "INTEGER", nullable: false),
                    ClassActivityMax = table.Column<int>(type: "INTEGER", nullable: false),
                    HomeworkMax = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectMarkSheets", x => x.Id);
                    table.UniqueConstraint("AK_SubjectMarkSheets_Id_AcademicYearId_ClassSectionId", x => new { x.Id, x.AcademicYearId, x.ClassSectionId });
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheets_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheets_ClassSections_ClassSectionId_AcademicYearId",
                        columns: x => new { x.ClassSectionId, x.AcademicYearId },
                        principalTable: "ClassSections",
                        principalColumns: new[] { "Id", "AcademicYearId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheets_GradeSubjects_GradeSubjectId",
                        column: x => x.GradeSubjectId,
                        principalTable: "GradeSubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheets_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubjectMarkSheetEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SubjectMarkSheetId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClassSectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentEnrollmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WrittenMark = table.Column<int>(type: "INTEGER", nullable: false),
                    OralMark = table.Column<int>(type: "INTEGER", nullable: false),
                    ClassActivityMark = table.Column<int>(type: "INTEGER", nullable: false),
                    HomeworkMark = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectMarkSheetEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheetEntries_StudentEnrollments_StudentEnrollmentId_AcademicYearId",
                        columns: x => new { x.StudentEnrollmentId, x.AcademicYearId },
                        principalTable: "StudentEnrollments",
                        principalColumns: new[] { "Id", "AcademicYearId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectMarkSheetEntries_SubjectMarkSheets_SubjectMarkSheetId_AcademicYearId_ClassSectionId",
                        columns: x => new { x.SubjectMarkSheetId, x.AcademicYearId, x.ClassSectionId },
                        principalTable: "SubjectMarkSheets",
                        principalColumns: new[] { "Id", "AcademicYearId", "ClassSectionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheetEntries_AcademicYearId",
                table: "SubjectMarkSheetEntries",
                column: "AcademicYearId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheetEntries_ClassSectionId",
                table: "SubjectMarkSheetEntries",
                column: "ClassSectionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheetEntries_StudentEnrollmentId_AcademicYearId",
                table: "SubjectMarkSheetEntries",
                columns: new[] { "StudentEnrollmentId", "AcademicYearId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheetEntries_SubjectMarkSheetId_AcademicYearId_ClassSectionId",
                table: "SubjectMarkSheetEntries",
                columns: new[] { "SubjectMarkSheetId", "AcademicYearId", "ClassSectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheetEntries_SubjectMarkSheetId_StudentEnrollmentId",
                table: "SubjectMarkSheetEntries",
                columns: new[] { "SubjectMarkSheetId", "StudentEnrollmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheets_AcademicYearId_ClassSectionId_GradeSubjectId_Period",
                table: "SubjectMarkSheets",
                columns: new[] { "AcademicYearId", "ClassSectionId", "GradeSubjectId", "Period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheets_ClassSectionId_AcademicYearId",
                table: "SubjectMarkSheets",
                columns: new[] { "ClassSectionId", "AcademicYearId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheets_GradeSubjectId",
                table: "SubjectMarkSheets",
                column: "GradeSubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectMarkSheets_TeacherId",
                table: "SubjectMarkSheets",
                column: "TeacherId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubjectMarkSheetEntries");

            migrationBuilder.DropTable(
                name: "SubjectMarkSheets");
        }
    }
}
