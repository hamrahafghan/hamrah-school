using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class BindClassSectionsToCurriculumPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "ClassSections"
                ADD COLUMN "CurriculumPlanId" TEXT NULL
                    CONSTRAINT "FK_ClassSections_CurriculumPlans_CurriculumPlanId"
                    REFERENCES "CurriculumPlans" ("Id")
                    ON DELETE RESTRICT;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ClassSections_CurriculumPlanId",
                table: "ClassSections",
                column: "CurriculumPlanId");

            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_ClassSections_CurriculumPlanScope_Insert"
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

                CREATE TRIGGER "TR_ClassSections_CurriculumPlanScope_Update"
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

                CREATE TRIGGER "TR_CurriculumPlans_PreserveClassSectionScope"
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
                """);

            migrationBuilder.Sql("""
                UPDATE "ClassSections" AS section
                SET "CurriculumPlanId" = (
                    SELECT plan."Id"
                    FROM "CurriculumPlans" AS plan
                    JOIN "AcademicYears" AS year
                        ON year."Id" = section."AcademicYearId"
                    WHERE plan."AcademicYearId" = section."AcademicYearId"
                        AND plan."SchoolId" = year."SchoolId"
                        AND plan."Status" = 2
                        AND (
                            SELECT COUNT(*)
                            FROM "CurriculumPlans" AS candidate
                            WHERE candidate."AcademicYearId" = section."AcademicYearId"
                                AND candidate."SchoolId" = year."SchoolId"
                                AND candidate."Status" = 2
                        ) = 1
                )
                WHERE section."CurriculumPlanId" IS NULL
                    AND EXISTS (
                        SELECT 1
                        FROM "CurriculumPlans" AS plan
                        JOIN "AcademicYears" AS year
                            ON year."Id" = section."AcademicYearId"
                        WHERE plan."AcademicYearId" = section."AcademicYearId"
                            AND plan."SchoolId" = year."SchoolId"
                            AND plan."Status" = 2
                            AND (
                                SELECT COUNT(*)
                                FROM "CurriculumPlans" AS candidate
                                WHERE candidate."AcademicYearId" = section."AcademicYearId"
                                    AND candidate."SchoolId" = year."SchoolId"
                                    AND candidate."Status" = 2
                            ) = 1
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_ClassSections_CurriculumPlanScope_Insert";
                DROP TRIGGER IF EXISTS "TR_ClassSections_CurriculumPlanScope_Update";
                DROP TRIGGER IF EXISTS "TR_CurriculumPlans_PreserveClassSectionScope";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ClassSections_CurriculumPlans_CurriculumPlanId",
                table: "ClassSections");

            migrationBuilder.DropIndex(
                name: "IX_ClassSections_CurriculumPlanId",
                table: "ClassSections");

            migrationBuilder.DropColumn(
                name: "CurriculumPlanId",
                table: "ClassSections");
        }
    }
}
