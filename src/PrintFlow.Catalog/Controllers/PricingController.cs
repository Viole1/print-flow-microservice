using Microsoft.AspNetCore.Mvc;
using PrintFlow.Catalog.Application;

namespace PrintFlow.Catalog.Controllers;

public sealed record PricingPreviewRequest(
    Guid VariantId,
    int Quantity,
    int? FoldCount,
    IReadOnlyCollection<Guid>? ServiceOptionIds);

[ApiController]
[Route("api/v1/pricing")]
public sealed class PricingController(PricingAppService pricingAppService) : ControllerBase
{
    [HttpPost("preview")]
    public async Task<ActionResult<PreviewPricingResponse>> Preview(PricingPreviewRequest request, CancellationToken ct)
    {
        var buildRequest = new BuildConfigurationRequest(
            request.VariantId,
            request.Quantity,
            request.FoldCount,
            request.ServiceOptionIds ?? []);

        return Ok(await pricingAppService.PreviewAsync(buildRequest, ct));
    }
}
