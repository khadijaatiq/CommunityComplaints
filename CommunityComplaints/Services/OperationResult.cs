namespace CommunityComplaints.Services;

/// <summary>What happened when a service tried to change something.</summary>
public enum OperationStatus
{
    Succeeded,
    NotFound,
    Forbidden,
    Invalid,
}

/// <summary>
/// The result of a service operation. Services return this instead of HTTP results,
/// so they know nothing about MVC and can be unit tested directly.
/// The controller turns it into a redirect, 404 or 403.
/// </summary>
public sealed record OperationResult(OperationStatus Status, string? Error = null)
{
    public static OperationResult Success { get; } = new(OperationStatus.Succeeded);

    public static OperationResult NotFound { get; } = new(OperationStatus.NotFound);

    public static OperationResult Forbidden { get; } = new(OperationStatus.Forbidden);

    public static OperationResult Invalid(string error) => new(OperationStatus.Invalid, error);

    public bool Succeeded => Status == OperationStatus.Succeeded;
}

/// <summary>A validation message for one form field.</summary>
public sealed record FieldError(string Field, string Message);
