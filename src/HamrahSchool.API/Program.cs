using HamrahSchool.API.Services;
using HamrahSchool.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers();

builder.Services.AddScoped<TeacherService>();

// OpenAPI
builder.Services.AddOpenApi();

// Database directory
var databaseDirectory = Path.Combine(
    builder.Environment.ContentRootPath,
    "Data"
);

Directory.CreateDirectory(databaseDirectory);

// SQLite connection
var configuredConnectionString =
    builder.Configuration.GetConnectionString("SchoolDatabase")
    ?? throw new InvalidOperationException(
        "SchoolDatabase connection string is missing."
    );

var sqliteConnection = new SqliteConnectionStringBuilder(
    configuredConnectionString
);

if (!Path.IsPathRooted(sqliteConnection.DataSource))
{
    sqliteConnection.DataSource = Path.Combine(
        builder.Environment.ContentRootPath,
        sqliteConnection.DataSource
    );
}

builder.Services.AddDbContext<SchoolDbContext>(options =>
    options.UseSqlite(sqliteConnection.ConnectionString)
);

builder.Services.AddScoped<AcademicYearProcessor>();
builder.Services.AddHostedService<AcademicYearAutomationService>();

var app = builder.Build();

// ثبت اطلاعات اولیه نصاب درسی
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<SchoolDbContext>();

    await SchoolDataSeeder.SeedAsync(db);
}

// HTTP pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
