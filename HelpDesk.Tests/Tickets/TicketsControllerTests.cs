using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Time.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HelpDesk.Tests.Tickets;

[Collection("Postgres")]
public class TicketsControllerTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgresFixture;
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private FakeTimeProvider FakeTimeProvider => _factory.FakeTimeProvider;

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

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    #region Supporting Data
    public static TheoryData<string, string, string, string> InvalidTickets => new()
    {
        // Invalid title | Empty string
        { string.Empty, "This is a test ticket.", "example@example.com", "Medium" },

        // Invalid title | Less than 5 characters
        { new string('A', 4), "This is a test ticket.", "example@example.com", "Medium" },

        // Invalid title | More than 100 characters
        { new string('A', 101), "This is a test ticket.", "example@example.com", "Medium" },

        // Invalid description | Empty string
        { "Test Ticket", string.Empty, "example@example.com", "Medium" },

        // Invalid description | More than 2000 characters
        { "Test Ticket", new string('A', 2001), "example@example.com", "Medium" },

        // Invalid email | Empty string
        { "Test Ticket", "This is a test ticket.", string.Empty, "Medium" },

        // Invalid email | More than 254 characters
        { "Test Ticket", "This is a test ticket.", new string('A', 243) + "@example.com", "Medium" },

        // Invalid Priority | Not a valid enum value
        { "Test Ticket", "This is a test ticket.", "example@example.com", "InvalidPriority" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "Low,High" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "999" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "1" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", string.Empty },
    };

    public static TheoryData<int, int, string, string, string> InvalidQuery => new()
    {
        // Invalid Page | Page less than 1
        { 0, 10, string.Empty, string.Empty, string.Empty},

        // Invalid Page | Page greater than 1000
        { 1001, 10, string.Empty, string.Empty, string.Empty },

        // Invalid PageSize | PageSize less than 1
        { 1, 0, string.Empty, string.Empty, string.Empty },

        // Invalid PageSize | More than 100
        { 1, 101, string.Empty, string.Empty, string.Empty },

        // Invalid Status | Not a valid enum value
        { 1, 10, "InvalidStatus", "Medium", "test@example.com" },
        { 1, 10, "Open,InProgress", "Medium", "test@example.com" },
        { 1, 10, "999", "Medium", "test@example.com" },
        { 1, 10, "1", "Medium", "test@example.com" },

        // Invalid Priority | Not a valid enum value
        { 1, 10, "Open", "InvalidPriority", "test@example.com" },
        { 1, 10, "Open", "Low,High", "test@example.com" },
        { 1, 10, "Open", "999", "test@example.com" },
        { 1, 10, "Open", "1", "test@example.com" },

        // Invalid AssigneeEmail | Not a valid email
        { 1, 10, "Open", "Medium", new string('A', 10) },
        { 1, 10, "Open", "Medium", new string('A', 243) + "@example.com" }
    };

    public static TheoryData<string?> InvalidAssigneeEmail => new()
    {
        { null! },
        { string.Empty },
        { new string('A', 10) },
        { new string('A', 243) + "@example.com" }
    };
    #endregion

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

    private static Task<T?> ReadFromJsonAsync<T>(HttpResponseMessage response)
        => response.Content.ReadFromJsonAsync<T>(TestJsonOptions.Default, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetTicketById(Guid ticketId)
        => _client.GetAsync($"/api/tickets/{ticketId}", TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToCreateTicket(CreateTicketDto createTicketDto)
        => _client.PostAsJsonAsync("/api/tickets", createTicketDto, TestJsonOptions.Default, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetAllTickets(TicketQuery ticketQuery)
        => _client.GetAsync(
            $"/api/tickets?" +
            $"Page={ticketQuery.Page}&" +
            $"PageSize={ticketQuery.PageSize}&" +
            $"Status={ticketQuery.Status}&" +
            $"Priority={ticketQuery.Priority}",
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToUpdateTicketStatus(Guid ticketId, TicketStatus newStatus)
        => _client.PatchAsJsonAsync(
            $"/api/tickets/{ticketId}/status",
            new UpdateTicketStatusDto { Status = newStatus },
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToUpdateTicketAssigneeEmail(Guid ticketId, string? assigneeEmail)
        => _client.PutAsJsonAsync(
            $"/api/tickets/{ticketId}/assignee",
            new UpdateTicketAssigneeEmailDto { AssigneeEmail = assigneeEmail },
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetAllTicketStatusHistory(Guid ticketId, TicketStatusChangeQuery ticketStatusHistoryQuery)
        => _client.GetAsync($"/api/tickets/{ticketId}/status-history" +
            $"?Page={ticketStatusHistoryQuery.Page}" +
            $"&PageSize={ticketStatusHistoryQuery.PageSize}",
            TestContext.Current.CancellationToken);

    private async Task<ReturnCommentDto> CreateCommentInTicketAsync(Guid ticketId, int commentNum = 1)
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync($"/api/tickets/{ticketId}/comments", new CreateCommentDto
        {
            Author = $"Test Author {commentNum}",
            Text = $"This is a test comment num: {commentNum}."
        }, TestJsonOptions.Default, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnCommentDto? comment = await response.Content.ReadFromJsonAsync<ReturnCommentDto>(TestJsonOptions.Default, TestContext.Current.CancellationToken);
        comment.Should().NotBeNull();
        return comment;
    }
    #endregion

    #region GetTicketById Tests
    [Fact]
    public async Task GetTicketById_ShouldReturnTicket_WhenTicketExists()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task GetTicketById_ShouldReturnTicket_WhenTwoCommentsAdded()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.CommentsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetTicketById_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(nonExistentTicketId);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getTicketByIdResponse);

        // Assert
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion

    #region CreateTicket Tests
    [Fact]
    public async Task CreateTicket_ShouldReturnCreatedTicket_WhenRequestIsValid()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();

        // Act
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);

        // Assert
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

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
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createTicketResponse);

        // Assert
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public async Task CreateTicket_ShouldReturnBadRequest_WhenPriorityIsNumber(int priority)
    {
        // Arrange
        object invalidRequest = new
        {
            Title = "Test Ticket",
            Description = "This is a test ticket.",
            ReporterEmail = "example@example.com",
            Priority = priority
        };

        // Act
        using HttpResponseMessage createTicketResponse = await _client.PostAsJsonAsync(
            "/api/tickets",
            invalidRequest,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createTicketResponse);

        // Assert
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion

    #region GetAllTickets Tests
    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenNoFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Low);
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2, TicketPriority.High);
        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        Paginator<ReturnTicketDto>? allTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        allTickets.Should().NotBeNull();
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket1);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket2);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnFilteredTickets_WhenFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Low);
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2, TicketPriority.High);
        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto3 = CreateValidTicketDto(3, TicketPriority.High);
        using HttpResponseMessage createTicketResponse3 = await RequestToCreateTicket(createTicketDto3);
        createTicketResponse3.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket3 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse3);
        createdTicket3.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto4 = CreateValidTicketDto(4, TicketPriority.High);
        using HttpResponseMessage createTicketResponse4 = await RequestToCreateTicket(createTicketDto4);
        createTicketResponse4.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket4 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse4);
        createdTicket4.Should().NotBeNull();

        await using var arrangeContext = _postgresFixture.CreateContext();
        Ticket? ticket4 = await arrangeContext.Tickets.FindAsync([createdTicket4.Id], TestContext.Current.CancellationToken);
        ticket4.Should().NotBeNull();
        ticket4.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        TicketQuery ticketQuery = CreateTicketQuery(2, 1, TicketStatus.Open, TicketPriority.High);

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        Paginator<ReturnTicketDto>? filteredTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        filteredTickets.Should().NotBeNull();
        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(2);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(createdTicket2);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnFilteredTickets_WhenFilterAssigneeEmailIsApplied_WithComments()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Low);
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(2, TicketPriority.High);
        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();
        _ = await CreateCommentInTicketAsync(createdTicket2.Id);

        string assigneeEmail = "Assigneetest2@example.com";

        using HttpResponseMessage getTicketByIdResponse2 = await RequestToUpdateTicketAssigneeEmail(createdTicket2.Id, assigneeEmail);
        getTicketByIdResponse2.StatusCode.Should().Be(HttpStatusCode.OK);
        ReturnTicketDto? returnedTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse2);
        returnedTicket2.Should().NotBeNull();
        returnedTicket2.AssigneeEmail.Should().Be(assigneeEmail);
        returnedTicket2.CommentsCount.Should().Be(1);

        TicketQuery ticketQuery = CreateTicketQuery(1, 1, TicketStatus.Open, TicketPriority.High, assigneeEmail);

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        Paginator<ReturnTicketDto>? filteredTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        filteredTickets.Should().NotBeNull();
        filteredTickets.Page.Should().Be(1);
        filteredTickets.PageSize.Should().Be(1);
        filteredTickets.TotalCount.Should().Be(1);
        filteredTickets.Items.Count.Should().Be(1);
        filteredTickets.Items.Should().ContainEquivalentOf(returnedTicket2);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenCommentsAdded()
    {
        // Arrange
        CreateTicketDto createTicketDto1 = CreateValidTicketDto(1, TicketPriority.Low);
        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();
        _ = await CreateCommentInTicketAsync(createdTicket1.Id, 1);
        _ = await CreateCommentInTicketAsync(createdTicket1.Id, 2);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateTicketDto createTicketDto2 = CreateValidTicketDto(1, TicketPriority.High);
        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();
        _ = await CreateCommentInTicketAsync(createdTicket2.Id, 3);

        using HttpResponseMessage getTicketByIdResponse1 = await RequestToGetTicketById(createdTicket1.Id);
        getTicketByIdResponse1.StatusCode.Should().Be(HttpStatusCode.OK);
        ReturnTicketDto? returnedTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse1);
        returnedTicket1.Should().NotBeNull();
        returnedTicket1.CommentsCount.Should().Be(2);

        using HttpResponseMessage getTicketByIdResponse2 = await RequestToGetTicketById(createdTicket2.Id);
        getTicketByIdResponse2.StatusCode.Should().Be(HttpStatusCode.OK);
        ReturnTicketDto? returnedTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse2);
        returnedTicket2.Should().NotBeNull();
        returnedTicket2.CommentsCount.Should().Be(1);

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        Paginator<ReturnTicketDto>? filteredTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        filteredTickets.Should().NotBeNull();
        filteredTickets.Page.Should().Be(ticketQuery.Page);
        filteredTickets.PageSize.Should().Be(ticketQuery.PageSize);
        filteredTickets.TotalCount.Should().Be(2);
        filteredTickets.Items.Count.Should().Be(2);
        filteredTickets.Items.Should().ContainEquivalentOf(returnedTicket1);
        filteredTickets.Items.Should().ContainEquivalentOf(returnedTicket2);
    }

    [Theory]
    [InlineData(null, null, null, null, null)]
    [InlineData(1, null, null, null, null)]
    [InlineData(1000, null, null, null, null)]
    [InlineData(null, 1, null, null, null)]
    [InlineData(null, 100, null, null, null)]
    [InlineData(null, null, TicketStatus.Open, null, null)]
    [InlineData(null, null, null, TicketPriority.High, null)]
    [InlineData(null, null, null, null, "test@example.com")]
    [InlineData(1000, 100, null, null, null)]
    [InlineData(null, 100, TicketStatus.Resolved, null, null)]
    [InlineData(null, null, TicketStatus.InProgress, TicketPriority.Critical, null)]
    [InlineData(null, null, null, TicketPriority.High, "YUI39od9@dsad.com")]
    [InlineData(1000, 100, TicketStatus.Closed, null, null)]
    [InlineData(null, 100, TicketStatus.Open, TicketPriority.Low, null)]
    [InlineData(null, null, TicketStatus.InProgress, TicketPriority.Medium, "correct@gmail.com")]
    [InlineData(1000, 100, TicketStatus.Resolved, TicketPriority.Medium, null)]
    [InlineData(null, 100, TicketStatus.Open, TicketPriority.High, "yahoo@outlook.com")]
    [InlineData(1000, 100, TicketStatus.Open, TicketPriority.High, "yahoo@outlook.com")]
    public async Task GetAllTickets_ShouldReturnOk_WhenQueryIsValid(
        int? page, int? pageSize, TicketStatus? status, TicketPriority? priority, string? assigneeEmail)
    {
        // Arrange
        string requestUrl = $"/api/tickets?";

        if (page is not null) requestUrl += $"Page={page}&";
        if (pageSize is not null) requestUrl += $"PageSize={pageSize}&";
        if (status is not null) requestUrl += $"Status={status}&";
        if (priority is not null) requestUrl += $"Priority={priority}&";
        if (assigneeEmail is not null) requestUrl += $"requestUrl{assigneeEmail}&";

        // Act
        using HttpResponseMessage getAllTicketsResponse = await _client.GetAsync(
            requestUrl,
            TestContext.Current.CancellationToken);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [MemberData(nameof(InvalidQuery))]
    public async Task GetAllTickets_ShouldReturnBadRequest_WhenQueryIsInvalid(
        int page, int pageSize, string status, string priority, string assignee)
    {
        // Act
        using HttpResponseMessage getAllTicketsResponse = await _client.GetAsync(
            $"/api/tickets?Page={page}&PageSize={pageSize}&Status={status}&Priority={priority}&Assignee={assignee}",
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getAllTicketsResponse);

        // Assert
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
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
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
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
        ReturnTicketDto? updatedTicketStatus = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        updatedTicketStatus.Should().NotBeNull();
        updatedTicketStatus.Id.Should().Be(createdTicket.Id);
        updatedTicketStatus.Title.Should().Be(createdTicket.Title);
        updatedTicketStatus.Description.Should().Be(createdTicket.Description);
        updatedTicketStatus.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketStatus.Priority.Should().Be(createdTicket.Priority);
        updatedTicketStatus.Status.Should().Be(to);
        updatedTicketStatus.UpdatedAt.Should().BeAfter(updatedTicketStatus.CreatedAt);
        updatedTicketStatus.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedTicketStatus.CommentsCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketStatus_ShouldReturnTicket_WhenTicketStatusIsUpdated_WithTwoComments()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        ReturnTicketDto? updatedTicketStatus = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        updatedTicketStatus.Should().NotBeNull();
        updatedTicketStatus.Id.Should().Be(createdTicket.Id);
        updatedTicketStatus.Title.Should().Be(createdTicket.Title);
        updatedTicketStatus.Description.Should().Be(createdTicket.Description);
        updatedTicketStatus.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketStatus.Priority.Should().Be(createdTicket.Priority);
        updatedTicketStatus.Status.Should().Be(TicketStatus.InProgress);
        updatedTicketStatus.UpdatedAt.Should().BeAfter(updatedTicketStatus.CreatedAt);
        updatedTicketStatus.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedTicketStatus.CommentsCount.Should().Be(2);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(nonExistentTicketId, TicketStatus.InProgress);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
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
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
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
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Invalid status transition");
        problemDetails.Detail.Should().Be($"Cannot change status from '{from}' to '{to}'");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        var availableTransitions = JsonSerializer.Deserialize<HashSet<TicketStatus>>(
            (JsonElement)problemDetails.Extensions["availableTransitions"]!, TestJsonOptions.Default);

        availableTransitions.Should().BeEquivalentTo(TicketStatusTransitions.GetValidStatusTransitions(from));

        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(from);
        returnedTicket.UpdatedAt.Should().Be(returnedTicket.CreatedAt);
    }

    [Theory]
    [InlineData("InvalidStatus")]
    [InlineData("Open,InProgress")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UpdateTicketStatusAsync_ShouldReturnBadRequest_WhenRequestStatusIsInvalid(string? status)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public async Task UpdateTicketStatusAsync_ShouldReturnBadRequest_WhenRequestStatusIsNumber(int status)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.UpdatedAt.Should().Be(returnedTicket.CreatedAt);
    }
    #endregion

    #region UpdateTicketAssigneeEmail Tests
    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnTicket_WhenAssigneeEmailIsUpdated()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        string assigneeEmail = "test@example.com";

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        ReturnTicketDto? updatedTicketAssigneeEmail = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketAssigneeEmailResponse);

        // Assert
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        updatedTicketAssigneeEmail.Should().NotBeNull();
        updatedTicketAssigneeEmail.Id.Should().Be(createdTicket.Id);
        updatedTicketAssigneeEmail.Title.Should().Be(createdTicket.Title);
        updatedTicketAssigneeEmail.Description.Should().Be(createdTicket.Description);
        updatedTicketAssigneeEmail.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketAssigneeEmail.AssigneeEmail.Should().Be(assigneeEmail);
        updatedTicketAssigneeEmail.Priority.Should().Be(createdTicket.Priority);
        updatedTicketAssigneeEmail.Status.Should().Be(createdTicket.Status);
        updatedTicketAssigneeEmail.CreatedAt.Should().Be(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedTicketAssigneeEmail.CommentsCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnTicket_WhenAssigneeEmailIsUpdated_WithComments()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        string assigneeEmail = "test@example.com";

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        ReturnTicketDto? updatedTicketAssigneeEmail = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketAssigneeEmailResponse);

        // Assert
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        updatedTicketAssigneeEmail.Should().NotBeNull();
        updatedTicketAssigneeEmail.Id.Should().Be(createdTicket.Id);
        updatedTicketAssigneeEmail.Title.Should().Be(createdTicket.Title);
        updatedTicketAssigneeEmail.Description.Should().Be(createdTicket.Description);
        updatedTicketAssigneeEmail.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketAssigneeEmail.AssigneeEmail.Should().Be(assigneeEmail);
        updatedTicketAssigneeEmail.Priority.Should().Be(createdTicket.Priority);
        updatedTicketAssigneeEmail.Status.Should().Be(createdTicket.Status);
        updatedTicketAssigneeEmail.CreatedAt.Should().Be(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedTicketAssigneeEmail.CommentsCount.Should().Be(2);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnTicket_WhenAssigneeEmailIsUpdated_WithReplace_AndComments()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        string assigneeEmail1 = "test1@example.com";
        string assigneeEmail2 = "test2@example.com";

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);
        using HttpResponseMessage updateTicketAssigneeEmailResponse1 = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);
        using HttpResponseMessage updateTicketAssigneeEmailResponse2 = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail2);

        ReturnTicketDto? updatedTicketAssigneeEmail = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketAssigneeEmailResponse2);

        // Assert
        updateTicketAssigneeEmailResponse1.StatusCode.Should().Be(HttpStatusCode.OK);
        updateTicketAssigneeEmailResponse2.StatusCode.Should().Be(HttpStatusCode.OK);

        updatedTicketAssigneeEmail.Should().NotBeNull();
        updatedTicketAssigneeEmail.Id.Should().Be(createdTicket.Id);
        updatedTicketAssigneeEmail.Title.Should().Be(createdTicket.Title);
        updatedTicketAssigneeEmail.Description.Should().Be(createdTicket.Description);
        updatedTicketAssigneeEmail.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketAssigneeEmail.AssigneeEmail.Should().Be(assigneeEmail2);
        updatedTicketAssigneeEmail.Priority.Should().Be(createdTicket.Priority);
        updatedTicketAssigneeEmail.Status.Should().Be(createdTicket.Status);
        updatedTicketAssigneeEmail.CreatedAt.Should().Be(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        updatedTicketAssigneeEmail.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(10));
        updatedTicketAssigneeEmail.CommentsCount.Should().Be(2);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        string assigneeEmail = "test@example.com";

        // Act
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(nonExistentTicketId, assigneeEmail);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);

        // Assert
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Theory]
    [MemberData(nameof(InvalidAssigneeEmail))]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnBadRequest_WhenAssigneeEmailIsInvalid(string? assigneeEmail)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnConflict_WhenTicketStatusIsClosed()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        string assigneeEmail = "test@example.com";

        await using var arrangeContext = _postgresFixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Assignee email is already final");
        problemDetails.Detail.Should().Be("The Assignee email cannot be updated as the status is already final.");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(TicketStatus.Closed);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.CommentsCount.Should().Be(0);
    }
    #endregion

    #region GetAllTicketStatusHistory Tests
    [Fact]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenNoFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        ReturnTicketDto? updatedTicketStatus1 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        ReturnTicketDto? updatedTicketStatus2 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse2);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto1 = allTicketStatusHistory.Items.ElementAt(0);
        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto2 = allTicketStatusHistory.Items.ElementAt(1);

        // Assert
        updateTicketStatusResponse1.StatusCode.Should().Be(HttpStatusCode.OK);
        updatedTicketStatus1.Should().NotBeNull();

        updateTicketStatusResponse2.StatusCode.Should().Be(HttpStatusCode.OK);
        updatedTicketStatus2.Should().NotBeNull();

        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.OK);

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
    }

    [Fact]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenFiltersAreApplied()
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        ReturnTicketDto? updatedTicketStatus1 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        ReturnTicketDto? updatedTicketStatus2 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse2);

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(2, 1);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto = allTicketStatusHistory.Items.ElementAt(0);

        // Assert
        updateTicketStatusResponse1.StatusCode.Should().Be(HttpStatusCode.OK);
        updatedTicketStatus1.Should().NotBeNull();

        updateTicketStatusResponse2.StatusCode.Should().Be(HttpStatusCode.OK);
        updatedTicketStatus2.Should().NotBeNull();

        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        allTicketStatusHistory.Page.Should().Be(ticketStatusChangeQuery.Page);
        allTicketStatusHistory.PageSize.Should().Be(ticketStatusChangeQuery.PageSize);
        allTicketStatusHistory.TotalCount.Should().Be(2);
        allTicketStatusHistory.Items.Count.Should().Be(1);

        returnedTicketStatusChangeDto.From.Should().Be(TicketStatus.InProgress);
        returnedTicketStatusChangeDto.To.Should().Be(TicketStatus.Resolved);
        returnedTicketStatusChangeDto.ChangedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1, 100)]
    [InlineData(1000, 100)]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenQueryIsValid(int page, int pageSize)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(page, pageSize);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);

        // Assert
        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        allTicketStatusHistory.Should().NotBeNull();
        allTicketStatusHistory.Page.Should().Be(ticketStatusChangeQuery.Page);
        allTicketStatusHistory.PageSize.Should().Be(ticketStatusChangeQuery.PageSize);
        allTicketStatusHistory.TotalCount.Should().Be(0);
        allTicketStatusHistory.Items.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1001, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(1001, 101)]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenQueryIsInvalid(int page, int pageSize)
    {
        // Arrange
        CreateTicketDto createTicketDto = CreateValidTicketDto();
        using HttpResponseMessage createTicketResponse = await RequestToCreateTicket(createTicketDto);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(page, pageSize);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(allTicketStatusHistoryResponse);

        // Assert
        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Fact]
    public async Task GetAllTicketStatusHistory_ShouldReturnNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(nonExistentTicketId, ticketStatusChangeQuery);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(allTicketStatusHistoryResponse);

        // Assert
        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion
}