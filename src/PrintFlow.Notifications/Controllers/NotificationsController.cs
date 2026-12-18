using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Notifications.Application;

namespace PrintFlow.Notifications.Controllers;

/// <summary>Customer notification inbox (spec FR-08, section 8 `/notifications*`).</summary>
[ApiController]
[Authorize(Roles = Roles.Customer)]
[Route("api/v1/notifications")]
public sealed class NotificationsController(NotificationAppService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        return Ok(await notifications.ListAsync(UserId, page, pageSize, ct));
    }

    [HttpPost("{notificationId:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken ct)
    {
        await notifications.MarkReadAsync(UserId, notificationId, ct);
        return NoContent();
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
