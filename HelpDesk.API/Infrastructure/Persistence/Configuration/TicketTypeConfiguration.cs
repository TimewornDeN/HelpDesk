using HelpDesk.API.Features.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.API.Infrastructure.Persistence.Configuration;

public class TicketTypeConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder
            .Property(t => t.Title)
            .HasMaxLength(100);

        builder
            .Property(t => t.Description)
            .HasMaxLength(2000);

        builder
            .Property(t => t.ReporterEmail)
            .HasMaxLength(254);

        builder
            .Property(t => t.AssigneeEmail)
            .HasMaxLength(254);

        builder
            .Property(t => t.Priority)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder
            .Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder
            .Property(b => b.Version)
            .IsRowVersion();
    }
}
