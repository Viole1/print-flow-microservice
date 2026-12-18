using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Orders.Application;

namespace PrintFlow.Orders.Controllers;

public sealed record UpdateOrderApiRequest(
    long ExpectedVersion,
    bool? IsUrgent,
    string? FulfillmentMethod,
    DeliveryAddressDto? DeliveryAddress,
    string? PromoCode);

public sealed record UpsertOrderItemApiRequest(
    long ExpectedVersion,
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyCollection<Guid>? ServiceOptionIds);

public sealed record QuoteOrderRequest(long ExpectedVersion);

public sealed record SubmitOrderRequest(Guid QuoteId, long ExpectedVersion);

public sealed record ResubmitOrderRequest(long ExpectedVersion);

public sealed record CancelOrderRequest(long ExpectedVersion);

/// <summary>
/// Customer draft-order editing (draft/items/artwork/concurrency) and checkout
/// (quote/submit/cancel via <see cref="CheckoutFacade"/>). Confirmation documents are served by the
/// Documents service behind the same gateway path.
/// </summary>
[ApiController]
[Authorize(Roles = Roles.Customer)]
[Route("api/v1/orders")]
public sealed class OrdersController(OrderAppService orderAppService, CheckoutFacade checkoutFacade) : ControllerBase
{
    [HttpPost("draft")]
    public async Task<ActionResult<OrderDto>> GetOrCreateDraft(CancellationToken ct)
    {
        return Ok(await orderAppService.GetOrCreateDraftAsync(CustomerId, ct));
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderSummaryDto>>> List(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        return Ok(await orderAppService.ListOrdersAsync(CustomerId, status, page, pageSize, ct));
    }

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult<OrderDto>> Get(Guid orderId, CancellationToken ct)
    {
        return Ok(await orderAppService.GetOrderAsync(CustomerId, orderId, ct));
    }

    [HttpGet("{orderId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<OrderHistoryEntryDto>>> GetHistory(Guid orderId, CancellationToken ct)
    {
        return Ok(await orderAppService.GetHistoryAsync(CustomerId, orderId, ct));
    }

    [HttpPatch("{orderId:guid}")]
    public async Task<ActionResult<OrderDto>> Update(Guid orderId, UpdateOrderApiRequest request, CancellationToken ct)
    {
        var dto = new UpdateOrderRequest(request.IsUrgent, request.FulfillmentMethod, request.DeliveryAddress, request.PromoCode);
        return Ok(await orderAppService.UpdateOrderAsync(CustomerId, orderId, request.ExpectedVersion, dto, ct));
    }

    [HttpPost("{orderId:guid}/items")]
    public async Task<ActionResult<OrderDto>> AddItem(Guid orderId, UpsertOrderItemApiRequest request, CancellationToken ct)
    {
        var dto = new UpsertOrderItemRequest(request.VariantId, request.Quantity, request.FoldCount, request.ServiceOptionIds ?? []);
        var result = await orderAppService.AddItemAsync(CustomerId, orderId, request.ExpectedVersion, dto, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{orderId:guid}/items/{itemId:guid}")]
    public async Task<ActionResult<OrderDto>> UpdateItem(Guid orderId, Guid itemId, UpsertOrderItemApiRequest request, CancellationToken ct)
    {
        var dto = new UpsertOrderItemRequest(request.VariantId, request.Quantity, request.FoldCount, request.ServiceOptionIds ?? []);
        return Ok(await orderAppService.UpdateItemAsync(CustomerId, orderId, itemId, request.ExpectedVersion, dto, ct));
    }

    [HttpDelete("{orderId:guid}/items/{itemId:guid}")]
    public async Task<IActionResult> DeleteItem(Guid orderId, Guid itemId, [FromHeader(Name = "X-Order-Version")] long xOrderVersion, CancellationToken ct)
    {
        await orderAppService.DeleteItemAsync(CustomerId, orderId, itemId, xOrderVersion, ct);
        return NoContent();
    }

    [HttpPost("{orderId:guid}/items/{itemId:guid}/artworks")]
    [RequestSizeLimit(ArtworkValidation.MaxSizeBytes)]
    public async Task<ActionResult<OrderDto>> UploadArtwork(
        Guid orderId, Guid itemId, [FromHeader(Name = "X-Order-Version")] long xOrderVersion, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var result = await orderAppService.UploadArtworkAsync(
            CustomerId, orderId, itemId, xOrderVersion, file.FileName, file.ContentType, stream, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{orderId:guid}/items/{itemId:guid}/artworks/{artworkId:guid}/content")]
    public async Task<IActionResult> GetArtworkContent(Guid orderId, Guid itemId, Guid artworkId, CancellationToken ct)
    {
        var (content, contentType, fileName) = await orderAppService.GetArtworkContentAsync(CustomerId, orderId, itemId, artworkId, ct);
        return File(content, contentType, fileName);
    }

    [HttpPost("{orderId:guid}/quote")]
    public async Task<ActionResult<QuoteDto>> CreateQuote(Guid orderId, QuoteOrderRequest request, CancellationToken ct)
    {
        var result = await checkoutFacade.CreateQuoteAsync(CustomerId, orderId, request.ExpectedVersion, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("{orderId:guid}/submit")]
    public async Task<ActionResult<OrderDto>> Submit(Guid orderId, SubmitOrderRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        var result = await checkoutFacade.SubmitAsync(CustomerId, orderId, request.ExpectedVersion, request.QuoteId, idempotencyKey, ct);
        return Ok(result);
    }

    [HttpPost("{orderId:guid}/resubmit")]
    public async Task<ActionResult<OrderDto>> Resubmit(Guid orderId, ResubmitOrderRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        var result = await checkoutFacade.ResubmitAsync(CustomerId, orderId, request.ExpectedVersion, idempotencyKey, ct);
        return Ok(result);
    }

    [HttpPost("{orderId:guid}/cancel")]
    public async Task<ActionResult<OrderDto>> Cancel(Guid orderId, CancelOrderRequest request, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        var result = await checkoutFacade.CancelAsync(CustomerId, orderId, request.ExpectedVersion, idempotencyKey, ct);
        return Ok(result);
    }

    [HttpPost("{orderId:guid}/repeat")]
    public async Task<ActionResult<OrderDto>> Repeat(Guid orderId, CancellationToken ct)
    {
        var idempotencyKey = RequireIdempotencyKey();
        var result = await checkoutFacade.RepeatAsync(CustomerId, orderId, idempotencyKey, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    private string RequireIdempotencyKey()
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var values) || string.IsNullOrWhiteSpace(values.ToString()))
        {
            throw ProblemException.BadRequest("IDEMPOTENCY_KEY_REQUIRED", "The 'Idempotency-Key' header is required for this operation.");
        }
        return values.ToString();
    }

    private Guid CustomerId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
