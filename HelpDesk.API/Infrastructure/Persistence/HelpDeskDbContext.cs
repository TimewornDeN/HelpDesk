using HelpDesk.API.Features.Tickets;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.API.Infrastructure.Persistence
{
    public class HelpDeskDbContext(DbContextOptions<HelpDeskDbContext> options) : DbContext(options)
    {
        public DbSet<Ticket> Tickets => Set<Ticket>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(HelpDeskDbContext).Assembly);
        }
    }
}
