using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HamrahSchool.API.Services;

public sealed class UserManagementService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UserManagementService(
        UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<List<UserDto>> GetUsersAsync(
        string? search = null)
    {
        var query = _userManager.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(user =>
                (user.UserName != null &&
                 user.UserName.Contains(search)) ||
                (user.Email != null &&
                 user.Email.Contains(search)) ||
                (user.PhoneNumber != null &&
                 user.PhoneNumber.Contains(search)));
        }

        var users = await query
            .OrderBy(user => user.UserName)
            .ToListAsync();

        return users.Select(MapToDto).ToList();
    }

    public async Task<UserDto> GetUserAsync(Guid userId)
    {
        var user = await FindUserAsync(userId);
        return MapToDto(user);
    }

    public async Task<UserDto> CreateUserAsync(
        CreateUserRequest request)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = request.UserName.Trim(),
            Email = NormalizeOptional(request.Email),
            PhoneNumber = NormalizeOptional(request.PhoneNumber),
            IsActive = true
        };

        var result = await _userManager.CreateAsync(
            user,
            request.Password);

        EnsureSucceeded(result);

        return MapToDto(user);
    }

    public async Task<UserDto> UpdateUserAsync(
        Guid userId,
        UpdateUserRequest request)
    {
        var user = await FindUserAsync(userId);

        var userName = request.UserName.Trim();
        var email = NormalizeOptional(request.Email);
        var phoneNumber = NormalizeOptional(request.PhoneNumber);

        // اعتبارسنجی ایمیل قبل از هرگونه تغییر
        if (email is not null)
        {
            var emailValidator = new EmailAddressAttributeValidator();

            if (!emailValidator.IsValid(email))
            {
                throw new InvalidOperationException(
                    "نشانی ایمیل معتبر نیست.");
            }
        }

        // اعتبارسنجی نام کاربری
        var userNameValidation = await _userManager.UserValidators
            .FirstOrDefault()?
            .ValidateAsync(_userManager, user);

        // مقادیر جدید موقتاً روی موجودیت قرار می‌گیرند
        var oldUserName = user.UserName;
        var oldEmail = user.Email;
        var oldPhoneNumber = user.PhoneNumber;

        user.UserName = userName;
        user.Email = email;
        user.PhoneNumber = phoneNumber;

        var validationResult = IdentityResult.Success;

        foreach (var validator in _userManager.UserValidators)
        {
            validationResult = await validator.ValidateAsync(
                _userManager,
                user);

            if (!validationResult.Succeeded)
                break;
        }

        if (!validationResult.Succeeded)
        {
            user.UserName = oldUserName;
            user.Email = oldEmail;
            user.PhoneNumber = oldPhoneNumber;

            EnsureSucceeded(validationResult);
        }

        var result = await _userManager.UpdateAsync(user);

        EnsureSucceeded(result);

        return MapToDto(user);
    }

    public async Task<UserDto> SetUserStatusAsync(
        Guid actorId,
        Guid userId,
        bool isActive)
    {
        var user = await FindUserAsync(userId);

        if (!isActive)
        {
            if (actorId == userId)
            {
                throw new InvalidOperationException(
                    "مدیر سیستم نمی‌تواند حساب خودش را غیرفعال کند.");
            }

            var isSystemAdmin = await _userManager.IsInRoleAsync(
                user,
                RoleNames.SystemAdmin);

            if (isSystemAdmin)
            {
                var administrators =
                    await _userManager.GetUsersInRoleAsync(
                        RoleNames.SystemAdmin);

                var activeAdministrators = administrators.Count(
                    administrator => administrator.IsActive);

                if (user.IsActive && activeAdministrators <= 1)
                {
                    throw new InvalidOperationException(
                        "غیرفعال‌کردن آخرین مدیر فعال سیستم مجاز نیست.");
                }
            }
        }

        user.IsActive = isActive;

        var result = await _userManager.UpdateAsync(user);

        EnsureSucceeded(result);

        return MapToDto(user);
    }

    public async Task ResetPasswordAsync(
        Guid userId,
        string newPassword)
    {
        var user = await FindUserAsync(userId);

        var token = await _userManager.GeneratePasswordResetTokenAsync(
            user);

        var result = await _userManager.ResetPasswordAsync(
            user,
            token,
            newPassword);

        EnsureSucceeded(result);
    }

    private async Task<ApplicationUser> FindUserAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(
            userId.ToString());

        return user ?? throw new KeyNotFoundException(
            "حساب کاربری موردنظر پیدا نشد.");
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (result.Succeeded)
            return;

        var errors = string.Join(
            "؛ ",
            result.Errors.Select(error => error.Description));

        throw new InvalidOperationException(errors);
    }

    private static UserDto MapToDto(ApplicationUser user)
    {
        return new UserDto(
            user.Id,
            user.UserName ?? string.Empty,
            user.Email,
            user.PhoneNumber,
            user.IsActive,
            user.EmailConfirmed,
            user.PhoneNumberConfirmed);
    }
}

public sealed record UserDto(
    Guid Id,
    string UserName,
    string? Email,
    string? PhoneNumber,
    bool IsActive,
    bool EmailConfirmed,
    bool PhoneNumberConfirmed);

public sealed record CreateUserRequest(
    string UserName,
    string Password,
    string? Email,
    string? PhoneNumber);

public sealed record UpdateUserRequest(
    string UserName,
    string? Email,
    string? PhoneNumber);

public sealed record SetUserStatusRequest(
    bool IsActive);

public sealed record ResetUserPasswordRequest(
    string NewPassword);

internal sealed class EmailAddressAttributeValidator
{
    public bool IsValid(string email)
    {
        return System.Net.Mail.MailAddress.TryCreate(
            email,
            out var address)
            && address.Address == email;
    }
}