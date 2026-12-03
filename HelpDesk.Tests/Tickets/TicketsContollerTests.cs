using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HelpDesk.Tests.Tickets;

public class TicketsControllerTests : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly PostgresFixture _postgresFixture;
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private FakeTimeProvider FakeTimeProvider => _factory.FakeTimeProvider;
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
        };

    public TicketsControllerTests(PostgresFixture postgresFixture)
    {
        _postgresFixture = postgresFixture;

        _factory = new CustomWebApplicationFactory(postgresFixture);

        _client = _factory.CreateClient();
    }

    public async ValueTask InitializeAsync()
    {
        FakeTimeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
        await _postgresFixture.ResetDatabaseAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public static TheoryData<string, string, string, string> InvalidTickets =>
    [
        // Invalid title | Empty string
        new(string.Empty, "This is a test ticket.", "example@example.com", "Medium"),

        // Invalid title | Less than 5 characters
        new(new string('A', 4), "This is a test ticket.", "example@example.com", "Medium"),

        // Invalid title | More than 100 characters
        new(new string('A', 101), "This is a test ticket.", "example@example.com", "Medium"),

        // Invalid description | Empty string
        new("Test Ticket", string.Empty, "example@example.com", "Medium"),

        // Invalid description | More than 2000 characters
        new("Test Ticket", new string('A', 2001), "example@example.com", "Medium"),

        // Invalid email | Empty string
        new("Test Ticket", "This is a test ticket.", string.Empty, "Medium"),

        // Invalid email | More than 254 characters
        new("Test Ticket", "This is a test ticket.", new string('A', 243) + "@example.com", "Medium"),

        // Invalid Priority | Not a valid enum value
        new("Test Ticket", "This is a test ticket.", "example@example.com", "InvalidPriority"),
        new("Test Ticket", "This is a test ticket.", "example@example.com", "999"),
        new("Test Ticket", "This is a test ticket.", "example@example.com", "1"),
        new("Test Ticket", "This is a test ticket.", "example@example.com", string.Empty),
    ];

    public static TheoryData<int, int, string, string> InvalidQuery =>
    [
        // Invalid Page | Page less than 1
        new(0, 10, string.Empty, string.Empty),

        // Invalid Page | Page greater than 1000
        new(1001, 10, string.Empty, string.Empty),

        // Invalid PageSize | PageSize less than 1
        new(1, 0, string.Empty, string.Empty),

        // Invalid PageSize | More than 100
        new(1, 101, string.Empty, string.Empty),

        // Invalid Status | Not a valid enum value
        new(1, 10, "InvalidStatus", "Medium"),
        new(1, 10, "999", "Medium"),
        new(1, 10, "1", "Medium"),

        // Invalid Priority | Not a valid enum value
        new(1, 10, "Open", "InvalidPriority"),
        new(1, 10, "Open", "999"),
        new(1, 10, "Open", "1")
    ];

    #region Supporting Methods
    private static CreateTicketDto CreateValidTicketDto() => new()
    {
        Title = "Test Ticket",
        Description = "This is a test ticket.",
        ReporterEmail = "example@example.com",
        Priority = TicketPriority.Medium
    };

    private static async Task<T?> ReadFromJsonAsync<T>(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<T>(JsonOptions, TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> RequestToGetTicketById(Guid id)
        => await _client.GetAsync($"/api/tickets/{id}", TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> RequestToCreateTicket(CreateTicketDto createTicketDto)
        => await _client.PostAsJsonAsync("/api/tickets", createTicketDto, JsonOptions, TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> RequestToGetAllTickets(TicketQuery query)
        => await _client.GetAsync(
            $"/api/tickets?Page={query.Page}&" +
            $"PageSize={query.PageSize}&" +
            $"Status={query.Status}&" +
            $"Priority={query.Priority}",
            TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> RequestToUpdateTicketStatus(Guid id, TicketStatus newStatus)
        => await _client.PatchAsJsonAsync(
            $"/api/tickets/{id}/status",
            new UpdateTicketStatusDto { Status = newStatus },
            JsonOptions,
            TestContext.Current.CancellationToken);
    #endregion

    #region GetTicketById Tests
    [Fact]
    public async Task GetTicketById_ShouldReturnTicket_WhenTicketExists()
    {
        // Arrange
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(CreateValidTicketDto());
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        // Act
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? retrievedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        retrievedTicket.Should().NotBeNull();
        retrievedTicket.Id.Should().Be(createdTicket.Id);
        retrievedTicket.Title.Should().Be(createdTicket.Title);
        retrievedTicket.Description.Should().Be(createdTicket.Description);
        retrievedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        retrievedTicket.Priority.Should().Be(createdTicket.Priority);
        retrievedTicket.Status.Should().Be(createdTicket.Status);
        retrievedTicket.CreatedAt.Should().BeExactly(createdTicket.CreatedAt);
        retrievedTicket.UpdatedAt.Should().BeExactly(createdTicket.UpdatedAt);
    }

    [Fact]
    public async Task GetTicketById_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(nonExistentTicketId);

        // Assert
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    #endregion

    #region CreateTicket Tests
    [Fact]
    public async Task CreateTicket_ShouldReturnCreatedTicket_WhenRequestIsValid()
    {
        // Arrange
        var createTicketDto = CreateValidTicketDto();

        // Act
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);

        // Assert
        createdTicket.Should().NotBeNull();
        createdTicket.Title.Should().Be(createTicketDto.Title);
        createdTicket.Description.Should().Be(createTicketDto.Description);
        createdTicket.ReporterEmail.Should().Be(createTicketDto.ReporterEmail);
        createdTicket.Priority.Should().Be(createTicketDto.Priority);
    }

    [Theory]
    [MemberData(nameof(InvalidTickets))]
    public async Task CreateTicket_ShouldReturnBadRequest_WhenRequestIsInvalid(
        string title, string description, string reporterEmail, string priority)
    {
        // Arrange
        object invalidRequest = new
        {
            Title = title,
            Description = description,
            ReporterEmail = reporterEmail,
            Priority = priority
        };

        // Act
        using HttpResponseMessage createTicketResponse = await _client.PostAsJsonAsync(
            "/api/tickets",
            invalidRequest,
            JsonOptions,
            TestContext.Current.CancellationToken);

        // Assert
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public async Task CreateTicket_ShouldReturnBadRequest_WhenPriorityIsNumber(int priority)
    {
        object invalidRequest = new
        {
            Title = "Test Ticket",
            Description = "This is a test ticket.",
            ReporterEmail = "example@example.com",
            Priority = priority
        };

        using HttpResponseMessage createTicketResponse = await _client.PostAsJsonAsync(
            "/api/tickets",
            invalidRequest,
            JsonOptions,
            TestContext.Current.CancellationToken);

        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    #endregion

    #region GetAllTickets Tests
    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnAllTickets_WhenNoFiltersAreApplied()
    {
        // Arrange
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        });

        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        });

        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);

        createdTicket1.Should().NotBeNull();
        createdTicket2.Should().NotBeNull();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(new TicketQuery());
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnTicketDto>? allTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        allTickets.Should().NotBeNull();
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket1);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket2);
    }

    [Fact]
    public async Task GetAllTicketsAsync_ShouldReturnFilteredTickets_WhenFiltersAreApplied()
    {
        // Arrange
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(new CreateTicketDto
        {
            Title = "Ticket 1",
            Description = "Description 1",
            ReporterEmail = "test1@example.com",
            Priority = TicketPriority.Low
        });

        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(new CreateTicketDto
        {
            Title = "Ticket 2",
            Description = "Description 2",
            ReporterEmail = "test2@example.com",
            Priority = TicketPriority.High
        });

        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);

        createdTicket1.Should().NotBeNull();
        createdTicket2.Should().NotBeNull();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(new TicketQuery
        {
            Page = 1,
            PageSize = 10,
            Status = TicketStatus.Open,
            Priority = TicketPriority.High
        });
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnTicketDto>? filteredTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        filteredTickets.Should().NotBeNull();
        filteredTickets.TotalCount.Should().Be(1);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(createdTicket2);
    }

    [Theory]
    [MemberData(nameof(InvalidQuery))]
    public async Task GetAllTicketsAsync_ShouldReturnBadRequest_WhenQueryIsInvalid(
        int page, int pageSize, string status, string priority)
    {
        // Act
        using HttpResponseMessage getAllTicketsResponse = await _client.GetAsync(
            $"/api/tickets?Page={page}&PageSize={pageSize}&Status={status}&Priority={priority}",
            TestContext.Current.CancellationToken);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    #endregion

    #region UpdateTicketStatus Tests
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed)]
    public async Task UpdateTicketStatus_ShouldReturnTicket_WhenTicketStatusIsUpdated(TicketStatus from, TicketStatus to)
    {
        // Arrange
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(CreateValidTicketDto());
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        await using var context = _postgresFixture.CreateContext();
        Ticket? ticket = await context.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, to);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        ReturnTicketDto? updatedTicketStatus = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse);

        // Assert
        updatedTicketStatus.Should().NotBeNull();
        updatedTicketStatus.Status.Should().Be(to);
        updatedTicketStatus.UpdatedAt.Should().BeAfter(updatedTicketStatus.CreatedAt);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(nonExistentTicketId, TicketStatus.InProgress);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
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
    public async Task UpdateTicketStatusAsync_ShouldReturnConflict_WhenTransitionIsInvalid(TicketStatus from, TicketStatus to)
    {
        // Arrange
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(CreateValidTicketDto());
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        await using var context = _postgresFixture.CreateContext();
        Ticket? ticket = await context.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, to);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Invalid status transition");
        problemDetails.Detail.Should().Be($"Cannot change status from '{from}' to '{to}'");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);

        var availableTransitions = JsonSerializer.Deserialize<HashSet<TicketStatus>>(
            (JsonElement)problemDetails.Extensions["availableTransitions"]!, JsonOptions);

        availableTransitions.Should().BeEquivalentTo(TicketStatusTransitions.GetValidStatusTransitions(from));

        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(await RequestToGetTicketById(createdTicket.Id));
        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(from);
        returnedTicket.UpdatedAt.Should().BeExactly(returnedTicket.CreatedAt);
    }

    [Theory]
    [InlineData("InvalidStatus")]
    [InlineData("")]
    public async Task UpdateTicketStatusAsync_ShouldReturnBadRequest_WhenRequestStatusIsInvalid(string status)
    {
        // Arrange
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(CreateValidTicketDto());
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            JsonOptions,
            TestContext.Current.CancellationToken);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(await RequestToGetTicketById(createdTicket.Id));
        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.UpdatedAt.Should().BeExactly(returnedTicket.CreatedAt);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public async Task UpdateTicketStatusAsync_ShouldReturnBadRequest_WhenRequestStatusIsNumber(int status)
    {
        // Arrange
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(CreateValidTicketDto());
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            JsonOptions,
            TestContext.Current.CancellationToken);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(await RequestToGetTicketById(createdTicket.Id));
        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.UpdatedAt.Should().BeExactly(returnedTicket.CreatedAt);
    }
    #endregion
}