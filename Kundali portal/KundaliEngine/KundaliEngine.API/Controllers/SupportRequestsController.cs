using System.Security.Claims;
using KundaliEngine.Domain.Entities;
using KundaliEngine.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KundaliEngine.API.Controllers;

[ApiController]
[Authorize]
[Route("api/support")]
public sealed class SupportRequestsController : ControllerBase
{
    private static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        "account_login", "billing_payment", "kundali_chart", "location_search", "technical_issue", "other"
    };

    private readonly KundaliDbContext _db;

    public SupportRequestsController(KundaliDbContext db) => _db = db;

    [HttpGet("requests")]
    public async Task<ActionResult<IReadOnlyList<SupportRequestListItem>>> ListMine(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var rows = await _db.SupportRequests.AsNoTracking()
            .Where(item => item.UserId == userId.Value)
            .OrderByDescending(item => item.CreatedAtUtc)
            .Select(item => new SupportRequestListItem(
                item.Id, item.TicketNumber, item.Subject, item.Category, item.Priority, item.Status,
                item.CreatedAtUtc, item.UpdatedAtUtc, item.Messages.Count))
            .ToListAsync(cancellationToken);

        return Ok(rows);
    }

    [HttpPost("requests")]
    public async Task<ActionResult<SupportRequestDetails>> Create(
        [FromBody] CreateSupportRequest body,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null) return Unauthorized();

        var subject = body.Subject.Trim();
        var description = body.Description.Trim();
        var category = body.Category.Trim().ToLowerInvariant();
        if (subject.Length == 0 || description.Length == 0 || !Categories.Contains(category))
        {
            return BadRequest(new { message = "Enter a subject and description, and choose a support category." });
        }

        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var request = new SupportRequest
        {
            Id = id,
            TicketNumber = $"HL-SR-{id:N}".ToUpperInvariant(),
            UserId = user.Id,
            RequestType = "support_ticket",
            Category = category,
            Priority = "high",
            Subject = subject,
            Description = description,
            Status = "unattended",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.SupportRequests.Add(request);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetMine), new { id }, ToDetails(request, user, []));
    }

    [HttpGet("requests/{id:guid}")]
    public async Task<ActionResult<SupportRequestDetails>> GetMine(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var request = await _db.SupportRequests.AsNoTracking()
            .Include(item => item.User)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId.Value, cancellationToken);
        if (request?.User is null) return NotFound();

        var messages = await ReadMessagesAsync(id, cancellationToken);
        return Ok(ToDetails(request, request.User, messages));
    }

    private Guid? GetUserId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private async Task<User?> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var id = GetUserId();
        return id is null
            ? null
            : await _db.Users.SingleOrDefaultAsync(item => item.Id == id && item.IsActive, cancellationToken);
    }

    internal static async Task<IReadOnlyList<SupportRequestMessageItem>> ReadMessagesAsync(
        KundaliDbContext db, Guid id, CancellationToken cancellationToken) =>
        await db.SupportRequestMessages.AsNoTracking()
            .Where(message => message.SupportRequestId == id)
            .OrderBy(message => message.CreatedAtUtc)
            .Select(message => new SupportRequestMessageItem(
                message.Id, message.SenderRole, message.SenderDisplayName, message.Body, message.CreatedAtUtc))
            .ToListAsync(cancellationToken);

    private Task<IReadOnlyList<SupportRequestMessageItem>> ReadMessagesAsync(Guid id, CancellationToken cancellationToken) =>
        ReadMessagesAsync(_db, id, cancellationToken);

    internal static SupportRequestDetails ToDetails(
        SupportRequest request,
        User user,
        IReadOnlyList<SupportRequestMessageItem> messages) => new(
        request.Id, request.TicketNumber, request.RequestType, request.Category, request.Priority,
        request.Subject, request.Description, request.Status, request.CreatedAtUtc, request.UpdatedAtUtc,
        request.OpenedAtUtc, messages.Count, request.RespondedAtUtc, request.ClosedAtUtc,
        new SupportRequestUser(user.Id, user.FullName, user.Email, user.PhoneNumber), messages);
}

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/support/admin/requests")]
public sealed class AdminSupportRequestsController : ControllerBase
{
    private readonly KundaliDbContext _db;

    public AdminSupportRequestsController(KundaliDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminSupportRequestListItem>>> List(
        [FromQuery] string? status,
        [FromQuery] string? category,
        CancellationToken cancellationToken)
    {
        var query = from request in _db.SupportRequests.AsNoTracking()
                    join user in _db.Users.AsNoTracking() on request.UserId equals user.Id
                    select new { request, user };

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            if (normalized is not ("unattended" or "opened" or "responded" or "closed"))
                return BadRequest(new { message = "Choose a valid support status." });
            query = query.Where(row => row.request.Status == normalized);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var normalized = category.Trim().ToLowerInvariant();
            query = query.Where(row => row.request.Category == normalized);
        }

        var rows = await query
            .OrderByDescending(row => row.request.Priority == "high")
            .ThenBy(row => row.request.Status == "unattended" ? 0 : 1)
            .ThenByDescending(row => row.request.CreatedAtUtc)
            .Take(250)
            .Select(row => new AdminSupportRequestListItem(
                row.request.Id, row.request.TicketNumber, row.request.Subject, row.request.Category,
                row.request.Priority, row.request.Status, row.request.CreatedAtUtc, row.request.UpdatedAtUtc,
                row.request.Messages.Count, row.user.Id, row.user.FullName, row.user.Email, row.user.PhoneNumber))
            .ToListAsync(cancellationToken);

        return Ok(rows);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SupportRequestDetails>> Get(Guid id, CancellationToken cancellationToken)
    {
        var request = await _db.SupportRequests.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null) return NotFound();

        if (request.Status == "unattended")
        {
            request.Status = "opened";
            request.OpenedAtUtc = DateTime.UtcNow;
            request.UpdatedAtUtc = request.OpenedAtUtc.Value;
            await _db.SaveChangesAsync(cancellationToken);
        }

        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.UserId, cancellationToken);
        if (user is null) return NotFound();
        var messages = await SupportRequestsController.ReadMessagesAsync(_db, id, cancellationToken);
        return Ok(SupportRequestsController.ToDetails(request, user, messages));
    }

    [HttpPost("{id:guid}/replies")]
    public async Task<ActionResult<SupportRequestDetails>> Reply(
        Guid id,
        [FromBody] SupportRequestReply body,
        CancellationToken cancellationToken)
    {
        var request = await _db.SupportRequests.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null) return NotFound();
        if (request.Status == "closed") return Conflict(new { message = "This support ticket is closed." });

        var reply = body.Message.Trim();
        if (reply.Length == 0) return BadRequest(new { message = "Enter a reply before sending." });
        var adminId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed) ? parsed : (Guid?)null;
        if (adminId is null) return Unauthorized();
        var adminName = await _db.Users.AsNoTracking()
            .Where(user => user.Id == adminId.Value)
            .Select(user => user.FullName)
            .SingleOrDefaultAsync(cancellationToken);
        if (adminName is null) return Unauthorized();

        var now = DateTime.UtcNow;
        var message = new SupportRequestMessage
        {
            Id = Guid.NewGuid(),
            SupportRequestId = request.Id,
            SenderUserId = adminId,
            SenderRole = "admin",
            SenderDisplayName = adminName,
            Body = reply,
            CreatedAtUtc = now
        };
        request.Status = "responded";
        request.RespondedAtUtc = now;
        request.UpdatedAtUtc = now;
        _db.SupportRequestMessages.Add(message);

        var userExists = await _db.Users.AsNoTracking().AnyAsync(user => user.Id == request.UserId, cancellationToken);
        if (userExists)
        {
            _db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                Type = "SupportReply",
                Title = $"Support replied: {request.TicketNumber}",
                Message = reply.Length > 450 ? reply[..450] : reply,
                Link = $"/app/support/{request.Id:D}",
                DedupeKey = $"support-reply:{message.Id:N}",
                CreatedAt = now
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await Get(id, cancellationToken);
    }

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<SupportRequestDetails>> Close(Guid id, CancellationToken cancellationToken)
    {
        var request = await _db.SupportRequests.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null) return NotFound();
        if (request.Status != "closed")
        {
            var now = DateTime.UtcNow;
            request.Status = "closed";
            request.ClosedAtUtc = now;
            request.UpdatedAtUtc = now;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return await Get(id, cancellationToken);
    }
}

public sealed class CreateSupportRequest
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(160, MinimumLength = 3)]
    public string Subject { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(40)]
    public string Category { get; init; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(5000, MinimumLength = 10)]
    public string Description { get; init; } = string.Empty;
}

public sealed class SupportRequestReply
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(5000, MinimumLength = 1)]
    public string Message { get; init; } = string.Empty;
}

public sealed record SupportRequestListItem(
    Guid Id, string TicketNumber, string Subject, string Category, string Priority, string Status,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, int ReplyCount);

public sealed record AdminSupportRequestListItem(
    Guid Id, string TicketNumber, string Subject, string Category, string Priority, string Status,
    DateTime CreatedAtUtc, DateTime UpdatedAtUtc, int ReplyCount, Guid UserId, string FullName, string? Email, string? PhoneNumber);

public sealed record SupportRequestUser(Guid Id, string FullName, string? Email, string? PhoneNumber);

public sealed record SupportRequestMessageItem(
    Guid Id, string SenderRole, string SenderDisplayName, string Body, DateTime CreatedAtUtc);

public sealed record SupportRequestDetails(
    Guid Id, string TicketNumber, string RequestType, string Category, string Priority, string Subject,
    string Description, string Status, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, DateTime? OpenedAtUtc,
    int ReplyCount, DateTime? RespondedAtUtc, DateTime? ClosedAtUtc, SupportRequestUser User,
    IReadOnlyList<SupportRequestMessageItem> Messages);
