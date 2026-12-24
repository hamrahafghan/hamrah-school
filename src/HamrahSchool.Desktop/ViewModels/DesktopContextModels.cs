using System;

namespace HamrahSchool.Desktop.ViewModels;

public sealed record SchoolOption(
    Guid Id,
    string Name,
    bool IsActive);

public sealed record AcademicYearOption(
    Guid Id,
    Guid SchoolId,
    string Name,
    bool IsActive);
