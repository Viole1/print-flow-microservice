using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PrintFlow.Catalog.Controllers;
using PrintFlow.Catalog.Infrastructure;
using PrintFlow.Notifications.Application;
using PrintFlow.Orders.Application;
using PrintFlow.Orders.Controllers;

namespace PrintFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class OrderLifecycleTests(ApiFixture fixture)
{
    [Fact]
    public async Task FullScenario_Configuration_To_Completed_With_Document()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var op = fixture.NewSession();
        await op.LoginOperatorAsync();

        var draft = await customer.CreateReadyDraftAsync();
        var quote = await customer.QuoteAsync(draft);
        var submitted = await customer.SubmitAsync(draft, quote, ApiSession.Key());

        Assert.Equal("Submitted", submitted.Status);
        Assert.StartsWith("PF-", submitted.Number);
        Assert.Equal(quote.Total, submitted.Total);

        // The comment is mandatory when an order is returned.
        using (var noComment = await op.SendAsync(
                   HttpMethod.Post, $"api/v1/operator/orders/{submitted.Id}/request-changes",
                   new RequestChangesApiRequest(submitted.Version, ""), ApiSession.Key()))
        {
            await ApiSession.AssertProblemAsync(noComment, HttpStatusCode.BadRequest, "COMMENT_REQUIRED");
        }

        var returned = await op.OkAsync<OrderDto>(
            HttpMethod.Post, $"api/v1/operator/orders/{submitted.Id}/request-changes",
            new RequestChangesApiRequest(submitted.Version, "Please send a bleed-safe file."), ApiSession.Key());
        Assert.Equal("RequiresChanges", returned.Status);

        // Only artwork may change after a return; configuration edits are rejected.
        var item = returned.Items[0];
        using (var edit = await customer.SendAsync(
                   HttpMethod.Put, $"api/v1/orders/{returned.Id}/items/{item.Id}",
                   new UpsertOrderItemApiRequest(returned.Version, item.VariantId, 200, null, [])))
        {
            await ApiSession.AssertProblemAsync(edit, HttpStatusCode.Conflict, "INVALID_STATE_TRANSITION");
        }

        var replaced = await customer.UploadArtworkAsync(returned, item.Id, "v2");
        Assert.Equal(2, replaced.Items[0].Artworks.Count);
        Assert.Equal(returned.Total, replaced.Total);

        var resubmitted = await customer.OkAsync<OrderDto>(
            HttpMethod.Post, $"api/v1/orders/{replaced.Id}/resubmit", new ResubmitOrderRequest(replaced.Version), ApiSession.Key());
        Assert.Equal("Submitted", resubmitted.Status);
        Assert.Equal(returned.Total, resubmitted.Total);

        var accepted = await op.OperatorActionAsync(resubmitted.Id, "accept", resubmitted.Version, ApiSession.Key());
        var inProduction = await op.OperatorActionAsync(accepted.Id, "start-production", accepted.Version, ApiSession.Key());
        var ready = await op.OperatorActionAsync(inProduction.Id, "mark-ready", inProduction.Version, ApiSession.Key());
        var completed = await op.OperatorActionAsync(ready.Id, "complete", ready.Version, ApiSession.Key());
        Assert.Equal("Completed", completed.Status);

        var history = await customer.HistoryAsync(completed.Id);
        Assert.Equal(
            ["Submitted", "RequiresChanges", "Submitted", "Accepted", "InProduction", "Ready", "Completed"],
            history.Select(h => h.ToStatus).ToArray());
        Assert.Contains(history, h => h.Comment == "Please send a bleed-safe file.");

        // Notifications are created asynchronously from the Orders service's events (RabbitMQ).
        var notifications = await WaitForNotificationsAsync(customer, expectedCount: 7);
        Assert.Contains(notifications, n => n.Message.Contains("requires changes: Please send a bleed-safe file."));

        using var html = await customer.SendAsync(HttpMethod.Get, $"api/v1/orders/{completed.Id}/documents/html");
        Assert.Contains(completed.Number!, await html.Content.ReadAsStringAsync());

        using var pdf = await customer.SendAsync(HttpMethod.Get, $"api/v1/orders/{completed.Id}/documents/pdf");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..5]));

        using var txt = await customer.SendAsync(HttpMethod.Get, $"api/v1/orders/{completed.Id}/documents/txt");
        Assert.StartsWith("text/plain", txt.Content.Headers.ContentType?.MediaType);
        var text = await txt.Content.ReadAsStringAsync();
        Assert.Contains("Order confirmation", text);
        Assert.Contains(completed.Number!, text);
        // The operator reviews the same artwork and documents.
        using var artwork = await op.SendAsync(
            HttpMethod.Get, $"api/v1/operator/orders/{completed.Id}/items/{item.Id}/artworks/{replaced.Items[0].CurrentArtworkId}/content");
        Assert.True(artwork.IsSuccessStatusCode);
        using var opDocument = await op.SendAsync(HttpMethod.Get, $"api/v1/operator/orders/{completed.Id}/documents/pdf");
        Assert.True(opDocument.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Submit_SendsEmailToCustomer_ThroughSmtp()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var submitted = await customer.SubmitAsync(draft, await customer.QuoteAsync(draft), ApiSession.Key());

        // Flow: Orders outbox -> OrderStatusChanged -> Notifications -> SMTP server.
        var deadline = DateTime.UtcNow.AddSeconds(30);
        IReadOnlyList<ReceivedMail> mails;
        do
        {
            await Task.Delay(300);
            mails = await fixture.MailsToAsync(customer.Email);
        }
        while (mails.Count == 0 && DateTime.UtcNow < deadline);

        var mail = Assert.Single(mails);
        Assert.Contains(submitted.Number!, mail.Subject);
        Assert.Contains("was submitted", mail.Snippet);
    }

    [Fact]
    public async Task Submit_WithSameKey_ReplaysWithoutSecondTransition()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var quote = await customer.QuoteAsync(draft);
        var key = ApiSession.Key();

        var first = await customer.SubmitAsync(draft, quote, key);
        var replay = await customer.SubmitAsync(draft, quote, key);

        Assert.Equal(first.Number, replay.Number);
        Assert.Equal(first.Version, replay.Version);
        Assert.Single(await customer.HistoryAsync(first.Id));

        // Same key with a different payload is a conflict.
        var otherQuote = quote with { QuoteId = Guid.NewGuid() };
        using var reused = await customer.SubmitRawAsync(draft, otherQuote, key);
        await ApiSession.AssertProblemAsync(reused, HttpStatusCode.Conflict, "IDEMPOTENCY_KEY_REUSED");
    }

    [Fact]
    public async Task Submit_WithoutKey_IsRejected()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var quote = await customer.QuoteAsync(draft);

        using var response = await customer.SendAsync(
            HttpMethod.Post, $"api/v1/orders/{draft.Id}/submit", new SubmitOrderRequest(quote.QuoteId, draft.Version));

        await ApiSession.AssertProblemAsync(response, HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_REQUIRED");
    }

    [Fact]
    public async Task EmptyOrder_CannotBeQuoted()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.GetDraftAsync();

        using var response = await customer.SendAsync(
            HttpMethod.Post, $"api/v1/orders/{draft.Id}/quote", new QuoteOrderRequest(draft.Version));

        await ApiSession.AssertProblemAsync(response, HttpStatusCode.BadRequest, "EMPTY_ORDER");
    }

    [Fact]
    public async Task Submit_WithoutArtwork_IsRejected()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var (_, variant, _, _) = await customer.FindVariantAsync("BusinessCard", "Standard");
        var draft = await customer.AddItemAsync(await customer.GetDraftAsync(), variant.Id, 100);
        var quote = await customer.QuoteAsync(draft);

        using var response = await customer.SubmitRawAsync(draft, quote, ApiSession.Key());

        await ApiSession.AssertProblemAsync(response, HttpStatusCode.BadRequest, "ARTWORK_REQUIRED");
    }

    [Fact]
    public async Task ChangedDraft_InvalidatesOldQuote()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var quote = await customer.QuoteAsync(draft);

        var changed = await customer.OkAsync<OrderDto>(
            HttpMethod.Patch, $"api/v1/orders/{draft.Id}",
            new UpdateOrderApiRequest(draft.Version, true, null, null, null));

        using var response = await customer.SubmitRawAsync(changed, quote, ApiSession.Key());
        await ApiSession.AssertProblemAsync(response, HttpStatusCode.Conflict, "ORDER_VERSION_CONFLICT");
    }

    [Fact]
    public async Task ConcurrentUpdates_WithSameVersion_OnlyOneSucceeds()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.GetDraftAsync();

        var calls = Enumerable.Range(0, 2).Select(i => customer.SendAsync(
            HttpMethod.Patch, $"api/v1/orders/{draft.Id}",
            new UpdateOrderApiRequest(draft.Version, null, null, null, i == 0 ? "PRINT10" : "OTHER")));
        var responses = await Task.WhenAll(calls);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Urgency_IsRejected_ForTexturedMaterialAndLargeRuns()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();

        var (_, textured, _, _) = await customer.FindVariantAsync("BusinessCard", "Textured");
        var draft = await customer.AddItemAsync(await customer.GetDraftAsync(), textured.Id, 100);
        using (var response = await customer.SendAsync(
                   HttpMethod.Patch, $"api/v1/orders/{draft.Id}", new UpdateOrderApiRequest(draft.Version, true, null, null, null)))
        {
            await ApiSession.AssertProblemAsync(response, HttpStatusCode.BadRequest, "INCOMPATIBLE_OPTIONS");
        }

        var (_, standard, _, _) = await customer.FindVariantAsync("BusinessCard", "Standard");
        var urgent = await customer.OkAsync<OrderDto>(
            HttpMethod.Patch, $"api/v1/orders/{draft.Id}", new UpdateOrderApiRequest(draft.Version, null, null, null, null));
        using var large = await customer.SendAsync(
            HttpMethod.Put, $"api/v1/orders/{urgent.Id}/items/{urgent.Items[0].Id}",
            new UpsertOrderItemApiRequest(urgent.Version, standard.Id, 2000, null, []));
        Assert.True(large.IsSuccessStatusCode);

        var current = await customer.GetOrderAsync(urgent.Id);
        using var urgentLarge = await customer.SendAsync(
            HttpMethod.Patch, $"api/v1/orders/{current.Id}", new UpdateOrderApiRequest(current.Version, true, null, null, null));
        await ApiSession.AssertProblemAsync(urgentLarge, HttpStatusCode.BadRequest, "INCOMPATIBLE_OPTIONS");
    }

    [Fact]
    public async Task PricingPreview_RejectsQuantityBelowMinimum()
    {
        var customer = fixture.NewSession();
        var (_, variant, _, _) = await customer.FindVariantAsync("BusinessCard", "Standard");

        using var response = await customer.SendAsync(
            HttpMethod.Post, "api/v1/pricing/preview", new PricingPreviewRequest(variant.Id, 5, null, []));

        await ApiSession.AssertProblemAsync(response, HttpStatusCode.BadRequest, "INVALID_CONFIGURATION");
    }

    [Fact]
    public async Task Customers_CannotAccessEachOthersOrders_OrOperatorEndpoints()
    {
        var owner = fixture.NewSession();
        await owner.RegisterCustomerAsync();
        var order = await owner.CreateReadyDraftAsync();

        var stranger = fixture.NewSession();
        await stranger.RegisterCustomerAsync();

        using var read = await stranger.SendAsync(HttpMethod.Get, $"api/v1/orders/{order.Id}");
        await ApiSession.AssertProblemAsync(read, HttpStatusCode.NotFound, "NOT_FOUND");

        var item = order.Items[0];
        using var file = await stranger.SendAsync(
            HttpMethod.Get, $"api/v1/orders/{order.Id}/items/{item.Id}/artworks/{item.CurrentArtworkId}/content");
        Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);

        using var operatorQueue = await stranger.SendAsync(HttpMethod.Get, "api/v1/operator/orders");
        Assert.Equal(HttpStatusCode.Forbidden, operatorQueue.StatusCode);

        var anonymous = fixture.NewSession();
        using var unauthenticated = await anonymous.SendAsync(HttpMethod.Get, "api/v1/orders");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    [Fact]
    public async Task Operator_CannotSeeDrafts()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();

        var op = fixture.NewSession();
        await op.LoginOperatorAsync();
        using var response = await op.SendAsync(HttpMethod.Get, $"api/v1/operator/orders/{draft.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Repeat_CopiesConfigurationOnly_AndConflictsWithExistingDraft()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var submitted = await customer.SubmitAsync(draft, await customer.QuoteAsync(draft), ApiSession.Key());

        var repeated = await customer.OkAsync<OrderDto>(HttpMethod.Post, $"api/v1/orders/{submitted.Id}/repeat", idempotencyKey: ApiSession.Key());

        Assert.NotEqual(submitted.Id, repeated.Id);
        Assert.Equal("Draft", repeated.Status);
        Assert.Null(repeated.Number);
        var copy = Assert.Single(repeated.Items);
        Assert.Equal(submitted.Items[0].VariantId, copy.VariantId);
        Assert.Equal(submitted.Items[0].Quantity, copy.Quantity);
        Assert.NotEqual(submitted.Items[0].Id, copy.Id);
        Assert.Null(copy.CurrentArtworkId);
        Assert.Empty(copy.Artworks);
        Assert.Empty(await customer.HistoryAsync(repeated.Id));

        using var second = await customer.SendAsync(HttpMethod.Post, $"api/v1/orders/{submitted.Id}/repeat", idempotencyKey: ApiSession.Key());
        await ApiSession.AssertProblemAsync(second, HttpStatusCode.Conflict, "ACTIVE_DRAFT_EXISTS");
    }

    [Fact]
    public async Task CatalogChange_DoesNotAffectSubmittedOrderPriceOrDocument()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var submitted = await customer.SubmitAsync(draft, await customer.QuoteAsync(draft), ApiSession.Key());
        var expectedTotal = submitted.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        await ScaleVariantPricesAsync(2m);
        try
        {
            var reloaded = await customer.GetOrderAsync(submitted.Id);
            Assert.Equal(submitted.Total, reloaded.Total);

            using var html = await customer.SendAsync(HttpMethod.Get, $"api/v1/orders/{submitted.Id}/documents/html");
            Assert.Contains(expectedTotal, await html.Content.ReadAsStringAsync());
        }
        finally
        {
            await ScaleVariantPricesAsync(0.5m);
        }
    }

    private async Task ScaleVariantPricesAsync(decimal factor)
    {
        using var scope = fixture.CatalogServices.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.ProductVariants.ExecuteUpdateAsync(s => s.SetProperty(v => v.UnitPrice, v => v.UnitPrice * factor));
    }

    private static async Task<List<NotificationDto>> WaitForNotificationsAsync(ApiSession customer, int expectedCount)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var notifications = await customer.OkAsync<List<NotificationDto>>(HttpMethod.Get, "api/v1/notifications");
            if (notifications.Count >= expectedCount || DateTime.UtcNow > deadline)
            {
                Assert.Equal(expectedCount, notifications.Count);
                return notifications;
            }

            await Task.Delay(200);
        }
    }

    [Fact]
    public async Task Cancel_AfterAccepted_IsRejected()
    {
        var customer = fixture.NewSession();
        await customer.RegisterCustomerAsync();
        var draft = await customer.CreateReadyDraftAsync();
        var submitted = await customer.SubmitAsync(draft, await customer.QuoteAsync(draft), ApiSession.Key());

        var op = fixture.NewSession();
        await op.LoginOperatorAsync();
        var accepted = await op.OperatorActionAsync(submitted.Id, "accept", submitted.Version, ApiSession.Key());

        using var response = await customer.SendAsync(
            HttpMethod.Post, $"api/v1/orders/{accepted.Id}/cancel", new CancelOrderRequest(accepted.Version), ApiSession.Key());
        await ApiSession.AssertProblemAsync(response, HttpStatusCode.Conflict, "INVALID_STATE_TRANSITION");

        // Backwards transitions are not supported either.
        using var backwards = await op.SendAsync(
            HttpMethod.Post, $"api/v1/operator/orders/{accepted.Id}/complete", new OperatorActionRequest(accepted.Version), ApiSession.Key());
        await ApiSession.AssertProblemAsync(backwards, HttpStatusCode.Conflict, "INVALID_STATE_TRANSITION");
    }
}
