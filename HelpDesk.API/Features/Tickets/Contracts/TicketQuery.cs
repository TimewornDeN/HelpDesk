using HelpDesk.API.Common;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.API.Features.Tickets.Contracts;

public class TicketQuery
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    [ModelBinder(BinderType = typeof(StringEnumModelBinder<TicketStatus>))]
    public TicketStatus? Status { get; set; } = null;

    [ModelBinder(BinderType = typeof(StringEnumModelBinder<TicketPriority>))]
    public TicketPriority? Priority { get; set; } = null;
}
