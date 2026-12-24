using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSingleApprovedCurriculumPerYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "CurriculumApprovalMigrationGuard" (
                    "Valid" INTEGER NOT NULL CHECK ("Valid" = 1)
                );
                INSERT INTO "CurriculumApprovalMigrationGuard" ("Valid")
                SELECT CASE WHEN EXISTS (
                    SELECT 1
                    FROM "CurriculumPlans"
                    WHERE "IsApproved" = 1
                    GROUP BY "EffectiveFromAcademicYear"
                    HAVING COUNT(*) > 1
                ) THEN 0 ELSE 1 END;
                DROP TABLE "CurriculumApprovalMigrationGuard";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear_Approved",
                table: "CurriculumPlans",
                column: "EffectiveFromAcademicYear",
                unique: true,
                filter: "\"IsApproved\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CurriculumPlans_EffectiveFromAcademicYear_Approved",
                table: "CurriculumPlans");
        }
    }
}
