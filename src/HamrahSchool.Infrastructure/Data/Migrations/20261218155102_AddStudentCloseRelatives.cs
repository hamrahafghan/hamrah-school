using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentCloseRelatives : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BrotherName",
                table: "Students",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaternalCousinName",
                table: "Students",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaternalUncleName",
                table: "Students",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaternalCousinName",
                table: "Students",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaternalUncleName",
                table: "Students",
                type: "TEXT",
                maxLength: 150,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BrotherName",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "MaternalCousinName",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "MaternalUncleName",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "PaternalCousinName",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "PaternalUncleName",
                table: "Students");
        }
    }
}
