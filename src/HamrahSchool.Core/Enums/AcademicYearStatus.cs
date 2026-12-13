namespace HamrahSchool.Core.Enums;

public enum AcademicYearStatus
{
    // سال آینده و منتظر شروع یا فعال‌سازی
    Upcoming = 1,

    // سال فعال مکتب
    Active = 2,

    // سالی که رسماً بسته شده است
    Closed = 3,

    // سالی که با فعال‌سازی سال دیگری جایگزین شده است
    Superseded = 4
}