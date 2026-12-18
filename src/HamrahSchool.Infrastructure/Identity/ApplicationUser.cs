using Microsoft.AspNetCore.Identity;

namespace HamrahSchool.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = true;
}
