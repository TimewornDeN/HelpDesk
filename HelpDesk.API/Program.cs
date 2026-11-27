using FluentValidation;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Features.Tickets.Validators;
using HelpDesk.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<HelpDeskDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    });

builder.Services.AddScoped<ITicketService, TicketService>();

builder.Services.AddSingleton<IValidator<CreateTicketDto>, CreateTicketValidator>();
builder.Services.AddSingleton<IValidator<TicketQuery>, TicketQueryValidator>();
builder.Services.AddSingleton<IValidator<UpdateTicketStatusDto>, UpdateTicketStatusValidator>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

app.Run();
