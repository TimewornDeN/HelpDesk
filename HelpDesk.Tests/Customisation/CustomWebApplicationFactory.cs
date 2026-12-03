using HelpDesk.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace HelpDesk.Tests.Customisation;

public sealed class CustomWebApplicationFactory(PostgresFixture postgresFixture) : WebApplicationFactory<Program>
{
    private readonly PostgresFixture _postgresFixture = postgresFixture;

    public FakeTimeProvider FakeTimeProvider { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<HelpDeskDbContext>>();
            services.RemoveAll<TimeProvider>();

            services.AddSingleton<TimeProvider>(FakeTimeProvider);

            services.AddDbContext<HelpDeskDbContext>(options =>
            {
                options.UseNpgsql(
                    _postgresFixture.ConnectionString,
                    npgsql => npgsql.MigrationsAssembly("HelpDesk.API"));
            });
        });
    }
}