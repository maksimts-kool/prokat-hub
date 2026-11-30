using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProkatHub.Api.Auth;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Services;

namespace ProkatHub.Api.Controllers;

/// <summary>Accounts, for staff looking up a customer's contact details and rentals.</summary>
[ApiController]
[Route("api/users")]
[Produces("application/json")]
[Authorize(Policy = Policies.StaffDesk)]
public sealed class UsersController(IUserService users) : ControllerBase
{
    /// <summary>All accounts, newest first (Staff, Admin).</summary>
    /// <remarks>
    /// <c>search</c> matches part of the name, email or phone number; <c>role</c> keeps one role, e.g. <c>Customer</c>.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<UserSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<UserSummaryDto>>> GetPage(
        [FromQuery] UserListQuery query, CancellationToken cancellationToken) =>
        Ok(await users.GetPageAsync(query, cancellationToken));

    /// <summary>One account's personal details and all of its rentals, newest first (Staff, Admin).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await users.GetProfileAsync(id, cancellationToken));
}
