using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConstrainCurriculumPlanIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_GradeSubjects_GradeNumber",
                table: "GradeSubjects",
                sql: "\"GradeNumber\" BETWEEN 1 AND 12");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GradeSubjects_WeeklyHours",
                table: "GradeSubjects",
                sql: "\"WeeklyHours\" BETWEEN 1 AND 40");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlans_Lineage",
                table: "CurriculumPlans",
                sql: "(\"PreviousVersionPlanId\" IS NULL OR \"PreviousVersionPlanId\" <> \"Id\") AND (\"CopiedFromPlanId\" IS NULL OR \"CopiedFromPlanId\" <> \"Id\") AND (\"SupersededByPlanId\" IS NULL OR \"SupersededByPlanId\" <> \"Id\") AND (\"PreviousVersionPlanId\" IS NULL OR \"CopiedFromPlanId\" IS NULL) AND (\"SchoolId\" IS NULL OR ((\"PreviousVersionPlanId\" IS NULL AND \"VersionNumber\" = 1) OR (\"PreviousVersionPlanId\" IS NOT NULL AND \"VersionNumber\" >= 2)) )");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlans_ScopeVersion",
                table: "CurriculumPlans",
                sql: "(\"SchoolId\" IS NULL AND \"AcademicYearId\" IS NULL AND \"VersionNumber\" IS NULL) OR (\"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL AND \"VersionNumber\" IS NOT NULL AND \"VersionNumber\" >= 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlans_Status",
                table: "CurriculumPlans",
                sql: "\"Status\" BETWEEN 0 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlans_StatusFields",
                table: "CurriculumPlans",
                sql: "(\"Status\" = 0 OR (\"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL AND \"VersionNumber\" >= 1 AND \"SubmittedAtUtc\" IS NOT NULL)) AND (\"Status\" NOT IN (2, 4) OR \"ApprovedAtUtc\" IS NOT NULL) AND (\"Status\" = 3 OR \"RejectedAtUtc\" IS NULL) AND (\"Status\" <> 3 OR \"RejectedAtUtc\" IS NOT NULL) AND (\"Status\" = 4 OR (\"SupersededAtUtc\" IS NULL AND \"SupersededByPlanId\" IS NULL)) AND (\"Status\" <> 4 OR (\"SupersededAtUtc\" IS NOT NULL AND \"SupersededByPlanId\" IS NOT NULL)) AND (\"Status\" IN (2, 4) OR \"ApprovedAtUtc\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlanAuditEvents_SchoolId_AcademicYearId",
                table: "CurriculumPlanAuditEvents",
                columns: new[] { "SchoolId", "AcademicYearId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_EventType",
                table: "CurriculumPlanAuditEvents",
                sql: "\"EventType\" BETWEEN 0 AND 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_Reason",
                table: "CurriculumPlanAuditEvents",
                sql: "length(trim(\"Reason\")) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_Status",
                table: "CurriculumPlanAuditEvents",
                sql: "(\"FromStatus\" IS NULL OR \"FromStatus\" BETWEEN 0 AND 4) AND \"ToStatus\" BETWEEN 0 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AcademicYears_Status",
                table: "AcademicYears",
                sql: "\"Status\" BETWEEN 1 AND 4");

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlanAuditEvents_AcademicYears_SchoolId_AcademicYearId",
                table: "CurriculumPlanAuditEvents",
                columns: new[] { "SchoolId", "AcademicYearId" },
                principalTable: "AcademicYears",
                principalColumns: new[] { "SchoolId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlanAuditEvents_Schools_SchoolId",
                table: "CurriculumPlanAuditEvents",
                column: "SchoolId",
                principalTable: "Schools",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlanAuditEvents_AcademicYears_SchoolId_AcademicYearId",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlanAuditEvents_Schools_SchoolId",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GradeSubjects_GradeNumber",
                table: "GradeSubjects");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GradeSubjects_WeeklyHours",
                table: "GradeSubjects");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlans_Lineage",
                table: "CurriculumPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlans_ScopeVersion",
                table: "CurriculumPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlans_Status",
                table: "CurriculumPlans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlans_StatusFields",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlanAuditEvents_SchoolId_AcademicYearId",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_EventType",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_Reason",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumPlanAuditEvents_Status",
                table: "CurriculumPlanAuditEvents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AcademicYears_Status",
                table: "AcademicYears");

        }
    }
}
