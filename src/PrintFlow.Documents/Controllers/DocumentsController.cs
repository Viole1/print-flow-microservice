using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFlow.BuildingBlocks.Security;
using PrintFlow.Documents.Application;

namespace PrintFlow.Documents.Controllers;

/// <summary>
/// Order confirmation documents (FR-13). The gateway routes these two paths here instead of the
/// Orders service; access control is enforced by Orders when this service asks for the order data.
/// </summary>
[ApiController]
public sealed class DocumentsController(DocumentAppService documentAppService) : ControllerBase
{
    [HttpGet("api/v1/orders/{orderId:guid}/documents/{format}")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<IActionResult> GetCustomerDocument(Guid orderId, string format, CancellationToken ct)
    {
        var customerId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var (content, contentType, fileName) = await documentAppService.GetOrCreateDocumentAsync(customerId, orderId, format, ct);
        return File(content, contentType, fileName);
    }

    [HttpGet("api/v1/operator/orders/{orderId:guid}/documents/{format}")]
    [Authorize(Roles = Roles.Operator)]
    public async Task<IActionResult> GetOperatorDocument(Guid orderId, string format, CancellationToken ct)
    {
        var (content, contentType, fileName) = await documentAppService.GetOrCreateDocumentAsync(null, orderId, format, ct);
        return File(content, contentType, fileName);
    }
}
