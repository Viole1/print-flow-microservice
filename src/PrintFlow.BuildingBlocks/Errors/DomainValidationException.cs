namespace PrintFlow.BuildingBlocks.Errors;

public sealed class DomainValidationException : Exception
{
    public string Code { get; }
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; }

    public DomainValidationException(string code, string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        : base(message)
    {
        Code = code;
        FieldErrors = fieldErrors;
    }
}

public static class DomainErrorCodes
{
    public const string InvalidConfiguration = "INVALID_CONFIGURATION";
    public const string IncompatibleOptions = "INCOMPATIBLE_OPTIONS";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string OrderVersionConflict = "ORDER_VERSION_CONFLICT";
    public const string ArtworkRequired = "ARTWORK_REQUIRED";
    public const string CommentRequired = "COMMENT_REQUIRED";
}
