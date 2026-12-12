using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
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

    private async Task<Paginator<ReturnTicketDto>> GetAllTicketsAsync(TicketQuery query)
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.GetAllTicketsAsync(query, TestContext.Current.CancellationToken);
    }

    private async Task<UpdateTicketStatusResult> UpdateTicketStatusAsync(Guid id, TicketStatus status) 
    {
        await using var context = _fixture.CreateContext();
        var ticketService = new TicketService(context, _timeProvider);
        return await ticketService.UpdateTicketStatusAsync(id, status, TestContext.Current.CancellationToken);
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
        var createTicketDto = CreateValidTicketDto();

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
        var ticket1 = await CreateTicketAsync(new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        });

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        var ticket2 = await CreateTicketAsync(new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        });

        // Act
        Paginator<ReturnTicketDto> allTickets = await GetAllTicketsAsync(new TicketQuery());

        // Assert
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(ticket1);
        allTickets.Items.Should().ContainEquivalentOf(ticket2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFiltersAreApplied()
    {
        // Arrange
        _ = await CreateTicketAsync(new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        });

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        var ticket2 = await CreateTicketAsync(new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        });

        // Act
        Paginator<ReturnTicketDto> filteredTickets = await GetAllTicketsAsync(new TicketQuery
        {
            Page = 1,
            PageSize = 10,
            Status = TicketStatus.Open,
            Priority = TicketPriority.High
        });

        // Assert
        filteredTickets.TotalCount.Should().Be(1);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(ticket2);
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

        ReturnTicketDto? returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        // Assert
        updateTicketStatus.Outcome.Should().Be(UpdateTicketStatusOutcome.StatusSuccessfullyUpdated);
        updateTicketStatus.Ticket.Should().NotBeNull();
        updateTicketStatus.Ticket.Id.Should().Be(createdTicket.Id);
        updateTicketStatus.From.Should().BeNull();
        updateTicketStatus.To.Should().BeNull();
        updateTicketStatus.AvailableTransitions.Should().BeNullOrEmpty();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(to);
        returnedTicket.UpdatedAt.Should().BeAfter(returnedTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().BeExactly(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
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
        returnedTicket.Status.Should().Be(from);
        returnedTicket.UpdatedAt.Should().BeExactly(createdTicket.CreatedAt);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnConcurrentModification_WhenTicketWasChangedByAnotherContext()
    {
        // Arrange
        ReturnTicketDto created = await CreateTicketAsync(CreateValidTicketDto());

        await using var staleContext = _fixture.CreateContext();
        await staleContext.Tickets.FindAsync([created.Id], TestContext.Current.CancellationToken);

        await using (var otherContext = _fixture.CreateContext())
        {
            Ticket? other = await otherContext.Tickets.FindAsync([created.Id], TestContext.Current.CancellationToken);
            other!.Priority = TicketPriority.High;
            await otherContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Act
        var service = new TicketService(staleContext, _timeProvider);
        var result = await service.UpdateTicketStatusAsync(
            created.Id, TicketStatus.InProgress, TestContext.Current.CancellationToken);

        // Assert
        result.Outcome.Should().Be(UpdateTicketStatusOutcome.ConcurrentModification);
    }
    #endregion
}
