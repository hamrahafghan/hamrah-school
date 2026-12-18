using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace HamrahSchool.API.Middleware;

public sealed class SqliteConstraintExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SqliteConstraintExceptionMiddleware> _logger;

    public SqliteConstraintExceptionMiddleware(
        RequestDelegate next,
        ILogger<SqliteConstraintExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DbUpdateException exception)
            when (IsUniqueConstraintViolation(exception))
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            _logger.LogWarning(
                exception,
                "SQLite unique or primary-key constraint violation. Path: {Path}",
                context.Request.Path);

            context.Response.Clear();

            context.Response.StatusCode =
                StatusCodes.Status409Conflict;

            context.Response.ContentType =
                "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "تعارض در اطلاعات ثبت‌شده",
                Detail = "رکوردی با همین مشخصات قبلاً ثبت شده است.",
                Instance = context.Request.Path
            };

            problem.Extensions["traceId"] =
                context.TraceIdentifier;

            await JsonSerializer.SerializeAsync(
                context.Response.Body,
                problem,
                cancellationToken: context.RequestAborted);
        }
    }

    private static bool IsUniqueConstraintViolation(
        DbUpdateException exception)
    {
        for (
            Exception? current = exception;
            current is not null;
            current = current.InnerException)
        {
            if (current is not SqliteException sqliteException)
            {
                continue;
            }

            if (sqliteException.SqliteExtendedErrorCode is 1555 or 2067)
            {
                return true;
            }
        }

        return false;
    }
}