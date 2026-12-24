using HamrahSchool.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        var user = await _userManager.FindByNameAsync(
            request.UserName);

        if (user is null || !user.IsActive)
        {
            return Unauthorized(new
            {
                message = "نام کاربری یا رمز عبور نادرست است."
            });
        }

        var result = await _signInManager.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                message = "نام کاربری یا رمز عبور نادرست است."
            });
        }

        return Ok(new
        {
            authenticated = true,
            userId = user.Id,
            userName = user.UserName
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user is null || !user.IsActive)
            return Unauthorized();

        var isSystemAdmin = await _userManager.IsInRoleAsync(
            user,
            RoleNames.SystemAdmin);

        return Ok(new
        {
            userId = user.Id,
            userName = user.UserName,
            isSystemAdmin
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return Ok(new
        {
            authenticated = false
        });
    }

    public sealed record LoginRequest(
        [Required]
        string UserName,

        [Required]
        string Password);
}
