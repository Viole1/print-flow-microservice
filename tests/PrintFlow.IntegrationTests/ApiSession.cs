using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PrintFlow.Catalog.Application;
using PrintFlow.Identity.Controllers;
using PrintFlow.Orders.Application;
using PrintFlow.Orders.Controllers;

namespace PrintFlow.IntegrationTests;

/// <summary>A cookie-carrying API client with typed helpers for the PrintFlow HTTP contract.</summary>
public sealed class ApiSession(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Minimal PDF: passes the extension, MIME and %PDF- signature checks.
    public static byte[] Pdf(string marker = "v1") =>
        System.Text.Encoding.ASCII.GetBytes($"%PDF-1.4\n% {marker}\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF\n");

    public Guid UserId { get; private set; }

    public string Email { get; private set; } = "";

    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, object? body = null, string? idempotencyKey = null, long? orderVersion = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }
        if (orderVersion is not null)
        {
            request.Headers.Add("X-Order-Version", orderVersion.Value.ToString());
        }

        return await http.SendAsync(request);
    }

    public async Task<T> OkAsync<T>(
        HttpMethod method, string url, object? body = null, string? idempotencyKey = null, long? orderVersion = null)
    {
        using var response = await SendAsync(method, url, body, idempotencyKey, orderVersion);
        return await ReadAsync<T>(response);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Expected success but got {(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    /// <summary>Asserts the status code and the ProblemDetails <c>code</c> extension.</summary>
    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {(int)status} but got {(int)response.StatusCode}: {text}");
        using var doc = JsonDocument.Parse(text);
        Assert.Equal(code, doc.RootElement.GetProperty("code").GetString());
    }

    public async Task RegisterCustomerAsync()
    {
        var email = $"customer-{Guid.NewGuid():N}@example.com";
        var me = await OkAsync<MeResponse>(HttpMethod.Post, "api/v1/auth/register", new RegisterRequest(email, "Passw0rd!", "Test Customer"));
        UserId = me.Id;
        Email = email;
    }

    public async Task LoginOperatorAsync()
    {
        var me = await OkAsync<MeResponse>(HttpMethod.Post, "api/v1/auth/login", new LoginRequest(ApiFixture.OperatorEmail, ApiFixture.OperatorPassword));
        UserId = me.Id;
    }

    public async Task<(ProductConfigurationDto Product, ProductVariantDto Variant, MaterialDto Material, FormatDto Format)> FindVariantAsync(
        string productCode, string materialCode, string? formatCode = null)
    {
        var products = await OkAsync<List<ProductSummaryDto>>(HttpMethod.Get, "api/v1/catalog/products");
        foreach (var summary in products.Where(p => p.Code == productCode))
        {
            var product = await OkAsync<ProductConfigurationDto>(HttpMethod.Get, $"api/v1/catalog/products/{summary.Id}/configuration");
            foreach (var variant in product.Variants)
            {
                var material = product.Materials.First(m => m.Id == variant.MaterialId);
                var format = product.Formats.First(f => f.Id == variant.FormatId);
                if (material.Code == materialCode && (formatCode is null || format.Code == formatCode))
                {
                    return (product, variant, material, format);
                }
            }
        }

        throw new InvalidOperationException($"No variant for {productCode}/{materialCode}/{formatCode}.");
    }

    public Task<OrderDto> GetDraftAsync() => OkAsync<OrderDto>(HttpMethod.Post, "api/v1/orders/draft");

    public Task<OrderDto> AddItemAsync(OrderDto order, Guid variantId, int quantity, int? foldCount = null, params Guid[] serviceIds) =>
        OkAsync<OrderDto>(HttpMethod.Post, $"api/v1/orders/{order.Id}/items",
            new UpsertOrderItemApiRequest(order.Version, variantId, quantity, foldCount, serviceIds));

    public async Task<OrderDto> UploadArtworkAsync(OrderDto order, Guid itemId, string marker = "v1")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Pdf(marker));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "artwork.pdf");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/v1/orders/{order.Id}/items/{itemId}/artworks") { Content = form };
        request.Headers.Add("X-Order-Version", order.Version.ToString());
        using var response = await http.SendAsync(request);
        return await ReadAsync<OrderDto>(response);
    }

    public Task<QuoteDto> QuoteAsync(OrderDto order) =>
        OkAsync<QuoteDto>(HttpMethod.Post, $"api/v1/orders/{order.Id}/quote", new QuoteOrderRequest(order.Version));

    public Task<HttpResponseMessage> SubmitRawAsync(OrderDto order, QuoteDto quote, string key) =>
        SendAsync(HttpMethod.Post, $"api/v1/orders/{order.Id}/submit", new SubmitOrderRequest(quote.QuoteId, order.Version), key);

    public Task<OrderDto> SubmitAsync(OrderDto order, QuoteDto quote, string key) =>
        OkAsync<OrderDto>(HttpMethod.Post, $"api/v1/orders/{order.Id}/submit", new SubmitOrderRequest(quote.QuoteId, order.Version), key);

    /// <summary>Draft with one business card item and artwork, ready to quote and submit.</summary>
    public async Task<OrderDto> CreateReadyDraftAsync()
    {
        var (_, variant, _, _) = await FindVariantAsync("BusinessCard", "Standard");
        var order = await GetDraftAsync();
        order = await AddItemAsync(order, variant.Id, 100);
        return await UploadArtworkAsync(order, order.Items[0].Id);
    }

    public Task<OrderDto> OperatorActionAsync(Guid orderId, string action, long version, string key) =>
        OkAsync<OrderDto>(HttpMethod.Post, $"api/v1/operator/orders/{orderId}/{action}", new OperatorActionRequest(version), key);

    public Task<OrderDto> GetOrderAsync(Guid orderId) => OkAsync<OrderDto>(HttpMethod.Get, $"api/v1/orders/{orderId}");

    public Task<List<OrderHistoryEntryDto>> HistoryAsync(Guid orderId) =>
        OkAsync<List<OrderHistoryEntryDto>>(HttpMethod.Get, $"api/v1/orders/{orderId}/history");

    public static string Key() => Guid.NewGuid().ToString("N");
}
