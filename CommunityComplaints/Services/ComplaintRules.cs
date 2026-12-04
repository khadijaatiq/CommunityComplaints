namespace CommunityComplaints.Services;

/// <summary>
/// The business rules for complaints, as plain C# with no database or web code.
/// Everything here can be unit tested in milliseconds.
/// </summary>
public static class ComplaintRules
{
    public const string Open = "Open";
    public const string InProgress = "InProgress";
    public const string Resolved = "Resolved";
    public const string Cancelled = "Cancelled";

    public const int TitleMinLength = 15;
    public const int DescriptionMinLength = 20;
    public const int DescriptionMaxLength = 1000;
    public const int CommentMaxLength = 1000;

    public static IReadOnlyList<string> Statuses { get; } = [Open, InProgress, Resolved, Cancelled];

    public static IReadOnlyList<string> Urgencies { get; } = ["Low", "Medium", "High", "Critical"];

    public static IReadOnlyList<string> Categories { get; } =
    [
        "Plumbing", "Electrical", "Carpentry", "HVAC",
        "Lock Issue", "Gate Problem", "Patrol Request",
        "Trash Collection", "Pest Control", "Recycling",
        "Water Supply", "Electricity Outage", "Gas Leak",
    ];

    public static bool IsValidStatus(string? status) => status is not null && Statuses.Contains(status);

    public static bool IsValidUrgency(string? urgency) => urgency is not null && Urgencies.Contains(urgency);

    public static bool IsValidCategory(string? category) => category is not null && Categories.Contains(category);

    /// <summary>Checks a new complaint's fields and returns every problem found (empty when valid).</summary>
    public static IReadOnlyList<FieldError> ValidateNewComplaint(string? title, string? description, string? category, string? urgency)
    {
        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length < TitleMinLength)
            errors.Add(new FieldError("Title", $"Title must be at least {TitleMinLength} characters"));

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < DescriptionMinLength)
            errors.Add(new FieldError("Description", $"Description must be at least {DescriptionMinLength} characters"));

        if (!string.IsNullOrWhiteSpace(description) && description.Trim().Length > DescriptionMaxLength)
            errors.Add(new FieldError("Description", $"Description cannot exceed {DescriptionMaxLength} characters"));

        if (string.IsNullOrWhiteSpace(category) || !IsValidCategory(category))
            errors.Add(new FieldError("Category", "Please select a valid category"));

        if (string.IsNullOrWhiteSpace(urgency) || !IsValidUrgency(urgency))
            errors.Add(new FieldError("Urgency", "Please select a valid urgency level"));

        return errors;
    }

    /// <summary>Returns an error message for an invalid comment, or null when it is fine.</summary>
    public static string? ValidateComment(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Comment cannot be empty";

        if (message.Trim().Length > CommentMaxLength)
            return $"Comment cannot exceed {CommentMaxLength} characters";

        return null;
    }

    /// <summary>A cancelled complaint is closed for good: its status can no longer change.</summary>
    public static bool CanChangeStatus(string currentStatus) => currentStatus != Cancelled;

    /// <summary>Staff can only be assigned while the complaint is still being worked on.</summary>
    public static bool CanAssignStaff(string currentStatus) => currentStatus is not (Resolved or Cancelled);

    /// <summary>A resident can only cancel a complaint nobody has started on yet.</summary>
    public static bool CanCancel(string currentStatus) => currentStatus == Open;

    /// <summary>Assigning staff to an open complaint moves it to In Progress.</summary>
    public static string StatusAfterAssignment(string currentStatus) => currentStatus == Open ? InProgress : currentStatus;
}
