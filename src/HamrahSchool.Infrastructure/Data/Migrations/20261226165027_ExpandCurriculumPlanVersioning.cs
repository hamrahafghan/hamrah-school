using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandCurriculumPlanVersioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear_Approved",
                table: "CurriculumPlans");

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicYearId",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CopiedFromPlanId",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PreviousVersionPlanId",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAtUtc",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SchoolId",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "CurriculumPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAtUtc",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SupersededAtUtc",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersededByPlanId",
                table: "CurriculumPlans",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VersionNumber",
                table: "CurriculumPlans",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AcademicYears_SchoolId_Id",
                table: "AcademicYears",
                columns: new[] { "SchoolId", "Id" });

            migrationBuilder.CreateTable(
                name: "CurriculumPlanAuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "TEXT", nullable: false),
                    VersionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    EventType = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ActorId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CorrelationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BeforeHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    AfterHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ChangeSetJson = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumPlanAuditEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CurriculumPlanAuditEvents_CurriculumPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "CurriculumPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_CopiedFromPlanId",
                table: "CurriculumPlans",
                column: "CopiedFromPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_PreviousVersionPlanId",
                table: "CurriculumPlans",
                column: "PreviousVersionPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_SupersededByPlanId",
                table: "CurriculumPlans",
                column: "SupersededByPlanId");

            migrationBuilder.CreateIndex(
                name: "UX_CurriculumPlans_OneApprovedPerSchoolYear",
                table: "CurriculumPlans",
                columns: new[] { "SchoolId", "AcademicYearId" },
                unique: true,
                filter: "\"Status\" = 2 AND \"SchoolId\" IS NOT NULL AND \"AcademicYearId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_CurriculumPlans_School_Year_Version",
                table: "CurriculumPlans",
                columns: new[] { "SchoolId", "AcademicYearId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlanAuditEvents_Correlation",
                table: "CurriculumPlanAuditEvents",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlanAuditEvents_Plan_Occurred",
                table: "CurriculumPlanAuditEvents",
                columns: new[] { "PlanId", "OccurredAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlans_AcademicYears_SchoolId_AcademicYearId",
                table: "CurriculumPlans",
                columns: new[] { "SchoolId", "AcademicYearId" },
                principalTable: "AcademicYears",
                principalColumns: new[] { "SchoolId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_CopiedFromPlanId",
                table: "CurriculumPlans",
                column: "CopiedFromPlanId",
                principalTable: "CurriculumPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_PreviousVersionPlanId",
                table: "CurriculumPlans",
                column: "PreviousVersionPlanId",
                principalTable: "CurriculumPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_SupersededByPlanId",
                table: "CurriculumPlans",
                column: "SupersededByPlanId",
                principalTable: "CurriculumPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CurriculumPlans_Schools_SchoolId",
                table: "CurriculumPlans",
                column: "SchoolId",
                principalTable: "Schools",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlans_AcademicYears_SchoolId_AcademicYearId",
                table: "CurriculumPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_CopiedFromPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_PreviousVersionPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlans_CurriculumPlans_SupersededByPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_CurriculumPlans_Schools_SchoolId",
                table: "CurriculumPlans");

            migrationBuilder.DropTable(
                name: "CurriculumPlanAuditEvents");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_CopiedFromPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_PreviousVersionPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_SupersededByPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "UX_CurriculumPlans_OneApprovedPerSchoolYear",
                table: "CurriculumPlans");

            migrationBuilder.DropIndex(
                name: "UX_CurriculumPlans_School_Year_Version",
                table: "CurriculumPlans");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AcademicYears_SchoolId_Id",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "AcademicYearId",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "CopiedFromPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "PreviousVersionPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "RejectedAtUtc",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "SchoolId",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "SubmittedAtUtc",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "SupersededAtUtc",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "SupersededByPlanId",
                table: "CurriculumPlans");

            migrationBuilder.DropColumn(
                name: "VersionNumber",
                table: "CurriculumPlans");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear",
                table: "CurriculumPlans",
                column: "EffectiveFromAcademicYear");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear_Approved",
                table: "CurriculumPlans",
                column: "EffectiveFromAcademicYear",
                unique: true,
                filter: "\"IsApproved\" = 1");
        }
    }
}
