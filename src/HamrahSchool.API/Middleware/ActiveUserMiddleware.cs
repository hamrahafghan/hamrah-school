using System.Security.Claims;
using HamrahSchool.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Middleware;

public sealed class ActiveUserMiddleware
{
    private readonly RequestDelegate _next;

    public ActiveUserMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        SchoolDbContext db)
    {
        // درخواست‌های ناشناس از این بررسی عبور می‌کنند.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        // شناسه کاربر از هویت احراز‌شده خوانده می‌شود،
        // نه از هدرهای ارسالی درخواست.
        var userIdValue =
            context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("sub");

        // اگر شناسه معتبر موجود نباشد، دسترسی رد می‌شود.
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            context.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            return;
        }

        // وضعیت حساب در هر درخواست از دیتابیس بررسی می‌شود.
        var isActive = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => (bool?)user.IsActive)
            .SingleOrDefaultAsync(context.RequestAborted);

        // حساب حذف‌شده یا غیرفعال اجازه ادامه درخواست ندارد.
        if (isActive != true)
        {
            context.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            return;
        }

        await _next(context);
    }
}
