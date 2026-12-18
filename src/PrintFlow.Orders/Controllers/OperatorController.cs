using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Orders.Application;

namespace PrintFlow.Orders.Controllers;

public sealed record OperatorActionRequest(long ExpectedVersion);

public sealed record RequestChangesApiRequest(long ExpectedVersion, string Comment);

/// <summary>
/// Operator workflow (spec section 8 "Оператор"/FR-10/FR-11): queue of non-Draft orders plus
/// the five production-status <see cref="Application.Commands.IOrderCommand"/>s exposed
/// through <see cref="OperatorOrderAppService"/>. All mutating actions require Idempotency-Key.
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Operator)]
[Route("api/v1/operator/orders")]
public sealed class OperatorController(
    OperatorOrderAppService operatorOrders,
    OrderAppService orderAppService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderSummaryDto>>> List(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        return Ok(await operatorOrders.ListAsync(status, page, pageSize, ct));
    }

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult<OrderDto>> Get(Guid orderId, CancellationToken ct)
    {
        return Ok(await operatorOrders.GetAsync(OperatorId, orderId, ct));
    }

    [HttpGet("{orderId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<OrderHistoryEntryDto>>> GetHistory(Guid orderId, CancellationToken ct)
    {
        return Ok(await operatorOrders.GetHistoryAsync(OperatorId, orderId, ct));
    }

    [HttpGet("{orderId:guid}/items/{itemId:guid}/artworks/{artworkId:guid}/content")]
    public async Task<IActionResult> GetArtworkContent(Guid orderId, Guid itemId, Guid artworkId, CancellationToken ct)
    {
        var (content, contentType, fileName) = await orderAppService.GetArtworkContentForOperatorAsync(orderId, itemId, artworkId, ct);
        return File(content, contentType, fileName);
    }

    [HttpPost("{orderId:guid}/accept")]
    public async Task<ActionResult<OrderDto>> Accept(Guid orderId, OperatorActionRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        return Ok(await operatorOrders.AcceptAsync(OperatorId, orderId, request.ExpectedVersion, idempotencyKey, ct));
    }

    [HttpPost("{orderId:guid}/request-changes")]
    public async Task<ActionResult<OrderDto>> RequestChanges(Guid orderId, RequestChangesApiRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        return Ok(await operatorOrders.RequestChangesAsync(OperatorId, orderId, request.ExpectedVersion, request.Comment, idempotencyKey, ct));
    }

    [HttpPost("{orderId:guid}/start-production")]
    public async Task<ActionResult<OrderDto>> StartProduction(Guid orderId, OperatorActionRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        return Ok(await operatorOrders.StartProductionAsync(OperatorId, orderId, request.ExpectedVersion, idempotencyKey, ct));
    }

    [HttpPost("{orderId:guid}/mark-ready")]
    public async Task<ActionResult<OrderDto>> MarkReady(Guid orderId, OperatorActionRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        return Ok(await operatorOrders.MarkReadyAsync(OperatorId, orderId, request.ExpectedVersion, idempotencyKey, ct));
    }

    [HttpPost("{orderId:guid}/complete")]
    public async Task<ActionResult<OrderDto>> Complete(Guid orderId, OperatorActionRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        return Ok(await operatorOrders.CompleteAsync(OperatorId, orderId, request.ExpectedVersion, idempotencyKey, ct));
    }

    private string RequireIdempotencyKey()
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var values) || string.IsNullOrWhiteSpace(values.ToString()))
        {
            throw ProblemException.BadRequest(
                "IDEMPOTENCY_KEY_REQUIRED", "The 'Idempotency-Key' header is required for this operation.");
        }
        return values.ToString();
    }

    private Guid OperatorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

