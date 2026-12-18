using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HamrahSchool.Infrastructure.Data.Migrations
{
    public partial class RedesignStudentRecords : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. ایجاد Unique Index برای ارتباط ترکیبی صنف و سال تعلیمی
            migrationBuilder.CreateIndex(
                name: "AK_ClassSections_Id_AcademicYearId",
                table: "ClassSections",
                columns: new[] { "Id", "AcademicYearId" },
                unique: true);

            // 2. ایجاد جدول پرونده اداری شاگردان
            migrationBuilder.CreateTable(
                name: "StudentSchoolRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentNumber = table.Column<string>(
                        type: "TEXT", maxLength: 30, nullable: false),
                    FoundationNumber = table.Column<string>(
                        type: "TEXT", maxLength: 100, nullable: true),
                    AdmissionDate = table.Column<DateOnly>(
                        type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(
                        type: "TEXT", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(
                        type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentSchoolRecords", x => x.Id);

                    table.ForeignKey(
                        name: "FK_StudentSchoolRecords_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);

                    table.ForeignKey(
                        name: "FK_StudentSchoolRecords_Schools_SchoolId",
                        column: x => x.SchoolId,
                        principalTable: "Schools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // 3. ساخت جدول موقت برای نگاشت ثبت‌نام‌های قدیمی
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE "StudentSchoolRecordMigrationMap"
                (
                    "StudentId" TEXT NOT NULL,
                    "SchoolId" TEXT NOT NULL,
                    "RecordId" TEXT NOT NULL,
                    "StudentNumber" TEXT NOT NULL,
                    "AdmissionDate" TEXT NOT NULL,
                    "CreatedAtUtc" TEXT NOT NULL,
                    PRIMARY KEY ("StudentId", "SchoolId")
                );
                """);

            // 4. ساخت یک پرونده برای هر شاگرد در هر مکتب
            // شماره شاگردی در هر مکتب جداگانه از STD-0001 شروع می‌شود.
            migrationBuilder.Sql(
                """
                INSERT INTO "StudentSchoolRecordMigrationMap"
                (
                    "StudentId",
                    "SchoolId",
                    "RecordId",
                    "StudentNumber",
                    "AdmissionDate",
                    "CreatedAtUtc"
                )
                SELECT
                    grouped."StudentId",
                    grouped."SchoolId",

                    lower(hex(randomblob(4))) || '-' ||
                    lower(hex(randomblob(2))) || '-4' ||
                    substr(lower(hex(randomblob(2))), 2) || '-' ||
                    substr('89ab', abs(random()) % 4 + 1, 1) ||
                    substr(lower(hex(randomblob(2))), 2) || '-' ||
                    lower(hex(randomblob(6))),

                    'STD-' || printf(
                        '%04d',
                        ROW_NUMBER() OVER
                        (
                            PARTITION BY grouped."SchoolId"
                            ORDER BY grouped."CreatedAtUtc", grouped."StudentId"
                        )
                    ),

                    date(grouped."FirstEnrollmentDate"),
                    grouped."CreatedAtUtc"

                FROM
                (
                    SELECT
                        s."Id" AS "StudentId",
                        ay."SchoolId" AS "SchoolId",
                        MIN(e."EnrolledAtUtc") AS "FirstEnrollmentDate",
                        s."CreatedAtUtc" AS "CreatedAtUtc"

                    FROM "StudentEnrollments" e

                    INNER JOIN "Students" s
                        ON s."Id" = e."StudentId"

                    INNER JOIN "ClassSections" cs
                        ON cs."Id" = e."ClassSectionId"

                    INNER JOIN "AcademicYears" ay
                        ON ay."Id" = cs."AcademicYearId"

                    GROUP BY
                        s."Id",
                        ay."SchoolId",
                        s."CreatedAtUtc"
                ) AS grouped;
                """);

            // 5. انتقال شماره اساس و اطلاعات پرونده به جدول جدید
            migrationBuilder.Sql(
                """
                INSERT INTO "StudentSchoolRecords"
                (
                    "Id",
                    "StudentId",
                    "SchoolId",
                    "StudentNumber",
                    "FoundationNumber",
                    "AdmissionDate",
                    "Status",
                    "CreatedAtUtc",
                    "UpdatedAtUtc"
                )
                SELECT
                    m."RecordId",
                    m."StudentId",
                    m."SchoolId",
                    m."StudentNumber",
                    s."FoundationNumber",
                    m."AdmissionDate",
                    1,
                    m."CreatedAtUtc",
                    NULL

                FROM "StudentSchoolRecordMigrationMap" m

                INNER JOIN "Students" s
                    ON s."Id" = m."StudentId";
                """);

            // 6. ایجاد جدول جدید ثبت‌نام‌ها با ساختار صحیح
            migrationBuilder.Sql(
                """
                CREATE TABLE "StudentEnrollments_New"
                (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "StudentSchoolRecordId" TEXT NOT NULL,
                    "AcademicYearId" TEXT NOT NULL,
                    "ClassSectionId" TEXT NOT NULL,
                    "EnrolledAtUtc" TEXT NOT NULL,
                    "EndedAtUtc" TEXT NULL,
                    "Status" INTEGER NOT NULL,

                    CONSTRAINT "FK_StudentEnrollments_StudentSchoolRecords_StudentSchoolRecordId"
                        FOREIGN KEY ("StudentSchoolRecordId")
                        REFERENCES "StudentSchoolRecords" ("Id")
                        ON DELETE RESTRICT,

                    CONSTRAINT "FK_StudentEnrollments_AcademicYears_AcademicYearId"
                        FOREIGN KEY ("AcademicYearId")
                        REFERENCES "AcademicYears" ("Id")
                        ON DELETE RESTRICT,

                    CONSTRAINT "FK_StudentEnrollments_ClassSections_ClassSectionId_AcademicYearId"
                        FOREIGN KEY ("ClassSectionId", "AcademicYearId")
                        REFERENCES "ClassSections" ("Id", "AcademicYearId")
                        ON DELETE RESTRICT
                );
                """);

            // 7. انتقال تمام ثبت‌نام‌های قدیمی بدون تغییر شناسه و تاریخ و وضعیت
            migrationBuilder.Sql(
                """
                INSERT INTO "StudentEnrollments_New"
                (
                    "Id",
                    "StudentSchoolRecordId",
                    "AcademicYearId",
                    "ClassSectionId",
                    "EnrolledAtUtc",
                    "EndedAtUtc",
                    "Status"
                )
                SELECT
                    e."Id",
                    m."RecordId",
                    cs."AcademicYearId",
                    e."ClassSectionId",
                    e."EnrolledAtUtc",
                    e."EndedAtUtc",
                    e."Status"

                FROM "StudentEnrollments" e

                INNER JOIN "ClassSections" cs
                    ON cs."Id" = e."ClassSectionId"

                INNER JOIN "StudentSchoolRecordMigrationMap" m
                    ON m."StudentId" = e."StudentId"
                   AND m."SchoolId" =
                       (
                           SELECT ay."SchoolId"
                           FROM "AcademicYears" ay
                           WHERE ay."Id" = cs."AcademicYearId"
                       );
                """);

            // 8. جایگزینی جدول قدیمی با جدول جدید
            migrationBuilder.DropTable(
                name: "StudentEnrollments");

            migrationBuilder.Sql(
                """
                ALTER TABLE "StudentEnrollments_New"
                RENAME TO "StudentEnrollments";
                """);

            // 9. ایجاد ایندکس‌های جدول ثبت‌نام
            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollments_AcademicYearId",
                table: "StudentEnrollments",
                column: "AcademicYearId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollments_ClassSectionId_AcademicYearId",
                table: "StudentEnrollments",
                columns: new[] { "ClassSectionId", "AcademicYearId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollments_StudentSchoolRecordId",
                table: "StudentEnrollments",
                column: "StudentSchoolRecordId");

            migrationBuilder.CreateIndex(
                name: "UX_StudentEnrollments_Record_AcademicYear",
                table: "StudentEnrollments",
                columns: new[] { "StudentSchoolRecordId", "AcademicYearId" },
                unique: true);

            // 10. ایجاد ایندکس‌های پرونده اداری
            migrationBuilder.CreateIndex(
                name: "IX_StudentSchoolRecords_SchoolId",
                table: "StudentSchoolRecords",
                column: "SchoolId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentSchoolRecords_StudentId",
                table: "StudentSchoolRecords",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "UX_StudentSchoolRecords_School_StudentNumber",
                table: "StudentSchoolRecords",
                columns: new[] { "SchoolId", "StudentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_StudentSchoolRecords_Student_School",
                table: "StudentSchoolRecords",
                columns: new[] { "StudentId", "SchoolId" },
                unique: true);

            // 11. پاک‌سازی جدول موقت
            migrationBuilder.Sql(
                """
                DROP TABLE "StudentSchoolRecordMigrationMap";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 1. ساخت جدول موقت برای بازگرداندن ارتباط شاگرد و ثبت‌نام
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE "StudentEnrollmentRollbackMap"
                (
                    "EnrollmentId" TEXT NOT NULL PRIMARY KEY,
                    "StudentId" TEXT NOT NULL
                );

                INSERT INTO "StudentEnrollmentRollbackMap"
                (
                    "EnrollmentId",
                    "StudentId"
                )
                SELECT
                    e."Id",
                    r."StudentId"
                FROM "StudentEnrollments" e
                INNER JOIN "StudentSchoolRecords" r
                    ON r."Id" = e."StudentSchoolRecordId";
                """);

            // 2. بازگرداندن شماره اساس به جدول Students
            migrationBuilder.Sql(
                """
                UPDATE "Students"
                SET "FoundationNumber" =
                (
                    SELECT r."FoundationNumber"
                    FROM "StudentSchoolRecords" r
                    WHERE r."StudentId" = "Students"."Id"
                    ORDER BY r."CreatedAtUtc"
                    LIMIT 1
                )
                WHERE EXISTS
                (
                    SELECT 1
                    FROM "StudentSchoolRecords" r
                    WHERE r."StudentId" = "Students"."Id"
                );
                """);

            // 3. ساخت جدول ثبت‌نام با ساختار قبلی
            migrationBuilder.Sql(
                """
                CREATE TABLE "StudentEnrollments_Old"
                (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "StudentId" TEXT NOT NULL,
                    "ClassSectionId" TEXT NOT NULL,
                    "EnrolledAtUtc" TEXT NOT NULL,
                    "EndedAtUtc" TEXT NULL,
                    "Status" INTEGER NOT NULL,

                    CONSTRAINT "FK_StudentEnrollments_Students_StudentId"
                        FOREIGN KEY ("StudentId")
                        REFERENCES "Students" ("Id")
                        ON DELETE RESTRICT,

                    CONSTRAINT "FK_StudentEnrollments_ClassSections_ClassSectionId"
                        FOREIGN KEY ("ClassSectionId")
                        REFERENCES "ClassSections" ("Id")
                        ON DELETE RESTRICT
                );

                INSERT INTO "StudentEnrollments_Old"
                (
                    "Id",
                    "StudentId",
                    "ClassSectionId",
                    "EnrolledAtUtc",
                    "EndedAtUtc",
                    "Status"
                )
                SELECT
                    e."Id",
                    m."StudentId",
                    e."ClassSectionId",
                    e."EnrolledAtUtc",
                    e."EndedAtUtc",
                    e."Status"
                FROM "StudentEnrollments" e
                INNER JOIN "StudentEnrollmentRollbackMap" m
                    ON m."EnrollmentId" = e."Id";
                """);

            // 4. جایگزینی جدول جدید با ساختار قبلی
            migrationBuilder.DropTable(
                name: "StudentEnrollments");

            migrationBuilder.Sql(
                """
                ALTER TABLE "StudentEnrollments_Old"
                RENAME TO "StudentEnrollments";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_StudentEnrollments_StudentId",
                table: "StudentEnrollments",
                column: "StudentId",
                unique: true,
                filter: "\"Status\" = 1");

            // 5. حذف ایندکس‌های جدید و پرونده‌های اداری
            migrationBuilder.DropTable(
                name: "StudentSchoolRecords");

            migrationBuilder.DropIndex(
                name: "AK_ClassSections_Id_AcademicYearId",
                table: "ClassSections");

            migrationBuilder.Sql(
                """
                DROP TABLE "StudentEnrollmentRollbackMap";
                """);
        }
    }
}
