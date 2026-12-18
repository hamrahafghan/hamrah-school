using Microsoft.AspNetCore.Identity;

namespace HamrahSchool.Infrastructure.Identity;

public static class RoleSeeder
{
    public static async Task SeedAsync(
        RoleManager<ApplicationRole> roleManager)
    {
        foreach (var roleName in RoleNames.AllRoles)
        {
            var exists = await roleManager.RoleExistsAsync(roleName);

            if (exists)
            {
                continue;
            }

            var role = new ApplicationRole(roleName);

            var result = await roleManager.CreateAsync(role);

            if (!result.Succeeded)
            {
                var errors = string.Join(
                    "; ",
                    result.Errors.Select(error => error.Description)
                );

                throw new InvalidOperationException(
                    $"Could not create role '{roleName}': {errors}"
                );
            }
        }
    }
}
