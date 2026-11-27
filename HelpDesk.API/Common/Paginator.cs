namespace HelpDesk.API.Common;

public class Paginator<T>
{
    public IReadOnlyList<T> Items { get; set; } = default!;

    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }
}
