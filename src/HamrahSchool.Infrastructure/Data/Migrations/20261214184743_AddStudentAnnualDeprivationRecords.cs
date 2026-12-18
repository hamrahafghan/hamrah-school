using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentAnnualDeprivationRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudentAnnualDeprivationRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentEnrollmentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IsDeprived = table.Column<bool>(type: "INTEGER", nullable: false),
                    TotalAbsenceDays = table.Column<int>(type: "INTEGER", nullable: false),
                    EffectiveAbsenceDays = table.Column<int>(type: "INTEGER", nullable: false),
                    RuleVersion = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CalculationDetails = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    EvaluatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsFinalized = table.Column<bool>(type: "INTEGER", nullable: false),
                    FinalizedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentAnnualDeprivationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentAnnualDeprivationRecords_StudentEnrollments_StudentEnrollmentId",
                        column: x => x.StudentEnrollmentId,
                        principalTable: "StudentEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_StudentAnnualDeprivationRecords_Enrollment",
                table: "StudentAnnualDeprivationRecords",
                column: "StudentEnrollmentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentAnnualDeprivationRecords");
        }
    }
}
