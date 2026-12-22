using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public interface ITicketService
{
    Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto, CancellationToken cancellationToken);

    Task<ReturnTicketDto?> GetTicketByIdAsync(Guid ticketId, CancellationToken cancellationToken);

    Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery ticketQuery, CancellationToken cancellationToken);

    Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid ticketId, TicketStatus status, CancellationToken cancellationToken);

    Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(Guid ticketId, string assigneeEmail, CancellationToken cancellationToken);

    Task<Paginator<ReturnTicketStatusChangeDto>?> GetAllTicketStatusHistoryAsync(Guid ticketId, TicketStatusChangeQuery ticketStatusHistoryQuery, CancellationToken cancellationToken);
}
