using HamrahSchool.Core.Entities;
using HamrahSchool.Core.Enums;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class AcademicYearProcessor
{
    private readonly ILogger<AcademicYearProcessor> _logger;

    public AcademicYearProcessor(
        ILogger<AcademicYearProcessor> logger)
    {
        _logger = logger;
    }

    public async Task ProcessSchoolAsync(
        SchoolDbContext db,
        Guid schoolId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        var academicYears = await db.AcademicYears
            .Where(a => a.SchoolId == schoolId)
            .OrderBy(a => a.StartDate)
            .ToListAsync(cancellationToken);

        var activeYear = academicYears
            .SingleOrDefault(
                a => a.Status == AcademicYearStatus.Active);

        // مرحله اول: بستن سال فعال پس از آخرین روز اعتبار
        if (activeYear != null &&
            today > activeYear.ClosureDate)
        {
            var previousStatus = activeYear.Status;

            activeYear.Close();

            db.AcademicYearStatusHistories.Add(
                new AcademicYearStatusHistory(
                    activeYear.Id,
                    previousStatus,
                    activeYear.Status,
                    "بسته‌شدن خودکار سال تعلیمی پس از پایان آخرین روز اعتبار."));

            _logger.LogInformation(
                "Academic year {YearName} closed automatically for school {SchoolId}.",
                activeYear.Name,
                schoolId);

            activeYear = null;
        }

        // مرحله دوم: منقضی‌کردن سال‌هایی که پیش از فعال‌شدن تاریخ‌شان گذشته است
        var expiredYears = academicYears
            .Where(a =>
                a.Status == AcademicYearStatus.Upcoming &&
                today > a.ClosureDate)
            .ToList();

        foreach (var expiredYear in expiredYears)
        {
            var previousStatus = expiredYear.Status;

            expiredYear.Expire();

            db.AcademicYearStatusHistories.Add(
                new AcademicYearStatusHistory(
                    expiredYear.Id,
                    previousStatus,
                    expiredYear.Status,
                    "سال تعلیمی پیش از فعال‌شدن منقضی شد؛ برنامه در محدوده زمانی آن فعال نبود."));

            _logger.LogInformation(
                "Academic year {YearName} expired without activation for school {SchoolId}.",
                expiredYear.Name,
                schoolId);
        }

        // مرحله سوم: یافتن سالی که تاریخ جاری در محدوده آن قرار دارد
        var yearToActivate = academicYears.FirstOrDefault(a =>
            a.Status == AcademicYearStatus.Upcoming &&
            a.StartDate <= today &&
            a.ClosureDate >= today);

        // مرحله چهارم: فعال‌سازی سال مناسب
        if (yearToActivate != null)
        {
            if (activeYear != null)
            {
                var previousStatus = activeYear.Status;

                activeYear.Supersede();

                db.AcademicYearStatusHistories.Add(
                    new AcademicYearStatusHistory(
                        activeYear.Id,
                        previousStatus,
                        activeYear.Status,
                        $"با فعال‌سازی خودکار سال تعلیمی {yearToActivate.Name} جایگزین شد."));
            }

            var selectedPreviousStatus = yearToActivate.Status;

            yearToActivate.Activate();

            db.AcademicYearStatusHistories.Add(
                new AcademicYearStatusHistory(
                    yearToActivate.Id,
                    selectedPreviousStatus,
                    yearToActivate.Status,
                    "فعال‌سازی خودکار سال تعلیمی بر اساس تاریخ شروع و تاریخ جاری افغانستان."));

            _logger.LogInformation(
                "Academic year {YearName} activated automatically for school {SchoolId}.",
                yearToActivate.Name,
                schoolId);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
