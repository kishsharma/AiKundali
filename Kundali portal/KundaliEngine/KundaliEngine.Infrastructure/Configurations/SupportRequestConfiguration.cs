using KundaliEngine.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KundaliEngine.Infrastructure.Configurations;

public sealed class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> entity)
    {
        entity.ToTable("SupportRequests", "public");
        entity.HasKey(item => item.Id);
        entity.Property(item => item.TicketNumber).HasMaxLength(48).IsRequired();
        entity.HasIndex(item => item.TicketNumber).IsUnique();
        entity.Property(item => item.RequestType).HasMaxLength(24).IsRequired();
        entity.Property(item => item.Category).HasMaxLength(40).IsRequired();
        entity.Property(item => item.Priority).HasMaxLength(12).IsRequired();
        entity.Property(item => item.Subject).HasMaxLength(160).IsRequired();
        entity.Property(item => item.Description).IsRequired();
        entity.Property(item => item.Status).HasMaxLength(20).IsRequired();
        entity.HasIndex(item => new { item.UserId, item.CreatedAtUtc });
        entity.HasIndex(item => new { item.Status, item.Priority, item.CreatedAtUtc });
        entity.HasOne(item => item.User)
            .WithMany()
            .HasForeignKey(item => item.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SupportRequestMessageConfiguration : IEntityTypeConfiguration<SupportRequestMessage>
{
    public void Configure(EntityTypeBuilder<SupportRequestMessage> entity)
    {
        entity.ToTable("SupportRequestMessages", "public");
        entity.HasKey(item => item.Id);
        entity.Property(item => item.SenderRole).HasMaxLength(16).IsRequired();
        entity.Property(item => item.SenderDisplayName).HasMaxLength(160).IsRequired();
        entity.Property(item => item.Body).IsRequired();
        entity.HasIndex(item => new { item.SupportRequestId, item.CreatedAtUtc });
        entity.HasOne(item => item.SupportRequest)
            .WithMany(item => item.Messages)
            .HasForeignKey(item => item.SupportRequestId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(item => item.SenderUser)
            .WithMany()
            .HasForeignKey(item => item.SenderUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
