using System;

namespace HamrahSchool.Desktop.ViewModels;

public sealed class StudentListItemViewModel
{
    public Guid Id { get; }
    public string StudentNumber { get; }
    public string FullName { get; }
    public string FatherName { get; }
    public string GradeName { get; }
    public string SectionName { get; }
    public string Status { get; }

    public StudentListItemViewModel(
        Guid id,
        string studentNumber,
        string fullName,
        string fatherName,
        string gradeName,
        string sectionName,
        string status)
    {
        Id = id;
        StudentNumber = studentNumber;
        FullName = fullName;
        FatherName = fatherName;
        GradeName = gradeName;
        SectionName = sectionName;
        Status = status;
    }
}
