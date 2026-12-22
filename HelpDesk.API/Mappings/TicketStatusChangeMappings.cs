using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using System.Linq.Expressions;

namespace HelpDesk.API.Mappings;

public static class TicketStatusChangeMappings
{
    public static readonly Expression<Func<TicketStatusChange, ReturnTicketStatusChangeDto>> MapToReturnTicketStatusChangeDtoExpression = ts => new()
    {
        Id = ts.Id,
        From = ts.From,
        To = ts.To,
        ChangedAt = ts.ChangedAt
    };

    public static readonly Func<TicketStatusChange, ReturnTicketStatusChangeDto> MapToReturnTicketStatusChangeDto = MapToReturnTicketStatusChangeDtoExpression.Compile();
}
