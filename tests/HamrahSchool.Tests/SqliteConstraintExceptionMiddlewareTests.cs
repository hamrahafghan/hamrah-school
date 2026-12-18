using System.Net;
using System.Text.Json;
using HamrahSchool.API.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HamrahSchool.Tests;

public sealed class SqliteConstraintExceptionMiddlewareTests
{
    [Fact]
    public async Task UniqueConstraintViolation_ReturnsConflict()
    {
        var exception = await CreateUniqueConstraintExceptionAsync();

        var middleware = CreateMiddleware(exception);

        var context = CreateHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal(
            (int)HttpStatusCode.Conflict,
            context.Response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            context.Response.ContentType);

        context.Response.Body.Position = 0;

        using var problem = await JsonDocument.ParseAsync(
            context.Response.Body);

        Assert.Equal(
            409,
            problem.RootElement
                .GetProperty("status")
                .GetInt32());
    }

    [Fact]
    public async Task UniqueConstraintViolation_DoesNotExposeDatabaseDetails()
    {
        var exception = await CreateUniqueConstraintExceptionAsync();

        var middleware = CreateMiddleware(exception);

        var context = CreateHttpContext();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;

        using var problem = await JsonDocument.ParseAsync(
            context.Response.Body);

        var root = problem.RootElement;

        Assert.Equal(
            "تعارض در اطلاعات ثبت‌شده",
            root.GetProperty("title").GetString());

        Assert.Equal(
            "رکوردی با همین مشخصات قبلاً ثبت شده است.",
            root.GetProperty("detail").GetString());

        var responseBody = root.GetRawText();

        Assert.DoesNotContain(
            "SQLite Error",
            responseBody);

        Assert.DoesNotContain(
            "UNIQUE constraint failed",
            responseBody);
    }

    [Fact]
    public async Task ForeignKeyViolation_IsNotConvertedToConflict()
    {
        var exception =
            await CreateForeignKeyConstraintExceptionAsync();

        var middleware = CreateMiddleware(exception);

        var context = CreateHttpContext();

        var thrownException = await Assert.ThrowsAsync<DbUpdateException>(
            () => middleware.InvokeAsync(context));

        Assert.Same(exception, thrownException);

        Assert.Equal(
            StatusCodes.Status200OK,
            context.Response.StatusCode);
    }

    private static SqliteConstraintExceptionMiddleware CreateMiddleware(
        DbUpdateException exception)
    {
        return new SqliteConstraintExceptionMiddleware(
            _ => Task.FromException(exception),
            NullLogger<SqliteConstraintExceptionMiddleware>.Instance);
    }

    private static DefaultHttpContext CreateHttpContext()
    {
        var context = new DefaultHttpContext();

        context.Response.Body = new MemoryStream();

        context.Request.Path = "/api/test";

        return context;
    }

    private static async Task<DbUpdateException>
        CreateUniqueConstraintExceptionAsync()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:");

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE TestRecords
            (
                Id INTEGER PRIMARY KEY,
                Code TEXT NOT NULL UNIQUE
            );

            INSERT INTO TestRecords (Code)
            VALUES ('TEST-001');
            """;

        await command.ExecuteNonQueryAsync();

        command.CommandText = """
            INSERT INTO TestRecords (Code)
            VALUES ('TEST-001');
            """;

        var sqliteException = await Assert.ThrowsAsync<SqliteException>(
            () => command.ExecuteNonQueryAsync());

        Assert.Equal(
            2067,
            sqliteException.SqliteExtendedErrorCode);

        return new DbUpdateException(
            "Database update failed.",
            sqliteException);
    }

    private static async Task<DbUpdateException>
        CreateForeignKeyConstraintExceptionAsync()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:");

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            PRAGMA foreign_keys = ON;

            CREATE TABLE Parents
            (
                Id INTEGER PRIMARY KEY
            );

            CREATE TABLE Children
            (
                Id INTEGER PRIMARY KEY,
                ParentId INTEGER NOT NULL,
                FOREIGN KEY (ParentId) REFERENCES Parents(Id)
            );
            """;

        await command.ExecuteNonQueryAsync();

        command.CommandText = """
            INSERT INTO Children (ParentId)
            VALUES (999);
            """;

        var sqliteException = await Assert.ThrowsAsync<SqliteException>(
            () => command.ExecuteNonQueryAsync());

        Assert.Equal(
            787,
            sqliteException.SqliteExtendedErrorCode);

        return new DbUpdateException(
            "Database update failed.",
            sqliteException);
    }
}