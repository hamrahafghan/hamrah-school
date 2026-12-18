using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentEnrollmentClassChangeHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_StudentEnrollments_Id_AcademicYearId",
                table: "StudentEnrollments",
                columns: new[] { "Id", "AcademicYearId" });

            migrationBuilder.CreateTable(
                name: "StudentEnrollmentClassChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentEnrollmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PreviousClassSectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    NewClassSectionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentEnrollmentClassChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentEnrollmentClassChanges_ClassSections_NewClassSectionId_AcademicYearId",
                        columns: x => new { x.NewClassSectionId, x.AcademicYearId },
                        principalTable: "ClassSections",
                        principalColumns: new[] { "Id", "AcademicYearId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentEnrollmentClassChanges_ClassSections_PreviousClassSectionId_AcademicYearId",
                        columns: x => new { x.PreviousClassSectionId, x.AcademicYearId },
                        principalTable: "ClassSections",
                        principalColumns: new[] { "Id", "AcademicYearId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentEnrollmentClassChanges_StudentEnrollments_StudentEnrollmentId_AcademicYearId",
                        columns: x => new { x.StudentEnrollmentId, x.AcademicYearId },
                        principalTable: "StudentEnrollments",
                        principalColumns: new[] { "Id", "AcademicYearId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollmentClassChanges_AcademicYearId",
                table: "StudentEnrollmentClassChanges",
                column: "AcademicYearId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollmentClassChanges_NewClassSectionId_AcademicYearId",
                table: "StudentEnrollmentClassChanges",
                columns: new[] { "NewClassSectionId", "AcademicYearId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollmentClassChanges_PreviousClassSectionId_AcademicYearId",
                table: "StudentEnrollmentClassChanges",
                columns: new[] { "PreviousClassSectionId", "AcademicYearId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollmentClassChanges_StudentEnrollmentId",
                table: "StudentEnrollmentClassChanges",
                column: "StudentEnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollmentClassChanges_StudentEnrollmentId_AcademicYearId",
                table: "StudentEnrollmentClassChanges",
                columns: new[] { "StudentEnrollmentId", "AcademicYearId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentEnrollmentClassChanges");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_StudentEnrollments_Id_AcademicYearId",
                table: "StudentEnrollments");
        }
    }
}
