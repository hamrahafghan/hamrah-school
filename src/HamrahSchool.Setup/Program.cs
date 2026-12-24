using System.Text;
using HamrahSchool.API;
using HamrahSchool.Infrastructure.Data;
using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const string mutexName = "HamrahSchool_FirstSystemAdmin_Bootstrap";

using var mutex = new Mutex(false, mutexName);

var ownsMutex = false;

try
{
    try
    {
        ownsMutex = mutex.WaitOne();
    }
    catch (AbandonedMutexException)
    {
        ownsMutex = true;
    }

    if (!ownsMutex)
    {
        Console.Error.WriteLine(
            "امکان قفل‌کردن عملیات ساخت مدیر سیستم وجود ندارد.");
        return 1;
    }

    var databasePath = DesktopDatabasePath.GetDatabasePath();

    Console.WriteLine("==========================================");
    Console.WriteLine(" HAMRAH SCHOOL - FIRST SYSTEM ADMIN SETUP");
    Console.WriteLine("==========================================");
    Console.WriteLine();
    Console.WriteLine($"Database: {databasePath}");
    Console.WriteLine();

    await using var application = await ApiApplication.BuildAsync(
        Array.Empty<string>(),
        configureBuilder: builder =>
        {
            builder.Environment.EnvironmentName =
                Environments.Production;

            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SchoolDatabase"] =
                        $"Data Source={databasePath}"
                });
        },
        applyMigrations: true,
        enableHttpsRedirection: false);

    await using var scope = application.Services.CreateAsyncScope();

    var services = scope.ServiceProvider;

    var userManager =
        services.GetRequiredService<UserManager<ApplicationUser>>();

    var db =
        services.GetRequiredService<SchoolDbContext>();

    // هیچ حسابی نباید از قبل در دیتابیس وجود داشته باشد.
    if (await userManager.Users.AnyAsync())
    {
        Console.Error.WriteLine(
            "ساخت مدیر نخستین متوقف شد.");

        Console.Error.WriteLine(
            "در این دیتابیس حداقل یک حساب کاربری وجود دارد.");

        Console.Error.WriteLine(
            "این ابزار فقط برای راه‌اندازی اولیه سیستم است.");

        return 1;
    }

    Console.Write("نام کاربری مدیر سیستم: ");
    var userName = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(userName))
    {
        Console.Error.WriteLine("نام کاربری نمی‌تواند خالی باشد.");
        return 1;
    }

    Console.WriteLine();
    Console.Write("رمز عبور: ");
    var password = ReadPassword();

    Console.WriteLine();
    Console.Write("تکرار رمز عبور: ");
    var confirmation = ReadPassword();

    Console.WriteLine();

    if (!string.Equals(password, confirmation, StringComparison.Ordinal))
    {
        Console.Error.WriteLine("رمزهای عبور مطابقت ندارند.");
        return 1;
    }

    // تراکنش و بررسی دوباره برای جلوگیری از ایجاد حساب تکراری.
    await using var transaction =
        await db.Database.BeginTransactionAsync();

    if (await userManager.Users.AnyAsync())
    {
        Console.Error.WriteLine(
            "در جریان عملیات، یک حساب کاربری دیگر ایجاد شده است.");

        Console.Error.WriteLine(
            "عملیات لغو شد.");

        return 1;
    }

    var user = new ApplicationUser
    {
        UserName = userName,
        IsActive = true
    };

    var createResult =
        await userManager.CreateAsync(user, password);

    if (!createResult.Succeeded)
    {
        Console.Error.WriteLine();
        Console.Error.WriteLine("ایجاد حساب کاربری موفق نبود.");

        foreach (var error in createResult.Errors)
        {
            Console.Error.WriteLine(
                $"- {error.Description}");
        }

        return 1;
    }

    var roleResult =
        await userManager.AddToRoleAsync(
            user,
            RoleNames.SystemAdmin);

    if (!roleResult.Succeeded)
    {
        Console.Error.WriteLine();
        Console.Error.WriteLine(
            "اختصاص نقش SystemAdmin موفق نبود.");

        foreach (var error in roleResult.Errors)
        {
            Console.Error.WriteLine(
                $"- {error.Description}");
        }

        return 1;
    }

    await transaction.CommitAsync();

    Console.WriteLine();
    Console.WriteLine("==========================================");
    Console.WriteLine("مدیر سیستم با موفقیت ایجاد شد.");
    Console.WriteLine($"نام کاربری: {user.UserName}");
    Console.WriteLine("نقش: SystemAdmin");
    Console.WriteLine("==========================================");
    Console.WriteLine();
    Console.WriteLine(
        "اکنون می‌توانید برنامه HAMRAH SCHOOL را اجرا کنید.");

    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine("خطا در راه‌اندازی مدیر سیستم:");
    Console.Error.WriteLine(exception.Message);

    return 1;
}
finally
{
    if (ownsMutex)
    {
        mutex.ReleaseMutex();
    }
}

static string ReadPassword()
{
    var password = new StringBuilder();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
        {
            break;
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
            }

            continue;
        }

        if (key.Key == ConsoleKey.C &&
            key.Modifiers.HasFlag(ConsoleModifiers.Control))
        {
            throw new OperationCanceledException(
                "عملیات توسط کاربر لغو شد.");
        }

        if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }

    return password.ToString();
}
