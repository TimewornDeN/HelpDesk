using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HelpDesk.API.Features.Tickets;

public class TicketService(HelpDeskDbContext context, TimeProvider timeProvider) : ITicketService
{
    private readonly HelpDeskDbContext _context = context;
    private readonly TimeProvider _timeProvider = timeProvider;

    private static readonly Expression<Func<Ticket, ReturnTicketDto>> MapToReturnTicketDtoExpression = t => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        ReporterEmail = t.ReporterEmail,
        Priority = t.Priority,
        Status = t.Status,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt,
        CommentsCount = t.Comments.Count
    };

    // CommentsCount is 0 here because Comments is not loaded; callers that return an existing ticket must set it from the database.
    private static readonly Func<Ticket, ReturnTicketDto> MapToReturnTicketDto = MapToReturnTicketDtoExpression.Compile();

    public Task<ReturnTicketDto?> GetTicketByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _context.Tickets
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(MapToReturnTicketDtoExpression)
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

        return MapToReturnTicketDto(createdTicket);
    }

    public async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery query, CancellationToken cancellationToken)
    {
        IQueryable<Ticket> ticketsQuery = _context.Tickets.AsNoTracking();

        if (query.Status.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Status == query.Status.Value);
        }

        if (query.Priority.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Priority == query.Priority.Value);
        }

        ticketsQuery = ticketsQuery.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id);

        int totalCount = await ticketsQuery.CountAsync(cancellationToken);

        return new Paginator<ReturnTicketDto>
        {
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            Items = await ticketsQuery
                .Select(MapToReturnTicketDtoExpression)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken)
        };
    }

    public async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid id, TicketStatus status, CancellationToken cancellationToken)
    {
        Ticket? ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (ticket is null)
        {
            return UpdateTicketStatusResult.NotFound();
        }

        IReadOnlySet<TicketStatus> validTransitions = TicketStatusTransitions.GetValidStatusTransitions(ticket.Status);

        if (!validTransitions.Contains(status))
        {
            return UpdateTicketStatusResult.InvalidTransition(ticket.Status, status, validTransitions);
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

        ReturnTicketDto dto = MapToReturnTicketDto(ticket);
        dto.CommentsCount = await _context.Comments.CountAsync(c => c.TicketId == id, cancellationToken);

        return UpdateTicketStatusResult.Success(dto);
    }
}
