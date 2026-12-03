using CommunityComplaints.Models;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.Services;

/// <summary>
/// Applies the complaint rules from <see cref="ComplaintRules"/> and saves the changes.
/// It knows nothing about HTTP, sessions or views: controllers handle those.
/// </summary>
public sealed class ComplaintService(AppDbContext context, TimeProvider time) : IComplaintService
{
    private DateTime Now => time.GetLocalNow().DateTime;

    public async Task<IReadOnlyList<FieldError>> CreateAsync(Complaint complaint, int residentId)
    {
        var errors = ComplaintRules.ValidateNewComplaint(complaint.Title, complaint.Description, complaint.Category, complaint.Urgency);
        if (errors.Count > 0)
            return errors;

        complaint.ResidentId = residentId;
        complaint.Status = ComplaintRules.Open;
        complaint.Title = complaint.Title.Trim();
        complaint.Description = complaint.Description.Trim();
        complaint.CreatedAt = Now;
        complaint.UpdatedAt = Now;

        context.Complaints.Add(complaint);
        await context.SaveChangesAsync();
        return [];
    }

    public async Task<OperationResult> UpdateStatusAsync(int complaintId, string? status)
    {
        if (!ComplaintRules.IsValidStatus(status))
            return OperationResult.Invalid("Invalid status value");

        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        if (!ComplaintRules.CanChangeStatus(complaint.Status))
            return OperationResult.Invalid("Cannot update a cancelled complaint");

        complaint.Status = status!;
        complaint.UpdatedAt = Now;
        if (status == ComplaintRules.Resolved)
            complaint.ResolvedAt = Now;

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> UpdateUrgencyAsync(int complaintId, string? urgency)
    {
        if (!ComplaintRules.IsValidUrgency(urgency))
            return OperationResult.Invalid("Invalid urgency value");

        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        complaint.Urgency = urgency!;
        complaint.UpdatedAt = Now;

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> UpdateDepartmentAsync(int complaintId, int? departmentId)
    {
        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        if (departmentId.HasValue && !await context.Departments.AnyAsync(d => d.DepartmentId == departmentId))
            return OperationResult.Invalid("Selected department does not exist");

        complaint.DepartmentId = departmentId;
        complaint.UpdatedAt = Now;

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> AssignStaffAsync(int complaintId, int staffId, int assignedBy)
    {
        var staffUser = await context.Users.FindAsync(staffId);
        if (staffUser == null || !staffUser.IsActive)
            return OperationResult.Invalid("Selected staff member is not valid");

        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        if (!ComplaintRules.CanAssignStaff(complaint.Status))
            return OperationResult.Invalid("Cannot assign staff to a resolved or cancelled complaint");

        // Only one assignment is active at a time: deactivate the previous ones.
        var existing = await context.Assignments
            .Where(a => a.ComplaintId == complaintId && a.IsActive)
            .ToListAsync();
        foreach (var assignment in existing)
            assignment.IsActive = false;

        context.Assignments.Add(new Assignment
        {
            ComplaintId = complaintId,
            StaffId = staffId,
            AssignedBy = assignedBy,
            IsActive = true,
            AssignedAt = Now,
        });

        var newStatus = ComplaintRules.StatusAfterAssignment(complaint.Status);
        if (newStatus != complaint.Status)
        {
            complaint.Status = newStatus;
            complaint.UpdatedAt = Now;
        }

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> AddCommentAsync(int complaintId, int userId, int? roleId, string? message, bool markInternal)
    {
        var error = ComplaintRules.ValidateComment(message);
        if (error != null)
            return OperationResult.Invalid(error);

        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        // Residents may only comment on their own complaints.
        if (roleId == RoleIds.Resident && complaint.ResidentId != userId)
            return OperationResult.Forbidden;

        context.Comments.Add(new Comment
        {
            ComplaintId = complaintId,
            UserId = userId,
            Message = message!.Trim(),
            IsInternal = roleId == RoleIds.Staff && markInternal, // only staff can post internal notes
            CreatedAt = Now,
        });

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> CancelAsync(int complaintId, int userId)
    {
        var complaint = await context.Complaints.FindAsync(complaintId);
        if (complaint == null)
            return OperationResult.NotFound;

        if (complaint.ResidentId != userId)
            return OperationResult.Forbidden;

        if (!ComplaintRules.CanCancel(complaint.Status))
            return OperationResult.Invalid("Only open complaints can be cancelled");

        complaint.Status = ComplaintRules.Cancelled;
        complaint.UpdatedAt = Now;

        await context.SaveChangesAsync();
        return OperationResult.Success;
    }
}
