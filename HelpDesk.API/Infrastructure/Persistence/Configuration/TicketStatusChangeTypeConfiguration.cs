using HelpDesk.API.Features.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.API.Infrastructure.Persistence.Configuration;

public class TicketStatusChangeTypeConfiguration : IEntityTypeConfiguration<TicketStatusChange>
{
    public void Configure(EntityTypeBuilder<TicketStatusChange> builder)
    {
        builder
            .HasOne(ts => ts.Ticket)
            .WithMany(ts => ts.TicketStatusChanges)
            .HasForeignKey(ts => ts.TicketId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder
            .Property(ts => ts.From)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder
            .Property(ts => ts.To)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder
            .HasIndex(ts => new { ts.TicketId, ts.ChangedAt, ts.Id });
    }
}
