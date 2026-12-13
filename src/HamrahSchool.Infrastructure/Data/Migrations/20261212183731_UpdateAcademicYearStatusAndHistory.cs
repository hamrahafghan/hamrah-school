using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAcademicYearStatusAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // حذف ایندکس قدیمی مبتنی بر IsActive
            migrationBuilder.DropIndex(
                name: "UX_AcademicYears_OneActivePerSchool",
                table: "AcademicYears");

            // تغییر نام ستون IsActive به Status
            migrationBuilder.RenameColumn(
                name: "IsActive",
                table: "AcademicYears",
                newName: "Status");

            // تبدیل مقادیر وضعیت قدیمی به وضعیت جدید
            // IsActive = 1  --> Active = 2
            // IsActive = 0  --> Upcoming = 1
            migrationBuilder.Sql("""
                UPDATE "AcademicYears"
                SET "Status" = CASE
                    WHEN "Status" = 1 THEN 2
                    ELSE 1
                END;
                """);

            // تاریخ پایان تدریس
            migrationBuilder.AddColumn<DateOnly>(
                name: "TeachingEndDate",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // تاریخ شروع امتحان عادی
            migrationBuilder.AddColumn<DateOnly>(
                name: "OrdinaryExamStartDate",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // تاریخ پایان امتحان عادی
            migrationBuilder.AddColumn<DateOnly>(
                name: "OrdinaryExamEndDate",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // آخرین مهلت ثبت نتایج
            migrationBuilder.AddColumn<DateOnly>(
                name: "ResultsEntryDeadline",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // آخرین مهلت تأیید نتایج
            migrationBuilder.AddColumn<DateOnly>(
                name: "ResultsApprovalDeadline",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // تاریخ شروع امتحان مشروط
            migrationBuilder.AddColumn<DateOnly>(
                name: "ConditionalExamStartDate",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // تاریخ پایان امتحان مشروط
            migrationBuilder.AddColumn<DateOnly>(
                name: "ConditionalExamEndDate",
                table: "AcademicYears",
                type: "TEXT",
                nullable: true);

            // ایجاد جدول تاریخچه تغییر وضعیت سال تعلیمی
            migrationBuilder.CreateTable(
                name: "AcademicYearStatusHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(
                        type: "TEXT",
                        nullable: false),

                    AcademicYearId = table.Column<Guid>(
                        type: "TEXT",
                        nullable: false),

                    PreviousStatus = table.Column<int>(
                        type: "INTEGER",
                        nullable: true),

                    NewStatus = table.Column<int>(
                        type: "INTEGER",
                        nullable: false),

                    ChangedAtUtc = table.Column<DateTime>(
                        type: "TEXT",
                        nullable: false),

                    Reason = table.Column<string>(
                        type: "TEXT",
                        maxLength: 500,
                        nullable: false),

                    ChangedByUserId = table.Column<Guid>(
                        type: "TEXT",
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_AcademicYearStatusHistories",
                        x => x.Id);

                    table.ForeignKey(
                        name: "FK_AcademicYearStatusHistories_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // ایجاد ایندکس یکتای سال فعال برای هر مکتب
            // Status = 2 یعنی Active
            migrationBuilder.CreateIndex(
                name: "UX_AcademicYears_OneActivePerSchool",
                table: "AcademicYears",
                column: "SchoolId",
                unique: true,
                filter: "\"Status\" = 2");

            // ایندکس تاریخچه وضعیت سال تعلیمی
            migrationBuilder.CreateIndex(
                name: "IX_AcademicYearStatusHistories_AcademicYearId_ChangedAtUtc",
                table: "AcademicYearStatusHistories",
                columns: new[]
                {
                    "AcademicYearId",
                    "ChangedAtUtc"
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // حذف جدول تاریخچه
            migrationBuilder.DropTable(
                name: "AcademicYearStatusHistories");

            // حذف ایندکس جدید
            migrationBuilder.DropIndex(
                name: "UX_AcademicYears_OneActivePerSchool",
                table: "AcademicYears");

            // حذف تاریخ‌های آموزشی جدید
            migrationBuilder.DropColumn(
                name: "TeachingEndDate",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "OrdinaryExamStartDate",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "OrdinaryExamEndDate",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "ResultsEntryDeadline",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "ResultsApprovalDeadline",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "ConditionalExamStartDate",
                table: "AcademicYears");

            migrationBuilder.DropColumn(
                name: "ConditionalExamEndDate",
                table: "AcademicYears");

            // تبدیل وضعیت جدید به ساختار قدیمی
            // Active = 2 --> IsActive = 1
            // سایر وضعیت‌ها --> IsActive = 0
            migrationBuilder.Sql("""
                UPDATE "AcademicYears"
                SET "Status" = CASE
                    WHEN "Status" = 2 THEN 1
                    ELSE 0
                END;
                """);

            // بازگرداندن نام ستون
            migrationBuilder.RenameColumn(
                name: "Status",
                table: "AcademicYears",
                newName: "IsActive");

            // بازسازی ایندکس قدیمی
            migrationBuilder.CreateIndex(
                name: "UX_AcademicYears_OneActivePerSchool",
                table: "AcademicYears",
                column: "SchoolId",
                unique: true,
                filter: "\"IsActive\" = 1");
        }
    }
}