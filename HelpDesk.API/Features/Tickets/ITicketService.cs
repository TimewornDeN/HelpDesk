using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public interface ITicketService
{
    Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto, CancellationToken cancellationToken);

    Task<ReturnTicketDto?> GetTicketByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery ticketQuery, CancellationToken cancellationToken);

    Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid id, TicketStatus status, CancellationToken cancellationToken);

    Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(Guid id, string assigneeEmail, CancellationToken cancellationToken);
}
