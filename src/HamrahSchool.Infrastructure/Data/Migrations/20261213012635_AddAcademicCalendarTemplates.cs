using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAcademicCalendarTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AcademicCalendarTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ClimateZone = table.Column<int>(type: "INTEGER", nullable: false),
                    TeachingEndOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    OrdinaryExamStartOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    OrdinaryExamEndOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    ResultsEntryOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    ResultsApprovalOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    ConditionalExamStartOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    ConditionalExamEndOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    ClosureOffset = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicCalendarTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcademicCalendarTemplates_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcademicCalendarTemplates_ClimateZone",
                table: "AcademicCalendarTemplates",
                column: "ClimateZone",
                unique: true,
                filter: "\"SchoolId\" IS NULL AND \"IsActive\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicCalendarTemplates_SchoolId",
                table: "AcademicCalendarTemplates",
                column: "SchoolId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicCalendarTemplates_SchoolId_ClimateZone",
                table: "AcademicCalendarTemplates",
                columns: new[] { "SchoolId", "ClimateZone" },
                unique: true,
                filter: "\"SchoolId\" IS NOT NULL AND \"IsActive\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcademicCalendarTemplates");
        }
    }
}
