namespace PrintFlow.BuildingBlocks.Errors;

public sealed class ProblemException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }
    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public ProblemException(int statusCode, string code, string message, IReadOnlyDictionary<string, string[]>? errors = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Errors = errors;
    }

    public static ProblemException BadRequest(string code, string message) => new(400, code, message);
    public static ProblemException Forbidden(string code, string message) => new(403, code, message);
    public static ProblemException NotFound(string code, string message) => new(404, code, message);
    public static ProblemException Conflict(string code, string message) => new(409, code, message);
}

public static class ErrorCodes
{
    public const string InvalidConfiguration = "INVALID_CONFIGURATION";
    public const string IncompatibleOptions = "INCOMPATIBLE_OPTIONS";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string OrderVersionConflict = "ORDER_VERSION_CONFLICT";
    public const string QuoteExpired = "QUOTE_EXPIRED";
    public const string PriceChanged = "PRICE_CHANGED";
    public const string ArtworkRequired = "ARTWORK_REQUIRED";
    public const string ActiveDraftExists = "ACTIVE_DRAFT_EXISTS";
    public const string EmptyOrder = "EMPTY_ORDER";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string CommentRequired = "COMMENT_REQUIRED";
}

/// <summary>Translates <see cref="DomainValidationException"/> into an HTTP-facing <see cref="ProblemException"/>.</summary>
public static class DomainErrorMapper
{
    public static void Run(Action action)
    {
        try
        {
            action();
        }
        catch (DomainValidationException ex)
        {
            var status = ex.Code is DomainErrorCodes.OrderVersionConflict
                or DomainErrorCodes.InvalidStateTransition
                ? 409
                : 400;
            throw new ProblemException(status, ex.Code, ex.Message, ex.FieldErrors);
        }
    }
}
