using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace HelpDesk.Tests.Tickets;

[Collection("Postgres")]
public class TicketServiceTests(PostgresFixture fixture) : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = fixture;
    private readonly FakeTimeProvider _timeProvider = new();

    public async ValueTask InitializeAsync()
    {
        _timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
        await _fixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    #region Supporting Methods
    private static CreateTicketDto CreateValidTicketDto() => new()
    {
        Title = "Test Ticket",
        Description = "This is a test ticket.",
        ReporterEmail = "example@example.com",
        Priority = TicketPriority.Medium
    };
    private async Task<ReturnTicketDto> CreateTicketAsync(CreateTicketDto createTicketDto)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.CreateTicketAsync(createTicketDto, TestContext.Current.CancellationToken);
    }

    private async Task<ReturnTicketDto?> GetTicketByIdAsync(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.GetTicketByIdAsync(ticketId, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery ticketQuery)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.GetAllTicketsAsync(ticketQuery, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid id, TicketStatus status) 
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.UpdateTicketStatusAsync(id, status, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketAssigneeEmailResult> UpdateTicketAssigneeEmailAsync(Guid id, string assigneeEmail) 
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.UpdateTicketAssigneeEmailAsync(id, assigneeEmail, TestContext.Current.CancellationToken);
    }
    #endregion

    #region GetTicketByIdAsync Tests
    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnTicket_WhenTicketExists()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        // Act
        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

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
    }

    [Fact]
    public async Task GetTicketByIdAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(nonExistentTicketId);

        // Assert
        returnedTicket.Should().BeNull();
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

        // Assert
        createdTicket.Title.Should().Be(createTicketDto.Title);
        createdTicket.Description.Should().Be(createTicketDto.Description);
        createdTicket.ReporterEmail.Should().Be(createTicketDto.ReporterEmail);
        createdTicket.Priority.Should().Be(createTicketDto.Priority);
    }
    #endregion

    #region GetAllTicketsAsync Tests
    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenNoFiltersAreApplied()
    {
        // Arrange
        var createTicketDto1 = new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        };
        var createTicketDto2 = new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        };

        ReturnTicketDto ticket1 = await CreateTicketAsync(createTicketDto1);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        var ticketQuery = new TicketQuery();

        // Act
        Paginator<ReturnTicketDto> allTickets = await GetAllTicketsAsync(ticketQuery);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(ticket1);
        allTickets.Items.Should().ContainEquivalentOf(ticket2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFiltersAreApplied()
    {
        // Arrange
        var createTicketDto1 = new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        };
        var createTicketDto2 = new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        };
        var createTicketDto3 = new CreateTicketDto
        {
            Title = "Ticket 3",
            Description = "Description 3",
            ReporterEmail = "test3@example.com",
            Priority = TicketPriority.Low
        };
        var createTicketDto4 = new CreateTicketDto
        {
            Title = "Ticket 4",
            Description = "Description 4",
            ReporterEmail = "test4@example.com",
            Priority = TicketPriority.High
        };
        var createTicketDto5 = new CreateTicketDto
        {
            Title = "Ticket 5",
            Description = "Description 5",
            ReporterEmail = "test5@example.com",
            Priority = TicketPriority.Low
        };

        _ = await CreateTicketAsync(createTicketDto1);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        _ = await CreateTicketAsync(createTicketDto3);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto ticket4 = await CreateTicketAsync(createTicketDto4);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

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

        var ticketQuery = new TicketQuery
        {
            Page = 2,
            PageSize = 1,
            Status = TicketStatus.Closed,
            Priority = TicketPriority.High
        };

        // Act
        Paginator<ReturnTicketDto> filteredTickets = await GetAllTicketsAsync(ticketQuery);

        ReturnTicketDto? ticketAfterUpdate = await GetTicketByIdAsync(ticket2.Id);

        // Assert
        ticketAfterUpdate.Should().NotBeNull();
        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(2);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(ticketAfterUpdate);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFilterAssigneeEmailIsApplied() 
    {
        // Arrange
        var createTicketDto1 = new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.High
        };
        var createTicketDto2 = new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        };

        _ = await CreateTicketAsync(createTicketDto1);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto ticket2 = await CreateTicketAsync(createTicketDto2);

        string assigneeEmail = "Assigneetest2@example.com";

        UpdateTicketAssigneeEmailResult? updatedTicket = await UpdateTicketAssigneeEmailAsync(ticket2.Id, assigneeEmail);
        updatedTicket.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);
        updatedTicket.Ticket.Should().NotBeNull();

        var ticketQuery = new TicketQuery
        {
            Page = 1,
            PageSize = 1,
            Status = TicketStatus.Open,
            Priority = TicketPriority.High,
            Assignee = assigneeEmail
        };

        // Act
        Paginator<ReturnTicketDto> filteredTickets = await GetAllTicketsAsync(ticketQuery);

        // Assert
        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(1);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(updatedTicket.Ticket);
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
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(createdTicket.Id, to);
        ReturnTicketDto? returnedTicket = updateTicketStatus.Ticket;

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
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(nonExistentTicketId, TicketStatus.InProgress);

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketStatusOutcome.TicketNotFound);
        updateTicketStatus.Ticket.Should().BeNull();
        updateTicketStatus.From.Should().BeNull();
        updateTicketStatus.To.Should().BeNull();
        updateTicketStatus.AvailableTransitions.Should().BeNull();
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
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketStatusResult updateTicketStatus = await UpdateTicketStatusAsync(createdTicket.Id, to);

        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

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
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        await using var staleContext = _fixture.CreateContext();
        await staleContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);

        await using (var otherContext = _fixture.CreateContext())
        {
            Ticket? other = await otherContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
            other!.Priority = TicketPriority.High;
            await otherContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Act
        var service = new TicketService(staleContext, _timeProvider);
        UpdateTicketStatusResult result = await service.UpdateTicketStatusAsync(
            createdTicket.Id, TicketStatus.InProgress, TestContext.Current.CancellationToken);

        // Assert
        result.Outcome.Should().Be(UpdateTicketStatusOutcome.ConcurrentModification);
        result.Ticket.Should().BeNull();
        result.From.Should().BeNull();
        result.To.Should().BeNull();
        result.AvailableTransitions.Should().BeNull();
    }
    #endregion

    #region UpdateTicketAssigneeEmailAsync Tests
    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnAssigneeEmailSuccessfullyUpdated_WhenAssigneeEmailIsUpdated() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        string assigneeEmail = "test@example.com";

        // Act
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);

        ReturnTicketDto? ticket = updateAssigneeEmailResult.Ticket;

        // Assert
        updateAssigneeEmailResult.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.AssigneeEmailSuccessfullyUpdated);
        ticket.Should().NotBeNull();
        ticket.Id.Should().Be(createdTicket.Id);
        ticket.Title.Should().Be(createdTicket.Title);
        ticket.Description.Should().Be(createdTicket.Description);
        ticket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        ticket.AssigneeEmail.Should().Be(assigneeEmail);
        ticket.Priority.Should().Be(createdTicket.Priority);
        ticket.Status.Should().Be(createdTicket.Status);
        ticket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        ticket.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        ticket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        ticket.CommentsCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        string assigneeEmail = "test@example.com";

        // Act
        UpdateTicketAssigneeEmailResult updateTicketStatus = await UpdateTicketAssigneeEmailAsync(nonExistentTicketId, assigneeEmail);

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.TicketNotFound);
        updateTicketStatus.Ticket.Should().BeNull();
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnAssigneeEmailIsAlreadyFinal_WhenStatusIsClosed() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

        await using var arrangeContext = _fixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        string assigneeEmail = "test@example.com";

        // Act
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        UpdateTicketAssigneeEmailResult updateAssigneeEmailResult = await UpdateTicketAssigneeEmailAsync(createdTicket.Id, assigneeEmail);

        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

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
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmailAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(CreateValidTicketDto());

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
        var service = new TicketService(staleContext, _timeProvider);
        UpdateTicketAssigneeEmailResult result = await service.UpdateTicketAssigneeEmailAsync(
            createdTicket.Id, assigneeEmail, TestContext.Current.CancellationToken);

        // Assert
        result.Outcome.Should().Be(UpdateTicketAssigneeEmailOutcome.ConcurrentModification);
        result.Ticket.Should().BeNull();
    }
    #endregion
}
