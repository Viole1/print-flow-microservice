using Microsoft.AspNetCore.Mvc;
using PrintFlow.Catalog.Application;

namespace PrintFlow.Catalog.Controllers;

[ApiController]
[Route("api/v1/catalog")]
public sealed class CatalogController(CatalogAppService catalogAppService) : ControllerBase
{
    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<ProductSummaryDto>>> GetProducts(CancellationToken ct)
    {
        return Ok(await catalogAppService.GetProductsAsync(ct));
    }

    [HttpGet("products/{productId:guid}/configuration")]
    public async Task<ActionResult<ProductConfigurationDto>> GetProductConfiguration(Guid productId, CancellationToken ct)
    {
        return Ok(await catalogAppService.GetProductConfigurationAsync(productId, ct));
    }
}
