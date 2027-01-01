using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using System.Linq.Expressions;

namespace HelpDesk.API.Mappings;

public class TicketMappings
{
    public static readonly Expression<Func<Ticket, ReturnTicketDto>> MapToReturnTicketDtoExpression = t => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        ReporterEmail = t.ReporterEmail,
        AssigneeEmail = t.AssigneeEmail,
        Priority = t.Priority,
        Status = t.Status,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt,
    };

    public static readonly Func<Ticket, ReturnTicketDto> MapToReturnTicketDto = MapToReturnTicketDtoExpression.Compile();

    public static readonly Expression<Func<Ticket, TicketListItemDto>> MapToTicketListItemDtoExpression = t => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        ReporterEmail = t.ReporterEmail,
        AssigneeEmail = t.AssigneeEmail,
        Priority = t.Priority,
        Status = t.Status,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt,
        CommentsCount = t.Comments.Count,
        StatusChangesCount = t.TicketStatusChanges.Count
    };

    public static readonly Expression<Func<Ticket, TicketStatisticsDto>> MapToTicketStatisticsDtoExpression = t => new()
    {
        CommentsCount = t.Comments.Count,
        StatusChangesCount = t.TicketStatusChanges.Count
    };
}
