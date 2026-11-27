using System.Collections.Frozen;

namespace HelpDesk.API.Features.Tickets;

public static class TicketStatusTransitions
{
    private static readonly Dictionary<TicketStatus, FrozenSet<TicketStatus>> ValidTransitions = new()
    {
        {   // From 'Open' TO 'InProgress'
            TicketStatus.Open, new HashSet<TicketStatus> { TicketStatus.InProgress }.ToFrozenSet()
        },
        {   // From 'InProgress' TO 'Resolved'
            TicketStatus.InProgress, new HashSet<TicketStatus> { TicketStatus.Resolved }.ToFrozenSet()
        },
        {   // From 'Resolved' TO 'Closed' or 'InProgress'
            TicketStatus.Resolved, new HashSet<TicketStatus> { TicketStatus.Closed, TicketStatus.InProgress }.ToFrozenSet()
        },
        {   // From 'Closed' TO no other status (no valid transitions)
            TicketStatus.Closed, new HashSet<TicketStatus>().ToFrozenSet()
        }
    };
    public static IReadOnlySet<TicketStatus> GetValidStatusTransitions(TicketStatus currentStatus)
    {
        return ValidTransitions.TryGetValue(currentStatus, out var statuses) ? statuses : [];
    }
}
