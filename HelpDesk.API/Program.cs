using FluentValidation;
using HelpDesk.API.Common;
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

builder.Services.AddSingleton<TimeProvider>();
builder.Services.AddSingleton<IValidator<CreateTicketDto>, CreateTicketValidator>();
builder.Services.AddSingleton<IValidator<TicketQuery>, TicketQueryValidator>();
builder.Services.AddSingleton<IValidator<UpdateTicketStatusDto>, UpdateTicketStatusValidator>();

builder.Services.AddTransient<StringEnumModelBinder<TicketStatus>>();
builder.Services.AddTransient<StringEnumModelBinder<TicketPriority>>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

app.Run();
