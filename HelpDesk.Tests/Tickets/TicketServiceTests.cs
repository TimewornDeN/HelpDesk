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
    private static CreateTicketDto CreateValidTicketDto(int ticketNum = 1, TicketPriority ticketPriority = TicketPriority.Medium) => new()
    {
        Title = $"Test Ticket {ticketNum}",
        Description = $"This is a test updatedAssigneeEmailTicket num: {ticketNum}.",
        ReporterEmail = $"example{ticketNum}@example.com",
        Priority = ticketPriority
    };

    private static TicketQuery CreateTicketQuery(
        int? page = null, int? pageSize = null, TicketStatus? status = null, TicketPriority? priority = null, string? assignee = null)
    {
        var ticketQuery = new TicketQuery();

        ticketQuery.Page = page ?? ticketQuery.Page;
        ticketQuery.PageSize = pageSize ?? ticketQuery.PageSize;
        ticketQuery.Status = status ?? ticketQuery.Status;
        ticketQuery.Priority = priority ?? ticketQuery.Priority;
        ticketQuery.Assignee = assignee ?? ticketQuery.Assignee;

        return ticketQuery;
    }

    private static TicketStatusChangeQuery CreateTicketStatusChangeQuery(int? page = null, int? pageSize = null) 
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

    private async Task<ReturnTicketDto?> GetTicketByIdAsync(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _fakeTimeProvider);
        return await ticketService.GetTicketByIdAsync(ticketId, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery ticketQuery)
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
    #endregion

    #region GetTicketByIdAsync Tests
    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnTicket_WhenTicketExists()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        // Act
        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().BeNull();
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.UpdatedAt);
        returnedTicket.CommentsCount.Should().Be(0);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(nonExistentTicketId);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        returnedTicket.Should().BeNull();

        ticketsCount.Should().Be(0);
    }
    #endregion

    #region CreateTicketAsync Tests
    [Fact]
    public async Task CreateTicketAsync_ShoudlCreateTicketSuccessfully()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();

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
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenNoFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1);
        ReturnTicketDto ticket1 = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2);
        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        Paginator<ReturnTicketDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(ticket1);
        allTickets.Items.Should().ContainEquivalentOf(ticket2);

        ticketsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Low);
        _ = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2, TicketPriority.High);
        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto3 = CreateValidTicketDto(3, TicketPriority.Low);
        _ = await CreateTicketAsync(createTicketDto3);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto4 = CreateValidTicketDto(4, TicketPriority.High);
        ReturnTicketDto ticket4 = await CreateTicketAsync(createTicketDto4);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto5 = CreateValidTicketDto(5, TicketPriority.Low);
        ReturnTicketDto ticket5 = await CreateTicketAsync(createTicketDto5);

        await using var arrangeContext = _fixture.CreateContext();
        var ticketsIds = new List<Guid> { ticket2.Id, ticket4.Id, ticket5.Id };
        var tickets = await arrangeContext.Tickets.Where(t => ticketsIds.Contains(t.Id)).ToListAsync(TestContext.Current.CancellationToken);
        tickets.Should().NotBeNull();
        foreach (var ticket in tickets)
        {
            ticket.Should().NotBeNull();
            ticket.Status = TicketStatus.Closed;
        }
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        TicketQuery ticketQuery = CreateTicketQuery(2, 1, TicketStatus.Closed, TicketPriority.High);

        // Act
        Paginator<ReturnTicketDto> filteredTickets = await GetAllTicketsAsync(ticketQuery);

        ReturnTicketDto? ticketAfterUpdate = await GetTicketByIdAsync(ticket2.Id);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        ticketAfterUpdate.Should().NotBeNull();

        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(2);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(ticketAfterUpdate);

        ticketsCount.Should().Be(5);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFilterAssigneeEmailIsApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Medium);
        _ = await CreateTicketAsync(createTicketDto1);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2, TicketPriority.Medium);
        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        string assigneeEmail = "Assigneetest2@example.com";

        UpdateTicketAssigneeEmailResult? updatedTicket = await UpdateTicketAssigneeEmailAsync(ticket2.Id, assigneeEmail);
        updatedTicket.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);
        updatedTicket.Ticket.Should().NotBeNull();

        TicketQuery ticketQuery = CreateTicketQuery(1, 1, TicketStatus.Open, TicketPriority.Medium, assigneeEmail);

        // Act
        Paginator<ReturnTicketDto> filteredTickets = await GetAllTicketsAsync(ticketQuery);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(1);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(updatedTicket.Ticket);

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
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(createdTicket.Id, to);
        ReturnTicketDto? returnedTicket = updateTicketStatus.Ticket;

        await using var actContext = _fixture.CreateContext();
        ReturnTicketStatusChangeDto? returnedTicketStatusChangeDto = await actContext.TicketStatusChanges
            .Where(ts => ts.TicketId == createdTicket.Id)
            .Select(TicketStatusChangeMappings.MapToReturnTicketStatusChangeDtoExpression)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

        int ticketsCount = await GetTicketsCountInDatabase();

        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);
        updateTicketStatus.Ticket.Should().NotBeNull();
        updateTicketStatus.Ticket.Id.Should().Be(createdTicket.Id);
        updateTicketStatus.From.Should().BeNull();
        updateTicketStatus.To.Should().BeNull();
        updateTicketStatus.AvailableTransitions.Should().BeNullOrEmpty();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(to);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().BeAfter(returnedTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        returnedTicket.CommentsCount.Should().Be(0);

        returnedTicketStatusChangeDto.Should().NotBeNull();
        returnedTicketStatusChangeDto.Id.Should().NotBeEmpty();
        returnedTicketStatusChangeDto.From.Should().Be(from);
        returnedTicketStatusChangeDto.To.Should().Be(to);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(returnedTicket.UpdatedAt);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(returnedTicket.CreatedAt + TimeSpan.FromMinutes(5));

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
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(createdTicket.Id, to);

        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        int ticketsCount = await GetTicketsCountInDatabase();

        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketStatusOutcome.InvalidStatusTransition);
        updateTicketStatus.Ticket.Should().BeNull();
        updateTicketStatus.From.Should().Be(from);
        updateTicketStatus.To.Should().Be(to);
        updateTicketStatus.AvailableTransitions.Should().BeEquivalentTo(TicketStatusTransitions.GetValidStatusTransitions(from));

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
        returnedTicket.CommentsCount.Should().Be(0);

        ticketsCount.Should().Be(1);

        ticketStatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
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
        UpdateTicketStatusResult result = await service.UpdateTicketStatusAsync(
            createdTicket.Id, TicketStatus.InProgress, TestContext.Current.CancellationToken);

        int ticketsCount = await GetTicketsCountInDatabase();

        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        result.Outcome.Should().Be(UpdateTicketStatusOutcome.ConcurrentModification);
        result.Ticket.Should().BeNull();
        result.From.Should().BeNull();
        result.To.Should().BeNull();
        result.AvailableTransitions.Should().BeNull();

        ticketsCount.Should().Be(1);

        ticketStatusChangesCount.Should().Be(0);
    }
    #endregion

    #region UpdateTicketAssigneeEmailAsync Tests
    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnAssigneeEmailSuccessfullyUpdated_WhenAssigneeEmailIsUpdated()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        string assigneeEmail = "test@example.com";

        // Act
        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);

        ReturnTicketDto? updatedAssigneeEmailTicket = updateAssigneeEmailResult.Ticket;

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);

        updatedAssigneeEmailTicket.Should().NotBeNull();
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
        updatedAssigneeEmailTicket.CommentsCount.Should().Be(0);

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
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnAssigneeEmailIsAlreadyFinal_WhenStatusIsClosed()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        string assigneeEmail = "test@example.com";

        // Act
        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);

        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailIsAlreadyFinal);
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
        returnedTicket.CommentsCount.Should().Be(0);

        ticketsCount.Should().Be(1);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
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
        UpdateTicketAssigneeEmailResult result = await service.UpdateTicketAssigneeEmailAsync(
            createdTicket.Id, assigneeEmail, TestContext.Current.CancellationToken);

        int ticketsCount = await GetTicketsCountInDatabase();

        // Assert
        result.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.ConcurrentModification);
        result.Ticket.Should().BeNull();

        ticketsCount.Should().Be(1);
    }
    #endregion

    #region GetAllTicketStatusHistoryAsync Tests
    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnAllTicketStatusHistory_WhenNoFiltersAreApplied() 
    {
        // Act
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketStatusResult updateTicketStatus1 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatus1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateTicketStatus2 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatus2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await GetAllTicketStatusHistoryAsync(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto1 = allTicketStatusHistory.Items.ElementAt(0);
        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto2 = allTicketStatusHistory.Items.ElementAt(1);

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

        ticketStatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnAllTicketStatusHistory_WhenFiltersAreApplied() 
    {
        // Act
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        ReturnTicketDto createdTicket = await CreateTicketAsync(createTicketDto);

        UpdateTicketStatusResult updateTicketStatus1 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatus1.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        UpdateTicketStatusResult updateTicketStatus2 = await UpdateTicketStatusAsync(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatus2.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(2, 1);

        // Act
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory = await GetAllTicketStatusHistoryAsync(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto = allTicketStatusHistory.Items.ElementAt(0);

        int ticketStatusChangesCount = await GetTicketStatusChangesCountInDatabase();

        // Assert
        allTicketStatusHistory.Page.Should().Be(ticketStatusChangeQuery.Page);
        allTicketStatusHistory.PageSize.Should().Be(ticketStatusChangeQuery.PageSize);
        allTicketStatusHistory.TotalCount.Should().Be(2);
        allTicketStatusHistory.Items.Count.Should().Be(1);

        returnedTicketStatusChangeDto.From.Should().Be(TicketStatus.InProgress);
        returnedTicketStatusChangeDto.To.Should().Be(TicketStatus.Resolved);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));

        ticketStatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetAllTicketStatusHistoryAsync_ShouldReturnNull_WhenTicketDoesNotExists() 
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
}
