using CommunityComplaints.Models;
using CommunityComplaints.Services;
using Microsoft.EntityFrameworkCore;

namespace CommunityComplaints.UnitTests.Services;

/// <summary>
/// ComplaintService: what each operation saves, and every way it can refuse.
/// Each test gets its own empty in-memory database and a fake clock.
/// </summary>
public sealed class ComplaintServiceTests : IDisposable
{
    private readonly ServiceTestContext _ctx = new();
    private readonly ComplaintService _service;
    private readonly User _resident;
    private readonly User _staff;

    public ComplaintServiceTests()
    {
        _service = new ComplaintService(_ctx.Db, _ctx.Clock);
        _resident = _ctx.AddUser("sara@example.com", RoleIds.Resident);
        _staff = _ctx.AddUser("staff@example.com", RoleIds.Staff);
    }

    public void Dispose() => _ctx.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---------- Create ----------

    [Fact]
    public async Task Create_saves_an_open_complaint_with_trimmed_text_and_the_current_time()
    {
        var complaint = new Complaint
        {
            Title = "  Broken gate lock  ",
            Description = "  The main gate lock is broken and the gate stays open.  ",
            Category = "Lock Issue",
            Urgency = "High",
            Status = "Resolved", // whatever the form sends, a new complaint starts as Open
        };

        var errors = await _service.CreateAsync(complaint, _resident.UserId);

        errors.ShouldBeEmpty();
        var saved = await _ctx.Db.Complaints.SingleAsync(Ct);
        saved.Status.ShouldBe("Open");
        saved.ResidentId.ShouldBe(_resident.UserId);
        saved.Title.ShouldBe("Broken gate lock");
        saved.Description.ShouldBe("The main gate lock is broken and the gate stays open.");
        saved.CreatedAt.ShouldBe(_ctx.Now);
        saved.UpdatedAt.ShouldBe(_ctx.Now);
    }

    [Fact]
    public async Task Create_with_invalid_fields_returns_the_errors_and_saves_nothing()
    {
        var complaint = new Complaint { Title = "Gate", Description = "Too short", Category = "Weather", Urgency = "Extreme" };

        var errors = await _service.CreateAsync(complaint, _resident.UserId);

        errors.Select(e => e.Field).ShouldBe(["Title", "Description", "Category", "Urgency"], ignoreOrder: true);
        (await _ctx.Db.Complaints.CountAsync(Ct)).ShouldBe(0);
    }

    // ---------- Status ----------

    [Fact]
    public async Task Resolving_a_complaint_records_when_it_was_resolved()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);
        _ctx.Clock.Advance(TimeSpan.FromHours(3));

        var result = await _service.UpdateStatusAsync(complaint.ComplaintId, "Resolved");

        result.Succeeded.ShouldBeTrue();
        var saved = _ctx.Reload(complaint);
        saved.Status.ShouldBe("Resolved");
        saved.ResolvedAt.ShouldBe(_ctx.Now);
        saved.UpdatedAt.ShouldBe(_ctx.Now);
    }

    [Fact]
    public async Task Moving_to_in_progress_does_not_set_a_resolved_time()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        await _service.UpdateStatusAsync(complaint.ComplaintId, "InProgress");

        _ctx.Reload(complaint).ResolvedAt.ShouldBeNull();
    }

    [Fact]
    public async Task A_cancelled_complaint_can_no_longer_change_status()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId, status: "Cancelled");

        var result = await _service.UpdateStatusAsync(complaint.ComplaintId, "InProgress");

        result.Status.ShouldBe(OperationStatus.Invalid);
        result.Error.ShouldBe("Cannot update a cancelled complaint");
        _ctx.Reload(complaint).Status.ShouldBe("Cancelled");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Closed")]
    [InlineData("open")] // statuses are case-sensitive
    public async Task An_unknown_status_is_rejected(string? status)
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        var result = await _service.UpdateStatusAsync(complaint.ComplaintId, status);

        result.Status.ShouldBe(OperationStatus.Invalid);
        _ctx.Reload(complaint).Status.ShouldBe("Open");
    }

    [Fact]
    public async Task Updating_a_complaint_that_does_not_exist_returns_not_found()
    {
        (await _service.UpdateStatusAsync(999, "Resolved")).ShouldBe(OperationResult.NotFound);
        (await _service.UpdateUrgencyAsync(999, "High")).ShouldBe(OperationResult.NotFound);
        (await _service.UpdateDepartmentAsync(999, 1)).ShouldBe(OperationResult.NotFound);
        (await _service.CancelAsync(999, _resident.UserId)).ShouldBe(OperationResult.NotFound);
    }

    // ---------- Urgency and department ----------

    [Fact]
    public async Task Urgency_can_be_changed_to_a_valid_level_only()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        (await _service.UpdateUrgencyAsync(complaint.ComplaintId, "Critical")).Succeeded.ShouldBeTrue();
        (await _service.UpdateUrgencyAsync(complaint.ComplaintId, "Extreme")).Status.ShouldBe(OperationStatus.Invalid);

        _ctx.Reload(complaint).Urgency.ShouldBe("Critical");
    }

    [Fact]
    public async Task A_complaint_can_be_moved_to_an_existing_department_or_none()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        (await _service.UpdateDepartmentAsync(complaint.ComplaintId, 1)).Succeeded.ShouldBeTrue();
        _ctx.Reload(complaint).DepartmentId.ShouldBe(1);

        (await _service.UpdateDepartmentAsync(complaint.ComplaintId, null)).Succeeded.ShouldBeTrue();
        _ctx.Reload(complaint).DepartmentId.ShouldBeNull();
    }

    [Fact]
    public async Task A_department_that_does_not_exist_is_rejected()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        var result = await _service.UpdateDepartmentAsync(complaint.ComplaintId, 42);

        result.Error.ShouldBe("Selected department does not exist");
    }

    // ---------- Assign staff ----------

    [Fact]
    public async Task Assigning_staff_to_an_open_complaint_starts_work_on_it()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        var result = await _service.AssignStaffAsync(complaint.ComplaintId, _staff.UserId, assignedBy: _staff.UserId);

        result.Succeeded.ShouldBeTrue();
        _ctx.Reload(complaint).Status.ShouldBe("InProgress");
        var assignment = await _ctx.Db.Assignments.SingleAsync(Ct);
        assignment.StaffId.ShouldBe(_staff.UserId);
        assignment.IsActive.ShouldBeTrue();
        assignment.AssignedAt.ShouldBe(_ctx.Now);
    }

    [Fact]
    public async Task Reassigning_keeps_only_the_newest_assignment_active()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);
        var otherStaff = _ctx.AddUser("omar.staff@example.com", RoleIds.Staff);

        await _service.AssignStaffAsync(complaint.ComplaintId, _staff.UserId, _staff.UserId);
        await _service.AssignStaffAsync(complaint.ComplaintId, otherStaff.UserId, _staff.UserId);

        var assignments = await _ctx.Db.Assignments.ToListAsync(Ct);
        assignments.Count.ShouldBe(2, "the history is kept");
        assignments.Single(a => a.IsActive).StaffId.ShouldBe(otherStaff.UserId);
    }

    [Fact]
    public async Task A_deactivated_staff_member_cannot_be_assigned()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);
        var formerStaff = _ctx.AddUser("former@example.com", RoleIds.Staff, isActive: false);

        var result = await _service.AssignStaffAsync(complaint.ComplaintId, formerStaff.UserId, _staff.UserId);

        result.Error.ShouldBe("Selected staff member is not valid");
        (await _ctx.Db.Assignments.CountAsync(Ct)).ShouldBe(0);
    }

    [Theory]
    [InlineData("Resolved")]
    [InlineData("Cancelled")]
    public async Task Staff_cannot_be_assigned_to_a_closed_complaint(string status)
    {
        var complaint = _ctx.AddComplaint(_resident.UserId, status);

        var result = await _service.AssignStaffAsync(complaint.ComplaintId, _staff.UserId, _staff.UserId);

        result.Status.ShouldBe(OperationStatus.Invalid);
        _ctx.Reload(complaint).Status.ShouldBe(status);
    }

    // ---------- Comments ----------

    [Fact]
    public async Task A_resident_can_comment_on_their_own_complaint_but_never_internally()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        var result = await _service.AddCommentAsync(complaint.ComplaintId, _resident.UserId, RoleIds.Resident, "  Any update?  ", markInternal: true);

        result.Succeeded.ShouldBeTrue();
        var comment = await _ctx.Db.Comments.SingleAsync(Ct);
        comment.Message.ShouldBe("Any update?");
        comment.IsInternal.ShouldBeFalse("only staff can write internal notes");
    }

    [Fact]
    public async Task Staff_can_write_an_internal_note()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        await _service.AddCommentAsync(complaint.ComplaintId, _staff.UserId, RoleIds.Staff, "Plumber booked for Friday", markInternal: true);

        (await _ctx.Db.Comments.SingleAsync(Ct)).IsInternal.ShouldBeTrue();
    }

    [Fact]
    public async Task A_resident_cannot_comment_on_someone_elses_complaint()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);
        var neighbour = _ctx.AddUser("omar@example.com", RoleIds.Resident);

        var result = await _service.AddCommentAsync(complaint.ComplaintId, neighbour.UserId, RoleIds.Resident, "Me too", markInternal: false);

        result.ShouldBe(OperationResult.Forbidden);
        (await _ctx.Db.Comments.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task An_empty_comment_is_rejected()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        var result = await _service.AddCommentAsync(complaint.ComplaintId, _resident.UserId, RoleIds.Resident, "   ", markInternal: false);

        result.Error.ShouldBe("Comment cannot be empty");
    }

    // ---------- Cancel ----------

    [Fact]
    public async Task A_resident_can_cancel_their_own_open_complaint()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);

        (await _service.CancelAsync(complaint.ComplaintId, _resident.UserId)).Succeeded.ShouldBeTrue();

        _ctx.Reload(complaint).Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task A_resident_cannot_cancel_someone_elses_complaint()
    {
        var complaint = _ctx.AddComplaint(_resident.UserId);
        var neighbour = _ctx.AddUser("omar@example.com", RoleIds.Resident);

        (await _service.CancelAsync(complaint.ComplaintId, neighbour.UserId)).ShouldBe(OperationResult.Forbidden);

        _ctx.Reload(complaint).Status.ShouldBe("Open");
    }

    [Theory]
    [InlineData("InProgress")]
    [InlineData("Resolved")]
    public async Task A_complaint_that_work_has_started_on_cannot_be_cancelled(string status)
    {
        var complaint = _ctx.AddComplaint(_resident.UserId, status);

        var result = await _service.CancelAsync(complaint.ComplaintId, _resident.UserId);

        result.Error.ShouldBe("Only open complaints can be cancelled");
    }
}
