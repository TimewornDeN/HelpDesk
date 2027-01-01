using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;

namespace HelpDesk.API.Features.Tickets;

public interface ITicketService
{
    Task<VersionedResult<ReturnTicketDto>?> GetTicketByIdAsync(Guid ticketId, CancellationToken cancellationToken);

    Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto, CancellationToken cancellationToken);

    Task<Paginator<TicketListItemDto>> GetAllTicketsAsync(TicketQuery ticketQuery, CancellationToken cancellationToken);

    Task<UpdateTicketResult> UpdateTicketAsync(Guid ticketId, UpdateTicketDto updateTicketDto, string ifMatch, CancellationToken cancellationToken);

    Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid ticketId, TicketStatus status, CancellationToken cancellationToken);

    Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(Guid ticketId, string assigneeEmail, CancellationToken cancellationToken);

    Task<Paginator<ReturnTicketStatusChangeDto>?> GetAllTicketStatusHistoryAsync(Guid ticketId, TicketStatusChangeQuery ticketStatusChangeQuery, CancellationToken cancellationToken);

    Task<TicketStatisticsDto?> GetTicketStatisticsAsync(Guid ticketId, CancellationToken cancellationToken);
}
