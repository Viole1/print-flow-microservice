using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PrintFlow.BuildingBlocks.Errors;
using PrintFlow.Orders.Domain;

namespace PrintFlow.Orders.Application;

/// <summary>
/// Reusable idempotency wrapper (spec section 8/9 NFR-03) shared by <see cref="CheckoutFacade"/>
/// and operator actions: replays a stored response for a matching (user, operation, key, payload),
/// rejects a reused key with a different payload, and persists the ledger row atomically with the
/// business mutation (single <see cref="IOrderRepository.SaveChangesAsync"/> call).
/// </summary>
public sealed class IdempotencyGuard(IOrderRepository orders)
{
    public async Task<T?> TryReplayAsync<T>(Guid userId, string operation, string idempotencyKey, string requestHash, CancellationToken ct)
        where T : class
    {
        var existing = await orders.FindIdempotencyRecordAsync(userId, operation, idempotencyKey, ct);
        if (existing is null)
        {
            return null;
        }

        if (existing.RequestHash != requestHash)
        {
            throw ProblemException.Conflict(
                ErrorCodes.IdempotencyKeyReused,
                "This Idempotency-Key was already used with a different request.");
        }

        return JsonSerializer.Deserialize<T>(existing.ResponseJson);
    }

    /// <summary>Queues the ledger row; caller still owns the single <c>SaveChangesAsync</c> call for atomicity.</summary>
    public void RecordPending<T>(Guid userId, string operation, string idempotencyKey, string requestHash, T responseBody, int status = 200)
    {
        orders.TrackNew(new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Operation = operation,
            Key = idempotencyKey,
            RequestHash = requestHash,
            ResponseStatus = status,
            ResponseJson = JsonSerializer.Serialize(responseBody),
            CreatedAt = DateTimeOffset.UtcNow
        });
    }

    public static string Hash(string payload) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
}

