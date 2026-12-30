using FluentValidation;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Comments.Validators;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Features.Tickets.Validators;
using HelpDesk.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<HelpDeskDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new StrictStringEnumConverter<TicketStatus>());
        options.JsonSerializerOptions.Converters.Add(new StrictStringEnumConverter<TicketPriority>());
    });

builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<ICommentService, CommentService>();

builder.Services.AddSingleton<IValidator<CreateTicketDto>, CreateTicketValidator>();
builder.Services.AddSingleton<IValidator<UpdateTicketDto>, UpdateTicketValidator>();
builder.Services.AddSingleton<IValidator<UpdateTicketStatusDto>, UpdateTicketStatusValidator>();
builder.Services.AddSingleton<IValidator<UpdateTicketAssigneeEmailDto>, UpdateTicketAssigneeEmailValidator>();
builder.Services.AddSingleton<IValidator<TicketQuery>, TicketQueryValidator>();

builder.Services.AddSingleton<IValidator<CreateCommentDto>, CreateCommentValidator>();
builder.Services.AddSingleton<IValidator<TicketStatusChangeQuery>, TicketStatusChangeQueryValidator>();
builder.Services.AddSingleton<IValidator<CommentQuery>, CommentQueryValidator>();

builder.Services.AddTransient<StringEnumModelBinder<TicketStatus>>();
builder.Services.AddTransient<StringEnumModelBinder<TicketPriority>>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

app.Run();
