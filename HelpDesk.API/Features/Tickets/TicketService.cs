using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Infrastructure.Persistence;
using HelpDesk.API.Mappings;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.API.Features.Tickets;

public class TicketService(HelpDeskDbContext context, TimeProvider timeProvider) : ITicketService
{
    private readonly HelpDeskDbContext _context = context;
    private readonly TimeProvider _timeProvider = timeProvider;

    private Task<int> GetTicketCommentsCountAsync(Guid ticketId, CancellationToken cancellationToken)
        => _context.Comments.CountAsync(c => c.TicketId == ticketId, cancellationToken);

    public Task<ReturnTicketDto?> GetTicketByIdAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        return _context.Tickets
            .AsNoTracking()
            .Where(t => t.Id == ticketId)
            .Select(TicketMappings.MapToReturnTicketDtoExpression)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto, CancellationToken cancellationToken)
    {
        DateTimeOffset utcNow = _timeProvider.GetUtcNow();

        Ticket createdTicket = _context.Tickets.Add(new Ticket
        {
            Id = Guid.CreateVersion7(),
            Title = createTicketDto.Title,
            Description = createTicketDto.Description,
            ReporterEmail = createTicketDto.ReporterEmail,
            Priority = createTicketDto.Priority!.Value,
            Status = TicketStatus.Open,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        }).Entity;

        await _context.SaveChangesAsync(cancellationToken);

        return TicketMappings.MapToReturnTicketDto(createdTicket);
    }

    public async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery ticketQuery, CancellationToken cancellationToken)
    {
        IQueryable<Ticket> ticketsQuery = _context.Tickets.AsNoTracking();

        if (ticketQuery.Status.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Status == ticketQuery.Status.Value);
        }

        if (ticketQuery.Priority.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Priority == ticketQuery.Priority.Value);
        }

        if (ticketQuery.Assignee is not null) 
        {
            ticketsQuery = ticketsQuery.Where(t => t.AssigneeEmail == ticketQuery.Assignee);
        }

        ticketsQuery = ticketsQuery.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id);

        int totalCount = await ticketsQuery.CountAsync(cancellationToken);

        return new Paginator<ReturnTicketDto>
        {
            Page = ticketQuery.Page,
            PageSize = ticketQuery.PageSize,
            TotalCount = totalCount,
            Items = await ticketsQuery
                .Select(TicketMappings.MapToReturnTicketDtoExpression)
                .Skip((ticketQuery.Page - 1) * ticketQuery.PageSize)
                .Take(ticketQuery.PageSize)
                .ToListAsync(cancellationToken)
        };
    }

    public async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid ticketId, TicketStatus status, CancellationToken cancellationToken)
    {
        Ticket? ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return UpdateTicketStatusResult.TicketNotFound();
        }

        IReadOnlySet<TicketStatus> validTransitions = TicketStatusTransitions.GetValidStatusTransitions(ticket.Status);

        if (!validTransitions.Contains(status))
        {
            return UpdateTicketStatusResult.InvalidStatusTransition(ticket.Status, status, validTransitions);
        }

        ticket.Status = status;
        ticket.UpdatedAt = _timeProvider.GetUtcNow();

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UpdateTicketStatusResult.ConcurrentModification();
        }

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = await GetTicketCommentsCountAsync(ticketId, cancellationToken);

        return UpdateTicketStatusResult.StatusSuccessfullyUpdated(dto);
    }

    public async Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(
        Guid ticketId, string assigneeEmail, CancellationToken cancellationToken)
    {
        Ticket? ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return UpdateTicketAssigneeEmailResult.TicketNotFound();
        }

        if (ticket.Status is TicketStatus.Closed) 
        {
            return UpdateTicketAssigneeEmailResult.AssigneeEmailIsAlreadyFinal();
        }

        ticket.AssigneeEmail = assigneeEmail;
        ticket.UpdatedAt = _timeProvider.GetUtcNow();

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UpdateTicketAssigneeEmailResult.ConcurrentModification();
        }

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = await GetTicketCommentsCountAsync(ticketId, cancellationToken);

        return UpdateTicketAssigneeEmailResult.AssigneeEmailSuccessfullyUpdated(dto);
    }
}
