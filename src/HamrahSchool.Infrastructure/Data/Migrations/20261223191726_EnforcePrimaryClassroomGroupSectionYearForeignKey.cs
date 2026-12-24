using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforcePrimaryClassroomGroupSectionYearForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_AcademicYears_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.DropForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_ClassSections_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.DropIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.CreateIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_ClassSectionId_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups",
                columns: new[] { "ClassSectionId", "AcademicYearId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_ClassSections_ClassSectionId_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups",
                columns: new[] { "ClassSectionId", "AcademicYearId" },
                principalTable: "ClassSections",
                principalColumns: new[] { "Id", "AcademicYearId" },
                onDelete: ReferentialAction.Restrict);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_ClassSections_ClassSectionId_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.DropIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_ClassSectionId_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups");

            migrationBuilder.CreateIndex(
                name: "IX_PrimaryClassroomAssignmentGroups_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups",
                column: "ClassSectionId");

            migrationBuilder.AddForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_AcademicYears_AcademicYearId",
                table: "PrimaryClassroomAssignmentGroups",
                column: "AcademicYearId",
                principalTable: "AcademicYears",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PrimaryClassroomAssignmentGroups_ClassSections_ClassSectionId",
                table: "PrimaryClassroomAssignmentGroups",
                column: "ClassSectionId",
                principalTable: "ClassSections",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
