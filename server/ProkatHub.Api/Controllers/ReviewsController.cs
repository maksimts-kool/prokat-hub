using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProkatHub.Api.Auth;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Services;

namespace ProkatHub.Api.Controllers;

[ApiController]
[Produces("application/json")]
public sealed class ReviewsController(IReviewService reviews) : ControllerBase
{
    /// <summary>An item's reviews, newest first, with the average rating.</summary>
    /// <remarks>
    /// Anyone can read reviews. When a customer is signed in, <c>canReview</c> says whether they may write one
    /// (they must have returned the item) and <c>myReview</c> holds their own review, if any.
    /// </remarks>
    [HttpGet("api/items/{itemId:int}/reviews")]
    [AllowAnonymous]
    [ProducesResponseType<ItemReviewsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItemReviewsDto>> GetForItem(int itemId, CancellationToken cancellationToken)
    {
        Guid? viewerId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
        return Ok(await reviews.GetForItemAsync(itemId, viewerId, User.IsInRole(Roles.Customer), cancellationToken));
    }

    /// <summary>Writes or edits the signed-in customer's review of an item (Customer).</summary>
    /// <remarks>
    /// A customer can review an item only after they have rented and returned it (403 otherwise).
    /// Each customer has one review per item; sending it again replaces the rating and comment.
    /// </remarks>
    [HttpPut("api/items/{itemId:int}/reviews/mine")]
    [Authorize(Policy = Policies.Customer)]
    [ProducesResponseType<ReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewDto>> SaveMine(
        int itemId, SaveReviewRequest request, CancellationToken cancellationToken) =>
        Ok(await reviews.SaveAsync(itemId, User.GetUserId(), request, cancellationToken));

    /// <summary>Deletes a review (its author, Staff or Admin).</summary>
    [HttpDelete("api/reviews/{id:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var isStaff = User.IsInRole(Roles.Staff) || User.IsInRole(Roles.Admin);
        await reviews.DeleteAsync(id, User.GetUserId(), isStaff, cancellationToken);
        return NoContent();
    }
}
