namespace PrintFlow.Contracts;

/// <summary>
/// Negative reply to any request/response message: carries the HTTP-facing error (status, code,
/// message, field errors) so the caller can rethrow it as its own problem without sharing exception types.
/// </summary>
public sealed record ServiceProblem(
    int StatusCode,
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? Errors = null);
