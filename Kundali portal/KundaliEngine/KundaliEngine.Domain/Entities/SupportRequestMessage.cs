namespace KundaliEngine.Domain.Entities;

public sealed class SupportRequestMessage
{
    public Guid Id { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? SenderUserId { get; set; }
    public string SenderRole { get; set; } = "admin";
    public string SenderDisplayName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public SupportRequest? SupportRequest { get; set; }
    public User? SenderUser { get; set; }
}
