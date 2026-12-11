using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using System.Text.Json;

namespace HelpDesk.Tests.Customisation;

public static class CustomJsonSerializerOptions
{
    public static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web)
        {
            Converters =
            {
                    new StrictStringEnumConverter<TicketStatus>(),
                    new StrictStringEnumConverter<TicketPriority>()
            }
        };
}
