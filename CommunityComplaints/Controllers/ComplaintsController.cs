using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CommunityComplaints.Models;
using CommunityComplaints.Services;

namespace CommunityComplaints.Controllers
{
    public class ComplaintsController : Controller
    {
        // Reads for the views stay here for now; every change to a complaint goes through
        // IComplaintService, which holds the business rules (see Services/ComplaintRules.cs).
        private readonly AppDbContext _context;
        private readonly IComplaintService _complaints;

        public ComplaintsController(AppDbContext context, IComplaintService complaints)
        {
            _context = context;
            _complaints = complaints;
        }

        // ================= RESIDENT: MY COMPLAINTS =================
        public async Task<IActionResult> MyComplaints()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var complaints = await _context.Complaints
                .Include(c => c.Department)
                .Where(c => c.ResidentId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var ratedComplaints = await _context.Ratings
                .Where(r => r.ResidentId == userId)
                .Select(r => r.ComplaintId)
                .ToListAsync();

            ViewBag.RatedComplaints = ratedComplaints;
            return View(complaints);
        }

        // ================= STAFF: ALL COMPLAINTS =================
        public async Task<IActionResult> Index(string status, string urgency, string category, int? departmentId)
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            // FIX 4: unauthenticated → Login; authenticated but wrong role → Forbid (403)
            if (roleId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Staff) return Forbid();

            var query = _context.Complaints
                .Include(c => c.Department)
                .Include(c => c.Resident)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status) && ComplaintRules.IsValidStatus(status))
                query = query.Where(c => c.Status == status);
            if (!string.IsNullOrEmpty(urgency) && ComplaintRules.IsValidUrgency(urgency))
                query = query.Where(c => c.Urgency == urgency);
            if (!string.IsNullOrEmpty(category) && ComplaintRules.IsValidCategory(category))
                query = query.Where(c => c.Category == category);
            if (departmentId.HasValue && departmentId > 0)
                query = query.Where(c => c.DepartmentId == departmentId);

            ViewBag.Departments = new SelectList(_context.Departments, "DepartmentId", "Name");
            ViewBag.ValidStatuses = ComplaintRules.Statuses.ToList();
            ViewBag.ValidUrgencies = ComplaintRules.Urgencies.ToList();
            ViewBag.ValidCategories = ComplaintRules.Categories.ToList();
            ViewBag.SelectedStatus = status;
            ViewBag.SelectedUrgency = urgency;
            ViewBag.SelectedCategory = category;
            ViewBag.SelectedDepartment = departmentId;

            return View(await query.OrderByDescending(c => c.CreatedAt).ToListAsync());
        }

        // ================= CREATE (RESIDENT ONLY) =================
        public IActionResult Create()
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId != RoleIds.Resident) return RedirectToAction("Login", "Account");

            ViewBag.DepartmentId = new SelectList(_context.Departments, "DepartmentId", "Name");
            ViewBag.Categories = ComplaintRules.Categories.ToList();
            ViewBag.Urgencies = ComplaintRules.Urgencies.ToList();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Complaint complaint)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            int? roleId = HttpContext.Session.GetInt32("RoleId");

            if (userId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Resident) return Forbid();

            ModelState.Remove(nameof(complaint.Resident));
            ModelState.Remove(nameof(complaint.Department));
            ModelState.Remove(nameof(complaint.CreatedAt));
            ModelState.Remove(nameof(complaint.UpdatedAt));
            ModelState.Remove(nameof(complaint.ResolvedAt));
            ModelState.Remove(nameof(complaint.Status));

            // Business validation lives in ComplaintRules; show its messages next to the right fields.
            foreach (var error in ComplaintRules.ValidateNewComplaint(complaint.Title, complaint.Description, complaint.Category, complaint.Urgency))
                ModelState.AddModelError(error.Field, error.Message);

            if (!ModelState.IsValid)
            {
                ViewBag.DepartmentId = new SelectList(_context.Departments, "DepartmentId", "Name");
                ViewBag.Categories = ComplaintRules.Categories.ToList();
                ViewBag.Urgencies = ComplaintRules.Urgencies.ToList();
                return View(complaint);
            }

            await _complaints.CreateAsync(complaint, userId.Value);

            TempData["Success"] = "Complaint submitted successfully!";
            return RedirectToAction(nameof(MyComplaints));
        }

        // ================= DETAILS =================
        public async Task<IActionResult> Details(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            int? roleId = HttpContext.Session.GetInt32("RoleId");

            if (userId == null) return RedirectToAction("Login", "Account");

            var complaint = await _context.Complaints
                .Include(c => c.Department)
                .Include(c => c.Resident)
                .Include(c => c.Comments).ThenInclude(c => c.User)
                .Include(c => c.ResolutionStages).ThenInclude(s => s.Staff)
                .Include(c => c.Assignments).ThenInclude(a => a.Staff)
                .FirstOrDefaultAsync(c => c.ComplaintId == id);

            if (complaint == null) return NotFound();

            // Residents can only view their own complaints
            if (roleId == RoleIds.Resident && complaint.ResidentId != userId)
                return Forbid();

            return View(complaint);
        }

        // ================= STAFF: MANAGE COMPLAINT =================
        public async Task<IActionResult> Manage(int id)
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Staff) return Forbid();

            var complaint = await _context.Complaints
                .Include(c => c.Department)
                .Include(c => c.Resident)
                .Include(c => c.Comments).ThenInclude(c => c.User)
                .Include(c => c.ResolutionStages).ThenInclude(s => s.Staff)
                .Include(c => c.Assignments).ThenInclude(a => a.Staff)
                .FirstOrDefaultAsync(c => c.ComplaintId == id);

            if (complaint == null) return NotFound();

            var staffRoleId = await _context.Roles
                .Where(r => r.Name == "Staff")
                .Select(r => r.RoleId)
                .FirstOrDefaultAsync();

            ViewBag.StaffList = new SelectList(
                _context.Users.Where(u => u.RoleId == staffRoleId && u.IsActive),
                "UserId", "FullName"
            );
            ViewBag.Departments = new SelectList(_context.Departments, "DepartmentId", "Name", complaint.DepartmentId);
            ViewBag.ValidStatuses = ComplaintRules.Statuses.ToList();
            ViewBag.ValidUrgencies = ComplaintRules.Urgencies.ToList();

            return View(complaint);
        }

        // ================= STAFF: UPDATE STATUS =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Staff) return Forbid();

            var result = await _complaints.UpdateStatusAsync(id, status);
            return ToActionResult(result, "Status updated successfully", RedirectToAction(nameof(Manage), new { id }));
        }

        // ================= STAFF: UPDATE URGENCY =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUrgency(int id, string urgency)
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Staff) return Forbid();

            var result = await _complaints.UpdateUrgencyAsync(id, urgency);
            return ToActionResult(result, "Urgency updated successfully", RedirectToAction(nameof(Manage), new { id }));
        }

        // ================= STAFF: UPDATE DEPARTMENT =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDepartment(int id, int? departmentId)
        {
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId == null) return RedirectToAction("Login", "Account");
            if (roleId != RoleIds.Staff) return Forbid();

            var result = await _complaints.UpdateDepartmentAsync(id, departmentId);
            return ToActionResult(result, "Department updated successfully", RedirectToAction(nameof(Manage), new { id }));
        }

        // ================= ADD COMMENT =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddComment(int complaintId, string message, string isInternal = "false")
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            int? roleId = HttpContext.Session.GetInt32("RoleId");

            if (userId == null) return RedirectToAction("Login", "Account");

            var result = await _complaints.AddCommentAsync(complaintId, userId.Value, roleId, message, markInternal: isInternal == "true");

            // Staff go back to the Manage page, residents to the Details page.
            IActionResult back = roleId == RoleIds.Staff
                ? RedirectToAction(nameof(Manage), new { id = complaintId })
                : RedirectToAction(nameof(Details), new { id = complaintId });
            return ToActionResult(result, "Comment added", back);
        }

        // ================= STAFF: ASSIGN STAFF =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int complaintId, int staffId)
        {
            int? assignedBy = HttpContext.Session.GetInt32("UserId");
            int? roleId = HttpContext.Session.GetInt32("RoleId");
            if (roleId != RoleIds.Staff || assignedBy == null) return RedirectToAction("Login", "Account");

            var result = await _complaints.AssignStaffAsync(complaintId, staffId, assignedBy.Value);
            return ToActionResult(result, "Staff assigned successfully", RedirectToAction(nameof(Manage), new { id = complaintId }));
        }

        // ================= CANCEL (RESIDENT ONLY) =================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var result = await _complaints.CancelAsync(id, userId.Value);
            return ToActionResult(result, "Complaint cancelled", RedirectToAction(nameof(MyComplaints)));
        }

        // Turns a service result into the HTTP response: a message plus redirect, 404 or 403.
        private IActionResult ToActionResult(OperationResult result, string successMessage, IActionResult redirect)
        {
            switch (result.Status)
            {
                case OperationStatus.NotFound:
                    return NotFound();
                case OperationStatus.Forbidden:
                    return Forbid();
                case OperationStatus.Invalid:
                    TempData["Error"] = result.Error;
                    return redirect;
                default:
                    TempData["Success"] = successMessage;
                    return redirect;
            }
        }
    }
}