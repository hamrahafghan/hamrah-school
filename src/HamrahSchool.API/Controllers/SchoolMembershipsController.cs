using System.Security.Claims;
using HamrahSchool.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamrahSchool.API.Controllers;

[ApiController]
[Authorize]
[Route("api/schools/{schoolId:guid}/memberships")]
public sealed class SchoolMembershipsController : ControllerBase
{
    private readonly SchoolMembershipService _service;

    public SchoolMembershipsController(
        SchoolMembershipService service)
    {
        _service = service;
    }

    private Guid GetActorUserId()
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var actorUserId))
            throw new UnauthorizedAccessException(
                "شناسه حساب کاربری معتبر نیست.");

        return actorUserId;
    }

    private IActionResult HandleException(Exception exception)
    {
        return exception switch
        {
            UnauthorizedAccessException =>
                Forbid(),

            KeyNotFoundException =>
                NotFound(new { message = exception.Message }),

            ArgumentException =>
                BadRequest(new { message = exception.Message }),

            InvalidOperationException =>
                Conflict(new { message = exception.Message }),

            _ => throw exception
        };
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetAllAsync(
                schoolId,
                GetActorUserId(),
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpGet("{membershipId:guid}")]
    public async Task<IActionResult> GetById(
        Guid schoolId,
        Guid membershipId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetByIdAsync(
                schoolId,
                membershipId,
                GetActorUserId(),
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        Guid schoolId,
        [FromBody] CreateSchoolMembershipRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateAsync(
                schoolId,
                GetActorUserId(),
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new
                {
                    schoolId,
                    membershipId = result.Id
                },
                result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPatch("{membershipId:guid}/status")]
    public async Task<IActionResult> ChangeStatus(
        Guid schoolId,
        Guid membershipId,
        [FromBody] ChangeSchoolMembershipStatusRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.ChangeStatusAsync(
                schoolId,
                membershipId,
                GetActorUserId(),
                request,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("{membershipId:guid}/roles")]
    public async Task<IActionResult> AssignRole(
        Guid schoolId,
        Guid membershipId,
        [FromBody] ChangeMembershipRoleRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.AssignRoleAsync(
                schoolId,
                membershipId,
                GetActorUserId(),
                request,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpDelete("{membershipId:guid}/roles/{roleName}")]
    public async Task<IActionResult> RevokeRole(
        Guid schoolId,
        Guid membershipId,
        string roleName,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.RevokeRoleAsync(
                schoolId,
                membershipId,
                GetActorUserId(),
                roleName,
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpGet("{membershipId:guid}/history")]
    public async Task<IActionResult> GetHistory(
        Guid schoolId,
        Guid membershipId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetHistoryAsync(
                schoolId,
                membershipId,
                GetActorUserId(),
                cancellationToken);

            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}