using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Mappings;
using HelpDesk.Tests.Customisation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace HelpDesk.Tests.Tickets;

[Collection("Postgres")]
public class TicketServiceTests(PostgresFixture fixture) : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = fixture;
    private readonly FakeTimeProvider _fakeTimeProvider = new();

    public async ValueTask InitializeAsync()
    {
        _fakeTimeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
        await _fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    #region Supporting Methods
    private static CreateTicketDto CreateValidCreateTicketDto(
        int ticketNum = 1, TicketPriority ticketPriority = TicketPriority.Medium) => new()
        {
            Title = $"Test Ticket {ticketNum}",
            Description = $"This is a test ticket num: {ticketNum}.",
            ReporterEmail = $"example{ticketNum}@example.com",
            Priority = ticketPriority
        };

    private static UpdateTicketDto CreateValidUpdateTicketDto(
        int ticketNum = 1, TicketPriority ticketPriority = TicketPriority.Medium) => new()
        {
            Title = $"Updated test Ticket {ticketNum}",
            Description = $"This is a test update-ticket num: {ticketNum}.",
            Priority = ticketPriority
        };

    private static TicketQuery CreateTicketQuery(
        int? page = null, int? pageSize = null,
        TicketStatus? status = null, TicketPriority? priority = null,
        string? assignee = null, string? search = null)
    {
        var ticketQuery = new TicketQuery();

        ticketQuery.Page = page ?? ticketQuery.Page;
        ticketQuery.PageSize = pageSize ?? ticketQuery.PageSize;
        ticketQuery.Status = status ?? ticketQuery.Status;
        ticketQuery.Priority = priority ?? ticketQuery.Priority;
        ticketQuery.Assignee = assignee ?? ticketQuery.Assignee;
        ticketQuery.Search = search ?? ticketQuery.Search;

        return ticketQuery;
    }

    private static TicketStatusChangeQuery CreateTicketStatusChangeQuery(
        int? page = null, int? pageSize = null)
    {
        var ticketStatusChangeQuery = new TicketStatusChangeQuery();

        ticketStatusChangeQuery.Page = page ?? ticketStatusChangeQuery.Page;
        ticketStatusChangeQuery.PageSize = pageSize ?? ticketStatusChangeQuery.PageSize;

        return ticketStatusChangeQuery;
    }

    private async Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.CreateTicketAsync(createTicketDto, TestContext.Current.CancellationToken);
    }

    private async Task<VersionedResult<ReturnTicketDto>?> GetTicketByIdAsync(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.GetTicketByIdAsync(ticketId, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<TicketListItemDto>> GetAllTicketsAsync(TicketQuery ticketQuery)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.GetAllTicketsAsync(ticketQuery, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid ticketId, TicketStatus status)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.UpdateTicketStatusAsync(ticketId, status, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(Guid ticketId, string assigneeEmail)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.UpdateTicketAssigneeEmailAsync(ticketId, assigneeEmail, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<ReturnTicketStatusChangeDto>?> GetAllTicketStatusHistoryAsync(Guid ticketId, TicketStatusChangeQuery ticketStatusChangeQuery)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.GetAllTicketStatusHistoryAsync(ticketId, ticketStatusChangeQuery, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketResult> UpdateTicketAsync(Guid ticketId, UpdateTicketDto updateTicketDto, string ifMatch)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.UpdateTicketAsync(ticketId, updateTicketDto, ifMatch, TestContext.Current.CancellationToken);
    }

    private async Task<TicketStatisticsDto?> GetTicketStatisticsAsync(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.GetTicketStatisticsAsync(ticketId, TestContext.Current.CancellationToken);
    }

    private async Task<int> GetTicketsCountInDatabase()
    {
        await using var context = _fixture.CreateContext();
        return await context.Tickets.CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> GetTicketStatusChangesCountInDatabase()
    {
        await using var context = _fixture.CreateContext();
        return await context.TicketStatusChanges.CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> GetTicketIfMatch(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        uint etag = await context.Tickets.Where(t => t.Id == ticketId).Select(t => t.Version).FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        return ETagHelper.Generate(etag);
    }
    #endregion

    #region GetTicketByIdAsync Tests
    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnTicket_WhenTicketExist()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        // Act
        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().BeNull();
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(nonExistentTicketId);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        versionedReturnedTicketResult.Should().BeNull();

        ticketsCount.Should().Be(0);
    }
    #endregion

    #region CreateTicketAsync Tests
    [Fact]
    public async Task CreateTicketAsync_ShoudlReturnTicket_WhenTicketCreated()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();

        // Act
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        createdTicket.Title.Should().Be(createTicketDto.Title);
        createdTicket.Description.Should().Be(createTicketDto.Description);
        createdTicket.ReporterEmail.Should().Be(createTicketDto.ReporterEmail);
        createdTicket.Priority.Should().Be(createTicketDto.Priority);

        ticketsCount.Should().Be(1);
    }
    #endregion

    #region GetAllTicketsAsync Tests
    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenNoFiltersIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidCreateTicketDto(1);
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidCreateTicketDto(2);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(createTicketDto2);

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        Paginator<TicketListItemDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        TicketListItemDto? ticketListItemDto1 = allTickets.Items.ElementAt(1);
        TicketListItemDto? ticketListItemDto2 = allTickets.Items.ElementAt(0);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);

        ticketListItemDto1.Id.Should().Be(createdTicket1.Id);
        ticketListItemDto1.Title.Should().Be(createdTicket1.Title);
        ticketListItemDto1.Description.Should().Be(createdTicket1.Description);
        ticketListItemDto1.ReporterEmail.Should().Be(createdTicket1.ReporterEmail);
        ticketListItemDto1.AssigneeEmail.Should().BeNull();
        ticketListItemDto1.Priority.Should().Be(createdTicket1.Priority);
        ticketListItemDto1.Status.Should().Be(createdTicket1.Status);
        ticketListItemDto1.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().Be(createdTicket1.UpdatedAt);
        ticketListItemDto1.CommentsCount.Should().Be(0);
        ticketListItemDto1.StatusChangesCount.Should().Be(0);

        ticketListItemDto2.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto2.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto2.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto2.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto2.AssigneeEmail.Should().BeNull();
        ticketListItemDto2.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto2.Status.Should().Be(createdTicket2.Status);
        ticketListItemDto2.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto2.CommentsCount.Should().Be(0);
        ticketListItemDto2.StatusChangesCount.Should().Be(0);

        ticketsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenFiltersIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidCreateTicketDto(1, TicketPriority.Low);
        _ = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidCreateTicketDto(2, TicketPriority.High);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(createTicketDto2);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto3 = CreateValidCreateTicketDto(3, TicketPriority.Low);
        _ = await CreateTicketAsync(createTicketDto3);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto4 = CreateValidCreateTicketDto(4, TicketPriority.High);
        ReturnTicketDto createdTicket4 = await CreateTicketAsync(createTicketDto4);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto5 = CreateValidCreateTicketDto(5, TicketPriority.Low);
        ReturnTicketDto createdTicket5 = await CreateTicketAsync(createTicketDto5);

        await using var arrangeContext = _fixture.CreateContext();
        var ticketsIds = new List<Guid> { createdTicket2.Id, createdTicket4.Id, createdTicket5.Id };
        var tickets = await arrangeContext.Tickets.Where(t => ticketsIds.Contains(t.Id)).ToListAsync(TestContext.Current.CancellationToken);
        tickets.Should().NotBeNull();
        tickets.Count.Should().Be(3);
        foreach (var ticket in tickets)
        {
            ticket.Should().NotBeNull();
            ticket.Status = TicketStatus.Closed;
        }
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        TicketQuery ticketQuery = CreateTicketQuery(2, 1, TicketStatus.Closed, TicketPriority.High);

        // Act
        Paginator<TicketListItemDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        TicketListItemDto? ticketListItemDto = allTickets.Items.ElementAt(0);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().BeNull();
        ticketListItemDto.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto.Status.Should().Be(TicketStatus.Closed);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);

        ticketsCount.Should().Be(5);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenFiltersAssigneeEmailIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidCreateTicketDto(1, TicketPriority.Medium);
        _ = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidCreateTicketDto(2, TicketPriority.Medium);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(createTicketDto2);

        string assigneeEmail = "Assigneetest2@example.com";

        UpdateTicketAssigneeEmailResult? updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket2.Id, assigneeEmail);
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);
        ReturnTicketDto? returnedTicket = updateAssigneeEmailResult.Ticket;
        returnedTicket.Should().NotBeNull();

        TicketQuery ticketQuery = CreateTicketQuery(1, 1, TicketStatus.Open, TicketPriority.Medium, assigneeEmail);

        // Act
        Paginator<TicketListItemDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        TicketListItemDto? ticketListItemDto = allTickets.Items.ElementAt(0);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(returnedTicket.Id);
        ticketListItemDto.Title.Should().Be(returnedTicket.Title);
        ticketListItemDto.Description.Should().Be(returnedTicket.Description);
        ticketListItemDto.ReporterEmail.Should().Be(returnedTicket.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().Be(returnedTicket.AssigneeEmail);
        ticketListItemDto.Priority.Should().Be(returnedTicket.Priority);
        ticketListItemDto.Status.Should().Be(returnedTicket.Status);
        ticketListItemDto.CreatedAt.Should().Be(returnedTicket.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(returnedTicket.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(returnedTicket.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);

        ticketsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenFiltersSearchIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidCreateTicketDto(1, TicketPriority.Medium);
        _ = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidCreateTicketDto(2, TicketPriority.Medium);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(createTicketDto2);

        TicketQuery ticketQuery = CreateTicketQuery(1, 1, TicketStatus.Open, TicketPriority.Medium, null, "TiCkEt 2");

        // Act
        Paginator<TicketListItemDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        TicketListItemDto? ticketListItemDto = allTickets.Items.ElementAt(0);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().Be(createdTicket2.AssigneeEmail);
        ticketListItemDto.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto.Status.Should().Be(createdTicket2.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);

        ticketsCount.Should().Be(2);
    }
    #endregion

    #region UpdateTicketStatusAsync Tests
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed)]
    public async Task UpdateTicketStatusAsync_ShouldReturnStatusSuccessfullyUpdated_WhenTicketStatusIsUpdated(TicketStatus from, TicketStatus to)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketStatusResult updateStatusResult = await UpdateTicketStatusAsync(createdTicket.Id, to);
        ReturnTicketDto? updatedStatusTicket = updateStatusResult.Ticket;

        await using var actContext = _fixture.CreateContext();
        ReturnTicketStatusChangeDto? returnedTicketStatusChangeDto = await actContext.TicketStatusChanges
            .Where(ts => ts.TicketId == createdTicket.Id)
            .Select(TicketStatusChangeMappings.MapToReturnTicketStatusChangeDtoExpression)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        updateStatusResult.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);
        updateStatusResult.Ticket.Should().NotBeNull();
        updateStatusResult.Ticket.Id.Should().Be(createdTicket.Id);
        updateStatusResult.From.Should().BeNull();
        updateStatusResult.To.Should().BeNull();
        updateStatusResult.AvailableTransitions.Should().BeNullOrEmpty();

        updatedStatusTicket.Should().NotBeNull();
        updatedStatusTicket.Id.Should().Be(createdTicket.Id);
        updatedStatusTicket.Title.Should().Be(createdTicket.Title);
        updatedStatusTicket.Description.Should().Be(createdTicket.Description);
        updatedStatusTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedStatusTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        updatedStatusTicket.Priority.Should().Be(createdTicket.Priority);
        updatedStatusTicket.Status.Should().Be(to);
        updatedStatusTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        updatedStatusTicket.UpdatedAt.Should().BeAfter(updatedStatusTicket.CreatedAt);
        updatedStatusTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));

        returnedTicketStatusChangeDto.Should().NotBeNull();
        returnedTicketStatusChangeDto.Id.Should().NotBeEmpty();
        returnedTicketStatusChangeDto.From.Should().Be(from);
        returnedTicketStatusChangeDto.To.Should().Be(to);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(updatedStatusTicket.UpdatedAt);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(updatedStatusTicket.CreatedAt + TimeSpan.FromMinutes(5));

        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(nonExistentTicketId, TicketStatus.InProgress);

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketStatusOutcome.TicketNotFound);
        updateTicketStatus.Ticket.Should().BeNull();
        updateTicketStatus.From.Should().BeNull();
        updateTicketStatus.To.Should().BeNull();
        updateTicketStatus.AvailableTransitions.Should().BeNull();

        ticketsCount.Should().Be(0);
        ticketStatusChangesCount.Should().Be(0);
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.Open)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Open, TicketStatus.Closed)]
    [InlineData(TicketStatus.InProgress, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Open)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Closed)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Open)]
    [InlineData(TicketStatus.Closed, TicketStatus.Closed)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Closed, TicketStatus.Resolved)]
    public async Task UpdateTicketStatusAsync_ShouldReturnInvalidStatusTransition_WhenTransitionIsInvalid(TicketStatus from, TicketStatus to)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketStatusResult updateStatusResult = await UpdateTicketStatusAsync(createdTicket.Id, to);

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        updateStatusResult.Outcome.Should().Be(UpdateTicketStatusOutcome.InvalidStatusTransition);
        updateStatusResult.Ticket.Should().BeNull();
        updateStatusResult.From.Should().Be(from);
        updateStatusResult.To.Should().Be(to);
        updateStatusResult.AvailableTransitions.Should().BeEquivalentTo(TicketStatusTransitions.GetValidStatusTransitions(from));

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(from);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var staleContext = _fixture.CreateContext();
        await staleContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);

        await using (var otherContext = _fixture.CreateContext())
        {
            Ticket? other = await otherContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
            other!.Priority = TicketPriority.High;
            await otherContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Act
        var service = new TicketService(staleContext, _fakeTimeProvider);
        UpdateTicketStatusResult updateStatusResult = await service.UpdateTicketStatusAsync(
            createdTicket.Id, TicketStatus.InProgress, TestContext.Current.CancellationToken);

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        updateStatusResult.Outcome.Should().Be(UpdateTicketStatusOutcome.ConcurrentModification);
        updateStatusResult.Ticket.Should().BeNull();
        updateStatusResult.From.Should().BeNull();
        updateStatusResult.To.Should().BeNull();
        updateStatusResult.AvailableTransitions.Should().BeNull();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(TicketPriority.High);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task UpdateTicketStatusAsync_ShouldReturnStatusSuccessfullyUpdated_WhenStatusChangedACoupleOfTimes(int times)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        // Act
        UpdateTicketStatusResult updateStatusResult = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.InProgress);
        updateStatusResult.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        for (int i = 1; i < times; ++i)
        {
            _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

            TicketStatus next = i % 2 == 0 ? TicketStatus.InProgress : TicketStatus.Resolved;

            UpdateTicketStatusResult updateStatusResultInFor1 = await UpdateTicketStatusAsync(createdTicket.Id, next);
            updateStatusResultInFor1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

            VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
            versionedReturnedTicketResult.Should().NotBeNull();

            string eTag = await GetTicketIfMatch(createdTicket.Id);

            updateStatusResultInFor1.Ticket.Should().BeEquivalentTo(versionedReturnedTicketResult.Item);
            ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);
        }

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(times);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnStatusSuccessfullyUpdated_WhenStatusChangedInVariousTickets()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidCreateTicketDto(1);
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidCreateTicketDto(2);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(createTicketDto2);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketStatusResult updateStatusResult1ForTicket1 = await UpdateTicketStatusAsync(createdTicket1.Id, TicketStatus.InProgress);
        updateStatusResult1ForTicket1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateStatusResult2ForTicket2 = await UpdateTicketStatusAsync(createdTicket2.Id, TicketStatus.InProgress);
        updateStatusResult2ForTicket2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateStatusResult3ForTicket2 = await UpdateTicketStatusAsync(createdTicket2.Id, TicketStatus.Resolved);
        updateStatusResult3ForTicket2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        TicketQuery ticketQuery = CreateTicketQuery();

        Paginator<TicketListItemDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        TicketListItemDto? ticketListItemDto1 = allTickets.Items.ElementAt(0);
        TicketListItemDto? ticketListItemDto2 = allTickets.Items.ElementAt(1);

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);

        ticketListItemDto1.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto1.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto1.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto1.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto1.AssigneeEmail.Should().Be(createdTicket2.AssigneeEmail);
        ticketListItemDto1.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto1.Status.Should().Be(TicketStatus.Resolved);
        ticketListItemDto1.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().BeAfter(createdTicket2.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().Be(createdTicket2.UpdatedAt + TimeSpan.FromMinutes(15));

        ticketListItemDto2.Id.Should().Be(createdTicket1.Id);
        ticketListItemDto2.Title.Should().Be(createdTicket1.Title);
        ticketListItemDto2.Description.Should().Be(createdTicket1.Description);
        ticketListItemDto2.ReporterEmail.Should().Be(createdTicket1.ReporterEmail);
        ticketListItemDto2.AssigneeEmail.Should().Be(createdTicket1.AssigneeEmail);
        ticketListItemDto2.Priority.Should().Be(createdTicket1.Priority);
        ticketListItemDto2.Status.Should().Be(TicketStatus.InProgress);
        ticketListItemDto2.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().BeAfter(createdTicket1.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().Be(createdTicket1.UpdatedAt + TimeSpan.FromMinutes(10));

        ticketsCount.Should().Be(2);
        ticketStatusChangesCount.Should().Be(3);
    }
    #endregion

    #region UpdateTicketAssigneeEmailAsync Tests
    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnAssigneeEmailSuccessfullyUpdated_WhenAssigneeEmailIsUpdated()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        string assigneeEmail = "test@example.com";

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);
        ReturnTicketDto? updatedAssigneeEmailTicket = updateAssigneeEmailResult.Ticket;
        updatedAssigneeEmailTicket.Should().NotBeNull();

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto? returnedTicket = versionedReturnedTicketResult.Item;
        returnedTicket.Should().NotBeNull();

        int ticketsCount = await GetTicketsCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        updatedAssigneeEmailTicket.Id.Should().Be(createdTicket.Id);
        updatedAssigneeEmailTicket.Title.Should().Be(createdTicket.Title);
        updatedAssigneeEmailTicket.Description.Should().Be(createdTicket.Description);
        updatedAssigneeEmailTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedAssigneeEmailTicket.AssigneeEmail.Should().Be(assigneeEmail);
        updatedAssigneeEmailTicket.Priority.Should().Be(createdTicket.Priority);
        updatedAssigneeEmailTicket.Status.Should().Be(createdTicket.Status);
        updatedAssigneeEmailTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        updatedAssigneeEmailTicket.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        updatedAssigneeEmailTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedAssigneeEmailTicket.Should().BeEquivalentTo(returnedTicket);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        string assigneeEmail = "test@example.com";

        // Act
        UpdateTicketAssigneeEmailResult updateTicketStatus = await UpdateTicketAssigneeEmailAsync(nonExistentTicketId, assigneeEmail);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.TicketNotFound);
        updateTicketStatus.Ticket.Should().BeNull();

        ticketsCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnTicketStatusIsClosed_WhenStatusIsClosed()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        string assigneeEmail = "test@example.com";

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.TicketStatusIsClosed);
        updateAssigneeEmailResult.Ticket.Should().BeNull();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().BeNull();
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(TicketStatus.Closed);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var staleContext = _fixture.CreateContext();
        await staleContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);

        await using (var otherContext = _fixture.CreateContext())
        {
            Ticket? other = await otherContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
            other!.Priority = TicketPriority.High;
            await otherContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        string assigneeEmail = "test@example.com";

        // Act
        var service = new TicketService(staleContext, _fakeTimeProvider);
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await service.UpdateTicketAssigneeEmailAsync(
            createdTicket.Id, assigneeEmail, TestContext.Current.CancellationToken);
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.ConcurrentModification);
        updateAssigneeEmailResult.Ticket.Should().BeNull();

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        string eTag = await GetTicketIfMatch(createdTicket.Id);

        // Assert
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().BeNull();
        returnedTicket.Priority.Should().Be(TicketPriority.High);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().Be(eTag);

        ticketsCount.Should().Be(1);
    }
    #endregion

    #region GetAllTicketStatusHistoryAsync Tests
    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnAllTicketStatusHistory_WhenNoFiltersIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketStatusResult updateStatusResult1 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.InProgress);
        updateStatusResult1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateStatusResult2 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.Resolved);
        updateStatusResult2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await GetAllTicketStatusHistoryAsync(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto1 = allTicketStatusHistory.Items.ElementAt(0);
        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto2 = allTicketStatusHistory.Items.ElementAt(1);

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        allTicketStatusHistory.Page.Should().Be(ticketStatusChangeQuery.Page);
        allTicketStatusHistory.PageSize.Should().Be(ticketStatusChangeQuery.PageSize);
        allTicketStatusHistory.TotalCount.Should().Be(2);
        allTicketStatusHistory.Items.Count.Should().Be(2);

        returnedTicketStatusChangeDto1.From.Should().Be(TicketStatus.Open);
        returnedTicketStatusChangeDto1.To.Should().Be(TicketStatus.InProgress);
        returnedTicketStatusChangeDto1.ChangedAt.Should().Be(createdTicket.CreatedAt);

        returnedTicketStatusChangeDto2.From.Should().Be(TicketStatus.InProgress);
        returnedTicketStatusChangeDto2.To.Should().Be(TicketStatus.Resolved);
        returnedTicketStatusChangeDto2.ChangedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));

        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnAllTicketStatusHistory_WhenFiltersIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketStatusResult updateStatusResult1 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.InProgress);
        updateStatusResult1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateStatusResult2 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.Resolved);
        updateStatusResult2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(2, 1);

        // Act
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await GetAllTicketStatusHistoryAsync(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto = allTicketStatusHistory.Items.ElementAt(0);

        int ticketsCount = await GetTicketsCountInDatabase();
        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        allTicketStatusHistory.Page.Should().Be(ticketStatusChangeQuery.Page);
        allTicketStatusHistory.PageSize.Should().Be(ticketStatusChangeQuery.PageSize);
        allTicketStatusHistory.TotalCount.Should().Be(2);
        allTicketStatusHistory.Items.Count.Should().Be(1);

        returnedTicketStatusChangeDto.From.Should().Be(TicketStatus.InProgress);
        returnedTicketStatusChangeDto.To.Should().Be(TicketStatus.Resolved);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));

        ticketsCount.Should().Be(1);
        ticketStatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await GetAllTicketStatusHistoryAsync(nonExistentTicketId, ticketStatusChangeQuery);

        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        allTicketStatusHistory.Should().BeNull();

        ticketStatusChangesCount.Should().Be(0);
    }
    #endregion

    #region UpdateTicketAsync Tests
    [Fact]
    public async Task UpdateTicketAsync_ShouldReturnSuccessfullyUpdated_WhenTicketIsSuccessfullyUpdated()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.Critical);

        string ifMatch = await GetTicketIfMatch(createdTicket.Id);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketResult updateResult = await UpdateTicketAsync(createdTicket.Id, updateTicketDto, ifMatch);
        updateResult.VersionedResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = updateResult.VersionedResult.Item;

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicketById = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateResult.Outcome.Should().Be(UpdateTicketOutcome.SuccessfullyUpdated);

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().NotBeEquivalentTo(ifMatch);
        versionedReturnedTicketResult.Version.Should().Be(updateResult.VersionedResult.Version);

        returnedTicket.Id.Should().NotBeEmpty();
        returnedTicket.Title.Should().Be(updateTicketDto.Title);
        returnedTicket.Description.Should().Be(updateTicketDto.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(updateTicketDto.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        returnedTicket.Should().BeEquivalentTo(returnedTicketById);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        Guid nonExistentTicketId = Guid.NewGuid();

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.Critical);

        string ifMatch = await GetTicketIfMatch(createdTicket.Id);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketResult updateResult = await UpdateTicketAsync(nonExistentTicketId, updateTicketDto, ifMatch);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateResult.Outcome.Should().Be(UpdateTicketOutcome.TicketNotFound);
        updateResult.VersionedResult.Should().BeNull();

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAsync_ShouldReturnTicketStatusIsClosed_WhenTicketStatusIsClosed()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.Critical);

        string ifMatch = await GetTicketIfMatch(createdTicket.Id);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketResult updateResult = await UpdateTicketAsync(createdTicket.Id, updateTicketDto, ifMatch);
        updateResult.Outcome.Should().Be(UpdateTicketOutcome.TicketStatusIsClosed);
        updateResult.VersionedResult.Should().BeNull();

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().BeEquivalentTo(ifMatch);

        returnedTicket.Id.Should().NotBeEmpty();
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(TicketStatus.Closed);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAsync_ShouldReturnPreconditionFailed_WhenTicketIfMatchChanged()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketDto updateTicketDto1 = CreateValidUpdateTicketDto(1, TicketPriority.Critical);
        UpdateTicketDto updateTicketDto2 = CreateValidUpdateTicketDto(2, TicketPriority.Low);

        string ifMatch = await GetTicketIfMatch(createdTicket.Id);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        UpdateTicketResult updateResult1 = await UpdateTicketAsync(createdTicket.Id, updateTicketDto1, ifMatch);
        updateResult1.Outcome.Should().Be(UpdateTicketOutcome.SuccessfullyUpdated);
        updateResult1.VersionedResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = updateResult1.VersionedResult.Item;

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketResult updateResult2 = await UpdateTicketAsync(createdTicket.Id, updateTicketDto2, ifMatch);
        updateResult2.Outcome.Should().Be(UpdateTicketOutcome.PreconditionFailed);
        updateResult2.VersionedResult.Should().BeNull();

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicketById = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().NotBeEquivalentTo(ifMatch);
        versionedReturnedTicketResult.Version.Should().Be(updateResult1.VersionedResult.Version);

        returnedTicketById.Id.Should().NotBeEmpty();
        returnedTicketById.Title.Should().Be(returnedTicket.Title);
        returnedTicketById.Description.Should().Be(returnedTicket.Description);
        returnedTicketById.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicketById.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicketById.Priority.Should().Be(returnedTicket.Priority);
        returnedTicketById.Status.Should().Be(createdTicket.Status);
        returnedTicketById.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicketById.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        returnedTicketById.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        returnedTicketById.Should().BeEquivalentTo(returnedTicket);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.Critical);

        string ifMatch = await GetTicketIfMatch(createdTicket.Id);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        await using var staleContext = _fixture.CreateContext();
        await staleContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);

        UpdateTicketResult updateResult1 = await UpdateTicketAsync(createdTicket.Id, updateTicketDto, ifMatch);
        updateResult1.Outcome.Should().Be(UpdateTicketOutcome.SuccessfullyUpdated);
        updateResult1.VersionedResult.Should().NotBeNull();

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        var service = new TicketService(staleContext, _fakeTimeProvider);
        UpdateTicketResult updateResult2 = await service.UpdateTicketAsync(
            createdTicket.Id, updateTicketDto, ifMatch, TestContext.Current.CancellationToken);

        VersionedResult<ReturnTicketDto>? versionedReturnedTicketResult = await GetTicketByIdAsync(createdTicket.Id);
        versionedReturnedTicketResult.Should().NotBeNull();
        ReturnTicketDto returnedTicket = versionedReturnedTicketResult.Item;

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateResult2.Outcome.Should().Be(UpdateTicketOutcome.ConcurrentModification);
        updateResult2.VersionedResult.Should().BeNull();

        ETagHelper.Generate(versionedReturnedTicketResult.Version).Should().NotBeEquivalentTo(ifMatch);
        versionedReturnedTicketResult.Version.Should().Be(updateResult1.VersionedResult.Version);

        returnedTicket.Id.Should().NotBeEmpty();
        returnedTicket.Title.Should().Be(updateTicketDto.Title);
        returnedTicket.Description.Should().Be(updateTicketDto.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(updateTicketDto.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        returnedTicket.Should().BeEquivalentTo(updateResult1.VersionedResult.Item);

        ticketsCount.Should().Be(1);
    }
    #endregion

    #region GetTicketStatisticsAsync Tests
    [Fact]
    public async Task GetTicketStatisticsAsync_ShouldReturnTicketStatistics_WhenTicketIsExist() 
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        // Act
        TicketStatisticsDto? ticketStatistics = await GetTicketStatisticsAsync(createdTicket.Id);

        // Assert
        ticketStatistics.Should().NotBeNull();
        ticketStatistics.CommentsCount.Should().Be(0);
        ticketStatistics.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetTicketStatisticsAsync_ShouldReturnNull_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        TicketStatisticsDto? ticketStatistics = await GetTicketStatisticsAsync(nonExistentTicketId);

        // Assert
        ticketStatistics.Should().BeNull();
    }
    #endregion
}
