using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentSchoolRecordStatusHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudentSchoolRecordStatusHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentSchoolRecordId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PreviousStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    NewStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentSchoolRecordStatusHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentSchoolRecordStatusHistories_StudentSchoolRecords_StudentSchoolRecordId",
                        column: x => x.StudentSchoolRecordId,
                        principalTable: "StudentSchoolRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentSchoolRecordStatusHistories_Record_ChangedAtUtc",
                table: "StudentSchoolRecordStatusHistories",
                columns: new[] { "StudentSchoolRecordId", "ChangedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentSchoolRecordStatusHistories");
        }
    }
}
