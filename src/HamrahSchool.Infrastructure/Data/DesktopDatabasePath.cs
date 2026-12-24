namespace HamrahSchool.Infrastructure.Data;

public static class DesktopDatabasePath
{
    public static string GetDatabasePath()
    {
        var localApplicationData =
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            throw new InvalidOperationException(
                "مسیر اطلاعات محلی کاربر در سیستم پیدا نشد.");
        }

        var dataDirectory = Path.Combine(
            localApplicationData,
            "Hamrah Afghan Technology",
            "HAMRAH SCHOOL",
            "Data");

        Directory.CreateDirectory(dataDirectory);

        return Path.Combine(dataDirectory, "hamrah-school.db");
    }
}
