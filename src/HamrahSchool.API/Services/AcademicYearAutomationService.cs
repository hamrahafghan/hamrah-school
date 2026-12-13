using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class AcademicYearAutomationService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AcademicYearAutomationService> _logger;

    private static readonly TimeZoneInfo AfghanistanTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");

    public AcademicYearAutomationService(
        IServiceScopeFactory scopeFactory,
        ILogger<AcademicYearAutomationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Academic Year Automation Service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessAcademicYearsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Error while processing academic years.");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromMinutes(1),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "Academic Year Automation Service stopped.");
    }

    private async Task ProcessAcademicYearsAsync(
        CancellationToken cancellationToken)
    {
        var afghanistanNow =
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                AfghanistanTimeZone);

        var today = DateOnly.FromDateTime(afghanistanNow);

        List<Guid> schoolIds;

        // دریافت شناسه مکاتب فعال
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            schoolIds = await db.Schools
                .Where(s => s.IsActive)
                .Select(s => s.Id)
                .ToListAsync(cancellationToken);
        }

        // پردازش مستقل هر مکتب
        foreach (var schoolId in schoolIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var scope = _scopeFactory.CreateScope();

            var db = scope.ServiceProvider
                .GetRequiredService<SchoolDbContext>();

            var processor = scope.ServiceProvider
                .GetRequiredService<AcademicYearProcessor>();

            await processor.ProcessSchoolAsync(
                db,
                schoolId,
                today,
                cancellationToken);
        }
    }
}
