namespace HelpDesk.API.Common;

public sealed record VersionedResult<T>(
    T Item,
    uint Version
);
