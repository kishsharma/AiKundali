namespace KundaliEngine.Domain.Entities;

public sealed class SupportRequest
{
    public Guid Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public string RequestType { get; set; } = "support_ticket";
    public string Category { get; set; } = string.Empty;
    public string Priority { get; set; } = "high";
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "unattended";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? OpenedAtUtc { get; set; }
    public DateTime? RespondedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public User? User { get; set; }
    public ICollection<SupportRequestMessage> Messages { get; set; } = new List<SupportRequestMessage>();
}
