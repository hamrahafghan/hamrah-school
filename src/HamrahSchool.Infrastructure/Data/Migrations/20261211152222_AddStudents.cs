using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Students",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    FatherName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    BirthYear = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    FatherOccupation = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                    MotherTongue = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    FatherTongue = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    StudentTazkiraNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FatherTazkiraNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FoundationNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FatherEducationLevel = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    HealthStatus = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    PhotoPath = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Students", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Students_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Students_Name",
                table: "Students",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Students_SchoolId",
                table: "Students",
                column: "SchoolId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Students");
        }
    }
}
