using CommunityComplaints.Models;

namespace CommunityComplaints.Services;

/// <summary>Everything that changes a complaint. Controllers call this; tests can fake it.</summary>
public interface IComplaintService
{
    /// <summary>Validates and saves a new complaint for a resident. Returns the validation errors; empty means it was saved.</summary>
    Task<IReadOnlyList<FieldError>> CreateAsync(Complaint complaint, int residentId);

    Task<OperationResult> UpdateStatusAsync(int complaintId, string? status);

    Task<OperationResult> UpdateUrgencyAsync(int complaintId, string? urgency);

    Task<OperationResult> UpdateDepartmentAsync(int complaintId, int? departmentId);

    Task<OperationResult> AssignStaffAsync(int complaintId, int staffId, int assignedBy);

    Task<OperationResult> AddCommentAsync(int complaintId, int userId, int? roleId, string? message, bool markInternal);

    Task<OperationResult> CancelAsync(int complaintId, int userId);
}
