using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Infrastructure.Persistence;
using HelpDesk.API.Mappings;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.API.Features.Tickets;

public class TicketService(HelpDeskDbContext context, TimeProvider timeProvider) : ITicketService
{
    private record TicketCounts(int CommentsCount, int StatusChangesCount);

    private readonly HelpDeskDbContext _context = context;
    private readonly TimeProvider _timeProvider = timeProvider;

    private Task<bool> IsTicketExist(Guid ticketId, CancellationToken cancellationToken)
        => _context.Tickets.AnyAsync(t => t.Id == ticketId, cancellationToken);

    private Task<TicketCounts> GetTicketCountsAsync(Guid ticketId, CancellationToken cancellationToken)
        => _context.Tickets
            .Where(t => t.Id == ticketId)
            .Select(t => new TicketCounts(
                CommentsCount: t.Comments.Count(),
                StatusChangesCount: t.TicketStatusChanges.Count()))
            .FirstAsync(cancellationToken);

    public async Task<VersionedResult<ReturnTicketDto>?> GetTicketByIdAsync(Guid ticketId, CancellationToken cancellationToken) 
    {
        Ticket? ticket = await _context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null) 
        {
            return null;
        }

        TicketCounts ticketCounts = await GetTicketCountsAsync(ticket.Id, cancellationToken);

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = ticketCounts.CommentsCount;
        dto.StatusChangesCount = ticketCounts.StatusChangesCount;

        return new VersionedResult<ReturnTicketDto>(
               Item: dto,
               Version: ticket.Version);
    }

    public async Task<ReturnTicketDto> CreateTicketAsync(
        CreateTicketDto createTicketDto, CancellationToken cancellationToken)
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

    public async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(
        TicketQuery ticketQuery, CancellationToken cancellationToken)
    {
        IQueryable<Ticket> ticketsQuery = _context.Tickets
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id);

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

    public async Task<UpdateTicketResult> UpdateTicketAsync(
        Guid ticketId, UpdateTicketDto updateTicketDto, string ifMatch, CancellationToken cancellationToken)
    {
        Ticket? ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return UpdateTicketResult.TicketNotFound();
        }

        if (ticket.Status is TicketStatus.Closed) 
        {
            return UpdateTicketResult.TicketStatusIsClosed();
        }

        string currentETag = ETagHelper.Generate(ticket.Version);

        if (!string.Equals(ifMatch, currentETag, StringComparison.Ordinal))
        {
            return UpdateTicketResult.PreconditionFailed();
        }

        ticket.Title = updateTicketDto.Title;
        ticket.Description = updateTicketDto.Description;
        ticket.Priority = updateTicketDto.Priority!.Value;
        ticket.UpdatedAt = _timeProvider.GetUtcNow();

        TicketCounts ticketCounts = await GetTicketCountsAsync(ticket.Id, cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UpdateTicketResult.ConcurrentModification();
        }

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = ticketCounts.CommentsCount;
        dto.StatusChangesCount = ticketCounts.StatusChangesCount;

        return UpdateTicketResult.SuccessfullyUpdated(new VersionedResult<ReturnTicketDto>(
               Item: dto,
               Version: ticket.Version));
    }

    public async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(
        Guid ticketId, TicketStatus status, CancellationToken cancellationToken)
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

        DateTimeOffset utcNow = _timeProvider.GetUtcNow();

        _context.TicketStatusChanges.Add(new TicketStatusChange
        {
            Id = Guid.CreateVersion7(),
            From = ticket.Status,
            To = status,
            ChangedAt = utcNow,
            TicketId = ticket.Id
        });

        ticket.Status = status;
        ticket.UpdatedAt = utcNow;

        TicketCounts ticketCounts = await GetTicketCountsAsync(ticket.Id, cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UpdateTicketStatusResult.ConcurrentModification();
        }

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = ticketCounts.CommentsCount;
        dto.StatusChangesCount = ticketCounts.StatusChangesCount + 1;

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
            return UpdateTicketAssigneeEmailResult.TicketStatusIsClosed();
        }

        DateTimeOffset utcNow = _timeProvider.GetUtcNow();

        ticket.AssigneeEmail = assigneeEmail;
        ticket.UpdatedAt = utcNow;

        TicketCounts ticketCounts = await GetTicketCountsAsync(ticket.Id, cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UpdateTicketAssigneeEmailResult.ConcurrentModification();
        }

        ReturnTicketDto dto = TicketMappings.MapToReturnTicketDto(ticket);
        dto.CommentsCount = ticketCounts.CommentsCount;
        dto.StatusChangesCount = ticketCounts.StatusChangesCount;

        return UpdateTicketAssigneeEmailResult.AssigneeEmailSuccessfullyUpdated(dto);
    }

    public async Task<Paginator<ReturnTicketStatusChangeDto>?> GetAllTicketStatusHistoryAsync(
        Guid ticketId, TicketStatusChangeQuery ticketStatusChangeQuery, CancellationToken cancellationToken)
    {
        if (!await IsTicketExist(ticketId, cancellationToken))
        {
            return null;
        }

        IQueryable<TicketStatusChange> ticketStatusChangesQuery = _context.TicketStatusChanges
            .AsNoTracking()
            .Where(ts => ts.TicketId == ticketId)
            .OrderBy(ts => ts.ChangedAt)
            .ThenBy(ts => ts.Id);

        int totalCount = await ticketStatusChangesQuery.CountAsync(cancellationToken);

        return new Paginator<ReturnTicketStatusChangeDto>
        {
            Page = ticketStatusChangeQuery.Page,
            PageSize = ticketStatusChangeQuery.PageSize,
            TotalCount = totalCount,
            Items = await ticketStatusChangesQuery
                .Select(TicketStatusChangeMappings.MapToReturnTicketStatusChangeDtoExpression)
                .Skip((ticketStatusChangeQuery.Page - 1) * ticketStatusChangeQuery.PageSize)
                .Take(ticketStatusChangeQuery.PageSize)
                .ToListAsync(cancellationToken)
        };
    }
}
