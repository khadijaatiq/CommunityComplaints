namespace CommunityComplaints.Models;

/// <summary>
/// The fixed IDs of the two roles, seeded by the SeedReferenceData migration.
/// Use these instead of the bare numbers 1 and 2 so the code says what it means.
/// </summary>
public static class RoleIds
{
    public const int Staff = 1;
    public const int Resident = 2;
}
