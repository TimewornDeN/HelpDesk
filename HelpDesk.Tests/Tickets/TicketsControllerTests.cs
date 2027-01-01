using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
    public static TheoryData<string?, string?, string?, string?> InvalidCreateTicket => new()
    {
        // Invalid title
        { null, "This is a test ticket.", "example@example.com", "Medium" },
        { string.Empty, "This is a test ticket.", "example@example.com", "Low" },
        { new string('A', 4), "This is a test ticket.", "example@example.com", "High" },
        { new string('A', 101), "This is a test ticket.", "example@example.com", "Critical" },

        // Invalid description
        { "Test Ticket", null, "example@example.com", "Critical" },
        { "Test Ticket", string.Empty, "example@example.com", "High" },
        { "Test Ticket", new string('A', 2001), "example@example.com", "Low" },

        // Invalid email
        { "Test Ticket", "This is a test ticket.", null, "Medium" },
        { "Test Ticket", "This is a test ticket.", string.Empty, "Medium" },
        { "Test Ticket", "This is a test ticket.", new string('A', 243) + "@example.com", "Medium" },

        // Invalid Priority
        { "Test Ticket", "This is a test ticket.", "example@example.com", "InvalidPriority" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "Low,High" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "999" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", "1" },
        { "Test Ticket", "This is a test ticket.", "example@example.com", null },
        { "Test Ticket", "This is a test ticket.", "example@example.com", string.Empty },
    };

    public static TheoryData<string?, string?, string?> InvalidUpdateTicket => new()
    {
        // Invalid title
        { null, "This is a test update-ticket.", "Medium" },
        { string.Empty, "This is a test update-ticket.", "High" },
        { new string('A', 4), "This is a test update-ticket.", "Critical" },
        { new string('A', 101), "This is a test update-ticket.", "Low" },

        // Invalid description
        { "Updated test Ticket", null, "High" },
        { "Updated test Ticket", string.Empty, "Critical" },
        { "Updated test Ticket", new string('A', 2001), "Low" },

        // Invalid Priority
        { "Updated test Ticket", "This is a test update-ticket.", "InvalidPriority" },
        { "Updated test Ticket", "This is a test update-ticket.", "Low,High" },
        { "Updated test Ticket", "This is a test update-ticket.", "999" },
        { "Updated test Ticket", "This is a test update-ticket.", "1" },
        { "Updated test Ticket", "This is a test update-ticket.", null },
        { "Updated test Ticket", "This is a test update-ticket.", string.Empty },
    };

    public static TheoryData<int, int, string, string, string, string> InvalidTicketQuery => new()
    {
        // Invalid Page
        { 0, 10, string.Empty, string.Empty, string.Empty, string.Empty},
        { 1001, 10, string.Empty, string.Empty, string.Empty, string.Empty },

        // Invalid PageSize
        { 1, 0, string.Empty, string.Empty, string.Empty, string.Empty },
        { 1, 101, string.Empty, string.Empty, string.Empty, string.Empty },

        // Invalid Status
        { 1, 10, "InvalidStatus", "Medium", "test@example.com", "Abc" },
        { 1, 10, "Open,InProgress", "Medium", "test@example.com", "Abc" },
        { 1, 10, "999", "Medium", "test@example.com", "Abc" },
        { 1, 10, "1", "Medium", "test@example.com", "Abc" },

        // Invalid Priority
        { 1, 10, "Open", "InvalidPriority", "test@example.com", "Abc" },
        { 1, 10, "Open", "Low,High", "test@example.com", "Abc" },
        { 1, 10, "Open", "999", "test@example.com", "Abc" },
        { 1, 10, "Open", "1", "test@example.com", "Abc" },

        // Invalid AssigneeEmail
        { 1, 10, "Open", "Medium", new string('A', 10), "Abc" },
        { 1, 10, "Open", "Medium", new string('A', 243) + "@example.com", "Abc" },

        // Invalid Search
        { 1, 10, "Open", "Medium", "test@example.com", "A" },
        { 1, 10, "Open", "Medium", "test@example.com", "A    " },
        { 1, 10, "Open", "Medium", "test@example.com", "    A    " },
        { 1, 10, "Open", "Medium", "test@example.com", "    A" },
        { 1, 10, "Open", "Medium", "test@example.com", "%20A%20" },
        { 1, 10, "Open", "Medium", "test@example.com", new string('A', 101) }
    };

    public static TheoryData<string?> InvalidTicketAssigneeEmail => new()
    {
        // Invalid AssigneeEmail
        { null! },
        { string.Empty },
        { new string('A', 10) },
        { new string('A', 243) + "@example.com" }
    };
    #endregion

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
            $"Priority={ticketQuery.Priority}&" +
            $"Assignee={ticketQuery.Assignee}&" +
            $"Search={ticketQuery.Search}",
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

    private Task<HttpResponseMessage> RequestToGetAllTicketStatusHistory(Guid ticketId, TicketStatusChangeQuery ticketStatusChangeQuery)
        => _client.GetAsync($"/api/tickets/{ticketId}/status-history" +
            $"?Page={ticketStatusChangeQuery.Page}" +
            $"&PageSize={ticketStatusChangeQuery.PageSize}",
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetTicketStatistics(Guid ticketId)
        => _client.GetAsync($"/api/tickets/{ticketId}/statistics", TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> RequestToUpdateTicket(Guid ticketId, UpdateTicketDto updateTicketDto, string? ifMatch)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}");

        request.Content = JsonContent.Create(
            updateTicketDto,
            options: TestJsonOptions.Default);

        if (ifMatch is not null)
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);

        return await _client.SendAsync(
            request,
            TestContext.Current.CancellationToken);
    }

    private async Task<ReturnCommentDto> CreateCommentInTicketAsync(Guid ticketId, int commentNum = 1)
    {
        var createCommentDto = new CreateCommentDto
        {
            Author = $"Test Author {commentNum}",
            Text = $"This is a test createdComment num: {commentNum}."
        };

        using HttpResponseMessage createCommentResponse = await _client.PostAsJsonAsync($"/api/tickets/{ticketId}/comments",
            createCommentDto,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnCommentDto? createdComment = await ReadFromJsonAsync<ReturnCommentDto>(createCommentResponse);
        createdComment.Should().NotBeNull();

        return createdComment;
    }

    private async Task<ReturnTicketDto> CreateTicketAsync(int ticketNum = 1, TicketPriority ticketPriority = TicketPriority.Medium)
    {
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto(ticketNum, ticketPriority);

        using HttpResponseMessage response = await RequestToCreateTicket(createTicketDto);
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? ticket = await ReadFromJsonAsync<ReturnTicketDto>(response);
        ticket.Should().NotBeNull();

        return ticket;
    }
    #endregion

    #region GetTicketById Tests
    [Fact]
    public async Task GetTicketById_ShouldReturnTicket_WhenTicketExists()
    {
        // Arrange
        ReturnTicketDto? createdTicket = await CreateTicketAsync();

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);

        // Assert
        getTicketByIdResponse.EnsureSuccessStatusCode();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task GetTicketById_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(nonExistentTicketId);
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getTicketByIdResponse);
        problemDetails.Should().NotBeNull();

        // Assert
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
        CreateTicketDto createTicketDto = CreateValidCreateTicketDto();

        // Act
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        // Assert
        createdTicket.Should().NotBeNull();
        createdTicket.Title.Should().Be(createTicketDto.Title);
        createdTicket.Description.Should().Be(createTicketDto.Description);
        createdTicket.ReporterEmail.Should().Be(createTicketDto.ReporterEmail);
        createdTicket.Priority.Should().Be(createTicketDto.Priority);
    }

    [Theory]
    [MemberData(nameof(InvalidCreateTicket))]
    public async Task CreateTicket_ShouldReturnBadRequest_WhenRequestIsInvalid(
        string? title, string? description, string? reporterEmail, object? priority)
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
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createTicketResponse);
        problemDetails.Should().NotBeNull();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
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
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createTicketResponse);
        problemDetails.Should().NotBeNull();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion

    #region GetAllTickets Tests
    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenNoFiltersIsApplied()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(1, TicketPriority.Low);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto1 = allTickets.Items.ElementAt(1);
        TicketListItemDto ticketListItemDto2 = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket1);
        allTickets.Items.Should().ContainEquivalentOf(createdTicket2);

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
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenFiltersIsApplied()
    {
        // Arrange
        _ = await CreateTicketAsync(1, TicketPriority.Low);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        _ = await CreateTicketAsync(3, TicketPriority.High);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket4 = await CreateTicketAsync(4, TicketPriority.High);

        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket4.Id, TicketStatus.InProgress);
        updateTicketStatusResponse.EnsureSuccessStatusCode();

        TicketQuery ticketQuery = CreateTicketQuery(2, 1, TicketStatus.Open, TicketPriority.High, null, "tIcKeT");

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto = allTickets.Items.ElementAt(0);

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
        ticketListItemDto.Status.Should().Be(createdTicket2.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenFilterAssigneeEmailIsApplied_WithComments()
    {
        // Arrange
        _ = await CreateTicketAsync(1, TicketPriority.High);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);
        _ = await CreateCommentInTicketAsync(createdTicket2.Id);

        string assigneeEmail = "Assigneetest2@example.com";

        using HttpResponseMessage getTicketByIdResponse2 = await RequestToUpdateTicketAssigneeEmail(createdTicket2.Id, assigneeEmail);
        getTicketByIdResponse2.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse2);
        returnedTicket2.Should().NotBeNull();
        returnedTicket2.AssigneeEmail.Should().Be(assigneeEmail);

        TicketQuery ticketQuery = CreateTicketQuery(1, 5, TicketStatus.Open, TicketPriority.High, assigneeEmail);

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().Be(assigneeEmail);
        ticketListItemDto.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto.Status.Should().Be(createdTicket2.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(1);
        ticketListItemDto.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenCommentsAreAdded()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(1, TicketPriority.Low);
        _ = await CreateCommentInTicketAsync(createdTicket1.Id, 1);
        _ = await CreateCommentInTicketAsync(createdTicket1.Id, 2);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);
        _ = await CreateCommentInTicketAsync(createdTicket2.Id, 3);

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto1 = allTickets.Items.ElementAt(1);
        TicketListItemDto ticketListItemDto2 = allTickets.Items.ElementAt(0);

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
        ticketListItemDto1.CommentsCount.Should().Be(2);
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
        ticketListItemDto2.CommentsCount.Should().Be(1);
        ticketListItemDto2.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenStatusChangesAndCommentsAdded()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(1, TicketPriority.Low);
        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket1.Id, TicketStatus.InProgress);
        updateTicketStatusResponse1.EnsureSuccessStatusCode();
        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket1.Id, TicketStatus.Resolved);
        updateTicketStatusResponse2.EnsureSuccessStatusCode();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);
        _ = await CreateCommentInTicketAsync(createdTicket2.Id, 3);
        using HttpResponseMessage updateTicketStatusResponse3 = await RequestToUpdateTicketStatus(createdTicket2.Id, TicketStatus.InProgress);
        updateTicketStatusResponse3.EnsureSuccessStatusCode();

        TicketQuery ticketQuery = CreateTicketQuery();

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto1 = allTickets.Items.ElementAt(1);
        TicketListItemDto ticketListItemDto2 = allTickets.Items.ElementAt(0);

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
        ticketListItemDto1.Status.Should().Be(TicketStatus.Resolved);
        ticketListItemDto1.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto1.UpdatedAt.Should().Be(createdTicket1.UpdatedAt);
        ticketListItemDto1.CommentsCount.Should().Be(0);
        ticketListItemDto1.StatusChangesCount.Should().Be(2);

        ticketListItemDto2.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto2.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto2.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto2.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto2.AssigneeEmail.Should().BeNull();
        ticketListItemDto2.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto2.Status.Should().Be(TicketStatus.InProgress);
        ticketListItemDto2.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto2.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto2.CommentsCount.Should().Be(1);
        ticketListItemDto2.StatusChangesCount.Should().Be(1);
    }

    [Fact]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenFilterSearchIsApplied()
    {
        // Arrange
        _ = await CreateTicketAsync(1, TicketPriority.High);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2, TicketPriority.High);

        TicketQuery ticketQuery = CreateTicketQuery(1, 5, TicketStatus.Open, TicketPriority.High, null, "tiCKET 2");

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket2.Id);
        ticketListItemDto.Title.Should().Be(createdTicket2.Title);
        ticketListItemDto.Description.Should().Be(createdTicket2.Description);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().BeNull();
        ticketListItemDto.Priority.Should().Be(createdTicket2.Priority);
        ticketListItemDto.Status.Should().Be(createdTicket2.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket2.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);
    }

    [Theory]
    [InlineData("Discount 50%", "Discount 500", "50%")]
    [InlineData("Problem PC_1", "Problem PCX1", "PC_1")]
    [InlineData("Error C:\\Windows", "D:\\Games", "C:\\")]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenFilterWithSpecialSymbolSearchIsApplied_OnTitle(string title1, string title2, string search)
    {
        // Arrange
        CreateTicketDto createTicketDto1 = new()
        {
            Title = title1,
            Description = "This is a test ticket.",
            ReporterEmail = "example@example.com",
            Priority = TicketPriority.High
        };

        CreateTicketDto createTicketDto2 = new()
        {
            Title = title2,
            Description = "This is a test ticket.",
            ReporterEmail = "example@example.com",
            Priority = TicketPriority.High
        };

        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();

        TicketQuery ticketQuery = CreateTicketQuery(1, 5, TicketStatus.Open, TicketPriority.High, null, search);

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket1.Id);
        ticketListItemDto.Title.Should().Be(title1);
        ticketListItemDto.Description.Should().Be(createdTicket1.Description);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket1.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().BeNull();
        ticketListItemDto.Priority.Should().Be(createdTicket1.Priority);
        ticketListItemDto.Status.Should().Be(createdTicket1.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket1.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);
    }

    [Theory]
    [InlineData("Discount 50%", "Discount 500", "50%")]
    [InlineData("Problem PC_1", "Problem PCX1", "PC_1")]
    [InlineData("Error C:\\Windows", "D:\\Games", "C:\\")]
    public async Task GetAllTickets_ShouldReturnAllTickets_WhenFilterWithSpecialSymbolSearchIsApplied_OnDescription(string description1, string description2, string search)
    {
        // Arrange
        CreateTicketDto createTicketDto1 = new()
        {
            Title = "Test Ticket",
            Description = description1,
            ReporterEmail = "example@example.com",
            Priority = TicketPriority.High
        };

        CreateTicketDto createTicketDto2 = new()
        {
            Title = "Test Ticket",
            Description = description2,
            ReporterEmail = "example@example.com",
            Priority = TicketPriority.High
        };

        using HttpResponseMessage createTicketResponse1 = await RequestToCreateTicket(createTicketDto1);
        createTicketResponse1.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket1 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse1);
        createdTicket1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage createTicketResponse2 = await RequestToCreateTicket(createTicketDto2);
        createTicketResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? createdTicket2 = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse2);
        createdTicket2.Should().NotBeNull();

        TicketQuery ticketQuery = CreateTicketQuery(1, 5, TicketStatus.Open, TicketPriority.High, null, search);

        // Act
        using HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        getAllTicketsResponse.EnsureSuccessStatusCode();
        Paginator<TicketListItemDto>? allTickets = await ReadFromJsonAsync<Paginator<TicketListItemDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        TicketListItemDto ticketListItemDto = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(1);
        allTickets.Items.Count.Should().Be(1);

        ticketListItemDto.Id.Should().Be(createdTicket1.Id);
        ticketListItemDto.Title.Should().Be(createdTicket1.Title);
        ticketListItemDto.Description.Should().Be(description1);
        ticketListItemDto.ReporterEmail.Should().Be(createdTicket1.ReporterEmail);
        ticketListItemDto.AssigneeEmail.Should().BeNull();
        ticketListItemDto.Priority.Should().Be(createdTicket1.Priority);
        ticketListItemDto.Status.Should().Be(createdTicket1.Status);
        ticketListItemDto.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket1.CreatedAt);
        ticketListItemDto.UpdatedAt.Should().Be(createdTicket1.UpdatedAt);
        ticketListItemDto.CommentsCount.Should().Be(0);
        ticketListItemDto.StatusChangesCount.Should().Be(0);
    }

    [Theory]
    [InlineData(null, null, null, null, null, null)]
    [InlineData(1, null, null, null, null, null)]
    [InlineData(1000, null, null, null, null, null)]
    [InlineData(null, 1, null, null, null, null)]
    [InlineData(null, 100, null, null, null, null)]
    [InlineData(null, null, TicketStatus.Open, null, null, null)]
    [InlineData(null, null, null, TicketPriority.High, null, null)]
    [InlineData(null, null, null, null, "test@example.com", null)]
    [InlineData(null, null, null, null, null, "test")]
    [InlineData(1000, 100, null, null, null, null)]
    [InlineData(null, 100, TicketStatus.Resolved, null, null, null)]
    [InlineData(null, null, TicketStatus.InProgress, TicketPriority.Critical, null, null)]
    [InlineData(null, null, null, TicketPriority.High, "YUI39od9@dsad.com", null)]
    [InlineData(null, null, null, null, "YUI39od9@dsad.com", "test")]
    [InlineData(1000, 100, TicketStatus.Closed, null, null, null)]
    [InlineData(null, 100, TicketStatus.Open, TicketPriority.Low, null, null)]
    [InlineData(null, null, TicketStatus.InProgress, TicketPriority.Medium, "correct@gmail.com", null)]
    [InlineData(null, null, null, TicketPriority.Medium, "correct@gmail.com", "test")]
    [InlineData(1000, 100, TicketStatus.Resolved, TicketPriority.Medium, null, null)]
    [InlineData(null, 100, TicketStatus.Open, TicketPriority.High, "yahoo@outlook.com", null)]
    [InlineData(null, 100, TicketStatus.Open, TicketPriority.High, "yahoo@outlook.com", "test")]
    [InlineData(1000, 100, TicketStatus.Open, TicketPriority.High, "yahoo@outlook.com", "test")]
    public async Task GetAllTickets_ShouldReturnOk_WhenQueryIsValid(
        int? page, int? pageSize,
        TicketStatus? status, TicketPriority? priority,
        string? assignee, string? search)
    {
        // Arrange
        string requestUrl = $"/api/tickets?";

        if (page is not null) requestUrl += $"Page={page}&";
        if (pageSize is not null) requestUrl += $"PageSize={pageSize}&";
        if (status is not null) requestUrl += $"Status={status}&";
        if (priority is not null) requestUrl += $"Priority={priority}&";
        if (assignee is not null) requestUrl += $"Assignee={assignee}&";
        if (search is not null) requestUrl += $"Search={search}&";

        // Act
        using HttpResponseMessage getAllTicketsResponse = await _client.GetAsync(
            requestUrl,
            TestContext.Current.CancellationToken);

        // Assert
        getAllTicketsResponse.EnsureSuccessStatusCode();
    }

    [Theory]
    [MemberData(nameof(InvalidTicketQuery))]
    public async Task GetAllTickets_ShouldReturnBadRequest_WhenQueryIsInvalid(
        int page, int pageSize, string status, string priority, string assignee, string search)
    {
        // Act
        using HttpResponseMessage getAllTicketsResponse = await _client.GetAsync(
            $"/api/tickets?" +
            $"Page={page}&" +
            $"PageSize={pageSize}&" +
            $"Status={status}&" +
            $"Priority={priority}&" +
            $"Assignee={assignee}&" +
            $"Search={search}",
            TestContext.Current.CancellationToken);
        getAllTicketsResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getAllTicketsResponse);

        // Assert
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
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        await using var context = _postgresFixture.CreateContext();
        Ticket? ticket = await context.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, to);
        updateTicketStatusResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketStatus = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse);
        updatedTicketStatus.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        updatedTicketStatus.Id.Should().Be(createdTicket.Id);
        updatedTicketStatus.Title.Should().Be(createdTicket.Title);
        updatedTicketStatus.Description.Should().Be(createdTicket.Description);
        updatedTicketStatus.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        updatedTicketStatus.Priority.Should().Be(createdTicket.Priority);
        updatedTicketStatus.Status.Should().Be(to);
        updatedTicketStatus.CreatedAt.Should().Be(updatedTicketStatus.CreatedAt);
        updatedTicketStatus.UpdatedAt.Should().BeAfter(updatedTicketStatus.CreatedAt);
        updatedTicketStatus.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        updatedTicketStatus.Should().BeEquivalentTo(returnedTicket);
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(nonExistentTicketId, TicketStatus.InProgress);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);
        problemDetails.Should().NotBeNull();

        // Assert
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
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        await using var context = _postgresFixture.CreateContext();
        Ticket? ticket = await context.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = from;
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, to);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);
        problemDetails.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        problemDetails.Title.Should().Be("Invalid status transition");
        problemDetails.Detail.Should().Be($"Cannot change status from '{from}' to '{to}'");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        var availableTransitions = JsonSerializer.Deserialize<HashSet<TicketStatus>>(
            (JsonElement)problemDetails.Extensions["availableTransitions"]!, TestJsonOptions.Default);

        availableTransitions.Should().BeEquivalentTo(TicketStatusTransitions.GetValidStatusTransitions(from));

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
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);
        problemDetails.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task UpdateTicketStatusAsync_ShouldReturnBadRequest_WhenRequestStatusIsNumber(int status)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        object invalidRequest = new { Status = status };

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketStatusResponse = await _client.PatchAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/status",
            invalidRequest,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);
        updateTicketStatusResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketStatusResponse);
        problemDetails.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.UpdatedAt.Should().Be(returnedTicket.CreatedAt);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task UpdateTicketStatusAsync_ShouldReturnStatusSuccessfullyUpdated_WhenStatusChangedACoupleOfTimes(int times)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync(1);

        // Act & Assert
        HttpResponseMessage updateTicketStatusResponse = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatusResponse.EnsureSuccessStatusCode();

        for (int i = 1; i < times; ++i)
        {
            FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

            TicketStatus next = i % 2 == 0 ? TicketStatus.InProgress : TicketStatus.Resolved;

            HttpResponseMessage updateTicketStatusInForResponse = await RequestToUpdateTicketStatus(createdTicket.Id, next);
            updateTicketStatusInForResponse.EnsureSuccessStatusCode();
            ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusInForResponse);
            returnedTicket.Should().NotBeNull();

            HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
            getTicketByIdResponse.EnsureSuccessStatusCode();
            ReturnTicketDto? returnedTicketById = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
            returnedTicketById.Should().NotBeNull();

            returnedTicket.Should().BeEquivalentTo(returnedTicketById);
        }
    }

    [Fact]
    public async Task UpdateTicketStatusAsync_ShouldReturnStatusSuccessfullyUpdated_WhenStatusChangedInVariousTickets()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        HttpResponseMessage updateStatusResult1ForTicket1Response = await RequestToUpdateTicketStatus(createdTicket1.Id, TicketStatus.InProgress);
        updateStatusResult1ForTicket1Response.EnsureSuccessStatusCode();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        HttpResponseMessage updateStatusResult2ForTicket2Response = await RequestToUpdateTicketStatus(createdTicket2.Id, TicketStatus.InProgress);
        updateStatusResult2ForTicket2Response.EnsureSuccessStatusCode();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        HttpResponseMessage updateStatusResult3ForTicket2Response = await RequestToUpdateTicketStatus(createdTicket2.Id, TicketStatus.Resolved);
        updateStatusResult3ForTicket2Response.EnsureSuccessStatusCode();

        TicketQuery ticketQuery = CreateTicketQuery();

        HttpResponseMessage getAllTicketsResponse = await RequestToGetAllTickets(ticketQuery);
        Paginator<ReturnTicketDto>? allTickets = await ReadFromJsonAsync<Paginator<ReturnTicketDto>>(getAllTicketsResponse);
        allTickets.Should().NotBeNull();

        ReturnTicketDto returnedTicket1 = allTickets.Items.ElementAt(1);
        ReturnTicketDto returnedTicket2 = allTickets.Items.ElementAt(0);

        // Assert
        allTickets.Page.Should().Be(ticketQuery.Page);
        allTickets.PageSize.Should().Be(ticketQuery.PageSize);
        allTickets.TotalCount.Should().Be(2);
        allTickets.Items.Count.Should().Be(2);

        returnedTicket1.Id.Should().Be(createdTicket1.Id);
        returnedTicket1.Title.Should().Be(createdTicket1.Title);
        returnedTicket1.Description.Should().Be(createdTicket1.Description);
        returnedTicket1.ReporterEmail.Should().Be(createdTicket1.ReporterEmail);
        returnedTicket1.AssigneeEmail.Should().Be(createdTicket1.AssigneeEmail);
        returnedTicket1.Priority.Should().Be(createdTicket1.Priority);
        returnedTicket1.Status.Should().Be(TicketStatus.InProgress);
        returnedTicket1.CreatedAt.Should().Be(createdTicket1.CreatedAt);
        returnedTicket1.UpdatedAt.Should().BeAfter(createdTicket1.CreatedAt);
        returnedTicket1.UpdatedAt.Should().Be(createdTicket1.UpdatedAt + TimeSpan.FromMinutes(10));

        returnedTicket2.Id.Should().Be(createdTicket2.Id);
        returnedTicket2.Title.Should().Be(createdTicket2.Title);
        returnedTicket2.Description.Should().Be(createdTicket2.Description);
        returnedTicket2.ReporterEmail.Should().Be(createdTicket2.ReporterEmail);
        returnedTicket2.AssigneeEmail.Should().Be(createdTicket2.AssigneeEmail);
        returnedTicket2.Priority.Should().Be(createdTicket2.Priority);
        returnedTicket2.Status.Should().Be(TicketStatus.Resolved);
        returnedTicket2.CreatedAt.Should().Be(createdTicket2.CreatedAt);
        returnedTicket2.UpdatedAt.Should().BeAfter(createdTicket2.CreatedAt);
        returnedTicket2.UpdatedAt.Should().Be(createdTicket2.UpdatedAt + TimeSpan.FromMinutes(15));
    }
    #endregion

    #region UpdateTicketAssigneeEmail Tests
    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnTicket_WhenAssigneeEmailIsUpdated()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        string assigneeEmail = "test@example.com";

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        updateTicketAssigneeEmailResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketAssigneeEmail = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketAssigneeEmailResponse);
        updatedTicketAssigneeEmail.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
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
        updatedTicketAssigneeEmail.Should().BeEquivalentTo(returnedTicket);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        string assigneeEmail = "test@example.com";

        // Act
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(nonExistentTicketId, assigneeEmail);
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);
        problemDetails.Should().NotBeNull();

        // Assert
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Theory]
    [MemberData(nameof(InvalidTicketAssigneeEmail))]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnBadRequest_WhenAssigneeEmailIsInvalid(string? assigneeEmail)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task UpdateTicketAssigneeEmail_ShouldReturnConflict_WhenTicketStatusIsClosed()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        string assigneeEmail = "test@example.com";

        await using var arrangeContext = _postgresFixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Act
        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage updateTicketAssigneeEmailResponse = await RequestToUpdateTicketAssigneeEmail(createdTicket.Id, assigneeEmail);
        updateTicketAssigneeEmailResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketAssigneeEmailResponse);
        problemDetails.Should().NotBeNull();

        using HttpResponseMessage getTicketByIdResponse = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponse.EnsureSuccessStatusCode();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        // Assert
        problemDetails.Title.Should().Be("Ticket status is closed");
        problemDetails.Detail.Should().Be("The ticket cannot be updated because its status is closed.");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Id.Should().Be(createdTicket.Id);
        returnedTicket.Title.Should().Be(createdTicket.Title);
        returnedTicket.Description.Should().Be(createdTicket.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.Priority.Should().Be(createdTicket.Priority);
        returnedTicket.Status.Should().Be(TicketStatus.Closed);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt);
    }
    #endregion

    #region GetAllTicketStatusHistory Tests
    [Fact]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenNoFiltersAreApplied()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatusResponse1.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketStatus1 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse1);
        updatedTicketStatus1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatusResponse2.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketStatus2 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse2);
        updatedTicketStatus2.Should().NotBeNull();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery();

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistoryResponse.EnsureSuccessStatusCode();
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto1 = allTicketStatusHistory.Items.ElementAt(0);
        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto2 = allTicketStatusHistory.Items.ElementAt(1);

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
    }

    [Fact]
    public async Task GetAllTicketStatusHistory_ShouldReturnAllTicketStatusHistory_WhenFiltersAreApplied()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatusResponse1.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketStatus1 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse1);
        updatedTicketStatus1.Should().NotBeNull();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatusResponse2.EnsureSuccessStatusCode();
        ReturnTicketDto? updatedTicketStatus2 = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketStatusResponse2);
        updatedTicketStatus2.Should().NotBeNull();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(2, 1);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistoryResponse.EnsureSuccessStatusCode();
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);
        allTicketStatusHistory.Should().NotBeNull();

        ReturnTicketStatusChangeDto returnedTicketStatusChangeDto = allTicketStatusHistory.Items.ElementAt(0);

        // Assert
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
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(page, pageSize);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistoryResponse.EnsureSuccessStatusCode();
        Paginator<ReturnTicketStatusChangeDto>? allTicketStatusHistory =
            await ReadFromJsonAsync<Paginator<ReturnTicketStatusChangeDto>>(allTicketStatusHistoryResponse);
        allTicketStatusHistory.Should().NotBeNull();

        // Assert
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
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        TicketStatusChangeQuery ticketStatusChangeQuery = CreateTicketStatusChangeQuery(page, pageSize);

        // Act
        using HttpResponseMessage allTicketStatusHistoryResponse =
            await RequestToGetAllTicketStatusHistory(createdTicket.Id, ticketStatusChangeQuery);
        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(allTicketStatusHistoryResponse);
        problemDetails.Should().NotBeNull();

        // Assert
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
        allTicketStatusHistoryResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(allTicketStatusHistoryResponse);
        problemDetails.Should().NotBeNull();

        // Assert
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion

    #region UpdateTicket Tests
    [Fact]
    public async Task UpdateTicket_ShouldReturnTicket_WhenTicketIsUpdated()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.High);

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketResponse = await RequestToUpdateTicket(createdTicket.Id, updateTicketDto, eTag1);
        updateTicketResponse.EnsureSuccessStatusCode();
        updateTicketResponse.Headers.ETag.Should().NotBeNull();
        string eTag2 = updateTicketResponse.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketResponse);

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag3 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        returnedTicket.Should().NotBeNull();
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
        returnedTicket.Should().BeEquivalentTo(returnedTicketByIdAfterUpdate);

        eTag2.Should().NotBeEquivalentTo(eTag1);
        eTag2.Should().BeEquivalentTo(eTag3);
    }

    [Theory]
    [MemberData(nameof(InvalidUpdateTicket))]
    public async Task UpdateTicket_ShouldReturnBadRequest_WhenRequestIsInvalid(string? title, string? description, string? priority)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        object invalidRequest = new
        {
            Title = title,
            Description = description,
            Priority = priority
        };

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/tickets/{createdTicket.Id}");
        request.Content = JsonContent.Create(invalidRequest, options: TestJsonOptions.Default);
        request.Headers.TryAddWithoutValidation("If-Match", eTag1);
        using HttpResponseMessage updateTicketResponse = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        updateTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        updateTicketResponse.Headers.ETag.Should().BeNull();

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag2 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        returnedTicketByIdAfterUpdate.Should().BeEquivalentTo(returnedTicketByIdBeforeUpdate);

        eTag2.Should().BeEquivalentTo(eTag1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task UpdateTicket_ShouldReturnBadRequest_WhenPriorityIsNumber(int priority)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        object invalidRequest = new
        {
            Title = "Updated test Ticket",
            Description = "This is a test update-ticket.",
            Priority = priority
        };

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/tickets/{createdTicket.Id}");
        request.Content = JsonContent.Create(invalidRequest, options: TestJsonOptions.Default);
        request.Headers.TryAddWithoutValidation("If-Match", eTag1);
        using HttpResponseMessage updateTicketResponse = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        updateTicketResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        updateTicketResponse.Headers.ETag.Should().BeNull();

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag2 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        returnedTicketByIdAfterUpdate.Should().BeEquivalentTo(returnedTicketByIdBeforeUpdate);

        eTag2.Should().BeEquivalentTo(eTag1);
    }

    [Fact]
    public async Task UpdateTicket_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        Guid nonExistentTicketId = Guid.NewGuid();

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.High);

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        // Act
        using HttpResponseMessage updateTicketResponse = await RequestToUpdateTicket(nonExistentTicketId, updateTicketDto, eTag1);
        updateTicketResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        updateTicketResponse.Headers.ETag.Should().BeNull();
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketResponse);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateTicket_ShouldReturnConflict_WhenTicketStatusIsClosed()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.High);

        await using var arrangeContext = _postgresFixture.CreateContext();
        Ticket? ticket = await arrangeContext.Tickets.FindAsync([createdTicket.Id], TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        ticket.Status = TicketStatus.Closed;
        await arrangeContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketResponse = await RequestToUpdateTicket(createdTicket.Id, updateTicketDto, eTag1);
        updateTicketResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        updateTicketResponse.Headers.ETag.Should().BeNull();
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketResponse);

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag2 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket status is closed");
        problemDetails.Detail.Should().Be("The ticket cannot be updated because its status is closed.");
        problemDetails.Status.Should().Be(StatusCodes.Status409Conflict);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicketByIdAfterUpdate.Should().BeEquivalentTo(returnedTicketByIdBeforeUpdate);

        eTag2.Should().BeEquivalentTo(eTag1);
    }

    [Fact]
    public async Task UpdateTicket_ShouldReturnPreconditionFailed_WhenTicketIfMatchChanged()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        UpdateTicketDto updateTicketDto1 = CreateValidUpdateTicketDto(1, TicketPriority.High);
        UpdateTicketDto updateTicketDto2 = CreateValidUpdateTicketDto(2, TicketPriority.Critical);

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketResponse1 = await RequestToUpdateTicket(createdTicket.Id, updateTicketDto1, eTag1);
        updateTicketResponse1.EnsureSuccessStatusCode();
        updateTicketResponse1.Headers.ETag.Should().NotBeNull();
        string eTag2 = updateTicketResponse1.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(updateTicketResponse1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage updateTicketResponse2 = await RequestToUpdateTicket(createdTicket.Id, updateTicketDto2, eTag1);
        updateTicketResponse2.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        updateTicketResponse2.Headers.ETag.Should().BeNull();
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketResponse2);

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag3 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket precondition failed");
        problemDetails.Detail.Should().Be("The ticket has changed. Reload it before updating.");
        problemDetails.Status.Should().Be(StatusCodes.Status412PreconditionFailed);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Should().NotBeNull();
        returnedTicket.Id.Should().NotBeEmpty();
        returnedTicket.Title.Should().Be(updateTicketDto1.Title);
        returnedTicket.Description.Should().Be(updateTicketDto1.Description);
        returnedTicket.ReporterEmail.Should().Be(createdTicket.ReporterEmail);
        returnedTicket.AssigneeEmail.Should().Be(createdTicket.AssigneeEmail);
        returnedTicket.Priority.Should().Be(updateTicketDto1.Priority);
        returnedTicket.Status.Should().Be(createdTicket.Status);
        returnedTicket.CreatedAt.Should().Be(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().BeAfter(createdTicket.CreatedAt);
        returnedTicket.UpdatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
        returnedTicket.Should().BeEquivalentTo(returnedTicketByIdAfterUpdate);

        eTag2.Should().NotBeEquivalentTo(eTag1);
        eTag2.Should().BeEquivalentTo(eTag3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task UpdateTicket_ShouldReturnPreconditionRequired_WhenTicketIfMatchIsMissing(string? ifMatch)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        UpdateTicketDto updateTicketDto = CreateValidUpdateTicketDto(1, TicketPriority.High);

        using HttpResponseMessage getTicketByIdResponseBeforeUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseBeforeUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseBeforeUpdate.Headers.ETag.Should().NotBeNull();
        string eTag1 = getTicketByIdResponseBeforeUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdBeforeUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseBeforeUpdate);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage updateTicketResponse = await RequestToUpdateTicket(createdTicket.Id, updateTicketDto, ifMatch);
        updateTicketResponse.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        updateTicketResponse.Headers.ETag.Should().BeNull();
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(updateTicketResponse);

        using HttpResponseMessage getTicketByIdResponseAfterUpdate = await RequestToGetTicketById(createdTicket.Id);
        getTicketByIdResponseAfterUpdate.EnsureSuccessStatusCode();
        getTicketByIdResponseAfterUpdate.Headers.ETag.Should().NotBeNull();
        string eTag3 = getTicketByIdResponseAfterUpdate.Headers.ETag.ToString();
        ReturnTicketDto? returnedTicketByIdAfterUpdate = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponseAfterUpdate);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("If-Match is missing");
        problemDetails.Detail.Should().Be("The If-Match header is required.");
        problemDetails.Status.Should().Be(StatusCodes.Status428PreconditionRequired);
        problemDetails.Type.Should().BeNull();                  // NODE: HTTP 428 (Precondition Required) may, by default, lack a Type
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicketByIdAfterUpdate.Should().BeEquivalentTo(returnedTicketByIdBeforeUpdate);

        eTag1.Should().BeEquivalentTo(eTag3);
    }
    #endregion

    #region GetTicketStatistics Tests
    [Fact]
    public async Task GetTicketStatistics_ShouldReturnTicketStatistics_WhenTicketExist()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        // Act
        using HttpResponseMessage ticketStatisticsResponse = await RequestToGetTicketStatistics(createdTicket.Id);
        ticketStatisticsResponse.EnsureSuccessStatusCode();
        TicketStatisticsDto? ticketStatistics = await ReadFromJsonAsync<TicketStatisticsDto>(ticketStatisticsResponse);
        ticketStatistics.Should().NotBeNull();

        // Assert
        ticketStatistics.CommentsCount.Should().Be(0);
        ticketStatistics.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetTicketStatistics_ShouldReturnTicketStatistics_WhenTicketStatusChanges()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatusResponse1.EnsureSuccessStatusCode();

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatusResponse2.EnsureSuccessStatusCode();

        // Act
        using HttpResponseMessage ticketStatisticsResponse = await RequestToGetTicketStatistics(createdTicket.Id);
        ticketStatisticsResponse.EnsureSuccessStatusCode();
        TicketStatisticsDto? ticketStatistics = await ReadFromJsonAsync<TicketStatisticsDto>(ticketStatisticsResponse);
        ticketStatistics.Should().NotBeNull();

        // Assert
        ticketStatistics.CommentsCount.Should().Be(0);
        ticketStatistics.StatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetTicketStatistics_ShouldReturnTicketStatistics_WhenCommentsAreAdded()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);
        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        using HttpResponseMessage ticketStatisticsResponse = await RequestToGetTicketStatistics(createdTicket.Id);
        ticketStatisticsResponse.EnsureSuccessStatusCode();
        TicketStatisticsDto? ticketStatistics = await ReadFromJsonAsync<TicketStatisticsDto>(ticketStatisticsResponse);
        ticketStatistics.Should().NotBeNull();

        // Assert
        ticketStatistics.CommentsCount.Should().Be(2);
        ticketStatistics.StatusChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task GetTicketStatistics_ShouldReturnTicketStatistics_WhenCommentsAndStatusChangesAreAdded()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        using HttpResponseMessage updateTicketStatusResponse1 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.InProgress);
        updateTicketStatusResponse1.EnsureSuccessStatusCode();

        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);

        using HttpResponseMessage updateTicketStatusResponse2 = await RequestToUpdateTicketStatus(createdTicket.Id, TicketStatus.Resolved);
        updateTicketStatusResponse2.EnsureSuccessStatusCode();

        _ = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        using HttpResponseMessage ticketStatisticsResponse = await RequestToGetTicketStatistics(createdTicket.Id);
        ticketStatisticsResponse.EnsureSuccessStatusCode();
        TicketStatisticsDto? ticketStatistics = await ReadFromJsonAsync<TicketStatisticsDto>(ticketStatisticsResponse);
        ticketStatistics.Should().NotBeNull();

        // Assert
        ticketStatistics.CommentsCount.Should().Be(2);
        ticketStatistics.StatusChangesCount.Should().Be(2);
    }

    [Fact]
    public async Task GetTicketStatistics_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage ticketStatisticsResponse = await RequestToGetTicketStatistics(nonExistentTicketId);
        ticketStatisticsResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(ticketStatisticsResponse);
        problemDetails.Should().NotBeNull();

        // Assert
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion
}