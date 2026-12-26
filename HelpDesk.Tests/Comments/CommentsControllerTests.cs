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

namespace HelpDesk.Tests.Comments;

[Collection("Postgres")]
public class CommentsControllerTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgresFixture;
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private FakeTimeProvider FakeTimeProvider => _factory.FakeTimeProvider;

    public CommentsControllerTests(PostgresFixture postgresFixture)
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
    public static TheoryData<string?, string?> InvalidCommentInputs => new()
    {
        { null, "Valid text" },
        { string.Empty, "Valid text" },
        { new string('A', 101), "Valid text" },
        { "Valid Author", null },
        { "Valid Author", string.Empty },
        { "Valid Author", new string('A', 2001) },
        { null, null },
        { string.Empty, string.Empty },
        { new string('A', 101), new string('A', 2001) }
    };

    public static TheoryData<string, string> ValidCommentInputs => new()
    {
        { "Valid Author", "Valid text" },
        { new string('A', 1), new string('B', 1) },
        { new string('A', 100), new string('B', 2000) }
    };
    #endregion

    #region Supporting Methods
    private static CreateCommentDto CreateValidCommentDto(int commentNum = 1) => new()
    {
        Author = $"Test Author {commentNum}",
        Text = $"This is a test comment num: {commentNum}."
    };

    private static CommentQuery CreateCommentQuery(int? page = null, int? pageSize = null)
    {
        var query = new CommentQuery();

        query.Page = page ?? query.Page;
        query.PageSize = pageSize ?? query.PageSize;

        return query;
    }

    private static Task<T?> ReadFromJsonAsync<T>(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<T>(TestJsonOptions.Default, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToCreateComment(Guid ticketId, CreateCommentDto createCommentDto)
        => _client.PostAsJsonAsync($"/api/tickets/{ticketId}/comments", createCommentDto, TestJsonOptions.Default, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetComments(Guid ticketId, CommentQuery commentQuery)
        => _client.GetAsync(
            $"/api/tickets/{ticketId}/comments?" +
            $"Page={commentQuery.Page}&" +
            $"PageSize={commentQuery.PageSize}",
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToDeleteComment(Guid ticketId, Guid commentId)
        => _client.DeleteAsync($"/api/tickets/{ticketId}/comments/{commentId}", TestContext.Current.CancellationToken);

    private async Task<ReturnTicketDto> CreateTicketAsync(int ticketNum = 1, TicketPriority ticketPriority = TicketPriority.Medium)
    {
        var createTicketDto = new CreateTicketDto
        {
            Title = $"Test Ticket {ticketNum}",
            Description = $"This is a test createdTicket num: {ticketNum}.",
            ReporterEmail = $"example{ticketNum}@example.com",
            Priority = ticketPriority
        };

        using HttpResponseMessage createTicketResponse = await _client.PostAsJsonAsync("/api/tickets",
            createTicketDto,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);
        createTicketResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnTicketDto? createdTicket = await ReadFromJsonAsync<ReturnTicketDto>(createTicketResponse);
        createdTicket.Should().NotBeNull();

        return createdTicket;
    }

    private async Task<ReturnTicketDto> GetTicketByIdAsync(Guid ticketId) 
    {
        using HttpResponseMessage getTicketByIdResponse = await _client.GetAsync($"/api/tickets/{ticketId}", TestContext.Current.CancellationToken);
        getTicketByIdResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        ReturnTicketDto? returnedTicket = await ReadFromJsonAsync<ReturnTicketDto>(getTicketByIdResponse);
        returnedTicket.Should().NotBeNull();

        return returnedTicket;
    }

    private async Task<ReturnCommentDto> CreateCommentInTicketAsync(Guid ticketId, int commentNum = 1) 
    {
        CreateCommentDto createCommentDto = CreateValidCommentDto(commentNum);

        using HttpResponseMessage createCommentResponse = await RequestToCreateComment(ticketId, createCommentDto);
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        ReturnCommentDto? createdComment = await ReadFromJsonAsync<ReturnCommentDto>(createCommentResponse);
        createdComment.Should().NotBeNull();

        return createdComment;
    }
    #endregion

    #region CreateComment Tests
    [Theory]
    [MemberData(nameof(ValidCommentInputs))]
    public async Task CreateComment_ShouldReturnCreatedComment_WhenInputIsValidAndTicketExists(string author, string text)
    {
        // Arrange
        var createCommentDto = new CreateCommentDto
        {
            Author = author,
            Text = text
        };

        ReturnTicketDto createdTicket = await CreateTicketAsync();

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        // Act
        using HttpResponseMessage createCommentResponse = await RequestToCreateComment(createdTicket.Id, createCommentDto);
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnCommentDto? createdComment = await ReadFromJsonAsync<ReturnCommentDto>(createCommentResponse);

        // Assert
        createdComment.Should().NotBeNull();
        createdComment.TicketId.Should().Be(createdTicket.Id);
        createdComment.Author.Should().Be(createCommentDto.Author);
        createdComment.Text.Should().Be(createCommentDto.Text);
        createdComment.CreatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
    }

    [Theory]
    [MemberData(nameof(InvalidCommentInputs))]
    public async Task CreateComment_ShouldReturnBadRequest_WhenInputIsInvalid(string? author, string? text)
    {
        // Arrange
        object invalidComment = new
        {
            Author = author,
            Text = text
        };

        ReturnTicketDto createdTicket = await CreateTicketAsync();

        // Act
        using HttpResponseMessage createCommentResponse = await _client.PostAsJsonAsync(
            $"/api/tickets/{createdTicket.Id}/comments",
            invalidComment,
            TestJsonOptions.Default,
            TestContext.Current.CancellationToken);

        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createCommentResponse);

        // Assert
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Fact]
    public async Task CreateComment_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        CreateCommentDto createCommentDto = CreateValidCommentDto();

        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage createCommentResponse = await RequestToCreateComment(nonExistentTicketId, createCommentDto);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(createCommentResponse);

        // Assert
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }
    #endregion

    #region GetComments Tests
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1, 100)]
    [InlineData(1000, 100)]
    public async Task GetComments_ShouldReturnComments_WhenQueryIsValid(int page, int pageSize)
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        CommentQuery commentQuery = CreateCommentQuery(page, pageSize);

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(createdTicket.Id, commentQuery);
        Paginator<ReturnCommentDto>? comments = await ReadFromJsonAsync<Paginator<ReturnCommentDto>>(getCommentsResponse);
        
        // Assert
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        comments.Should().NotBeNull();
        comments.Page.Should().Be(page);
        comments.PageSize.Should().Be(pageSize);
        comments.Items.Count.Should().Be(0);
        comments.TotalCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1001, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(1001, 101)]
    public async Task GetComments_ShouldReturnBadRequest_WhenQueryIsInvalid(int page, int pageSize) 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        CommentQuery commentQuery = CreateCommentQuery(page, pageSize);

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(createdTicket.Id, commentQuery);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getCommentsResponse);

        // Assert
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(StatusCodes.Status400BadRequest);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Fact]
    public async Task GetComments_ShouldReturnNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        CommentQuery commentQuery = CreateCommentQuery();

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(nonExistentTicketId, commentQuery);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(getCommentsResponse);

        // Assert
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();
    }

    [Fact]
    public async Task GetComments_ShouldReturnComments_WhenFiltersIsApplied() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        CommentQuery commentQuery = CreateCommentQuery(2, 1);

        _ = await CreateCommentInTicketAsync(createdTicket.Id, 1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnCommentDto createdComment2 = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(createdTicket.Id, commentQuery);
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnCommentDto>? comments = await ReadFromJsonAsync<Paginator<ReturnCommentDto>>(getCommentsResponse);

        // Assert
        comments.Should().NotBeNull();
        comments.Page.Should().Be(commentQuery.Page);
        comments.PageSize.Should().Be(commentQuery.PageSize);
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);
    }

    [Fact]
    public async Task GetComments_ShouldReturnComments_WhenNoFiltersAreApplied() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        CommentQuery commentQuery = CreateCommentQuery();

        ReturnCommentDto createdComment1 = await CreateCommentInTicketAsync(createdTicket.Id, 1);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        ReturnCommentDto createdComment2 = await CreateCommentInTicketAsync(createdTicket.Id, 2);

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(createdTicket.Id, commentQuery);
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnCommentDto>? comments = await ReadFromJsonAsync<Paginator<ReturnCommentDto>>(getCommentsResponse);
        comments.Should().NotBeNull();

        ReturnCommentDto returnedComment1 = comments.Items.ElementAt(0);
        ReturnCommentDto returnedComment2 = comments.Items.ElementAt(1);

        // Assert
        comments.Page.Should().Be(commentQuery.Page);
        comments.PageSize.Should().Be(commentQuery.PageSize);
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(2);

        returnedComment1.Id.Should().NotBeEmpty();
        returnedComment1.TicketId.Should().Be(createdTicket.Id);
        returnedComment1.Author.Should().Be(createdComment1.Author);
        returnedComment1.Text.Should().Be(createdComment1.Text);
        returnedComment1.CreatedAt.Should().Be(createdTicket.CreatedAt);

        returnedComment2.Id.Should().NotBeEmpty();
        returnedComment2.TicketId.Should().Be(createdTicket.Id);
        returnedComment2.Author.Should().Be(createdComment2.Author);
        returnedComment2.Text.Should().Be(createdComment2.Text);
        returnedComment2.CreatedAt.Should().Be(createdTicket.CreatedAt + TimeSpan.FromMinutes(5));
    }
    #endregion

    #region DeleteComment Tests
    [Fact]
    public async Task DeleteComment_ShouldReturnNoContent_WhenCommentIsDeleted() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        ReturnCommentDto createdComment = await CreateCommentInTicketAsync(createdTicket.Id);

        // Act
        using HttpResponseMessage deleteCommentResponse = await RequestToDeleteComment(createdTicket.Id, createdComment.Id);

        ReturnTicketDto returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        // Assert
        deleteCommentResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task DeleteComment_ShouldReturnNotFound_WhenCommentDoesNotExist() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        Guid nonExistentCommentId = Guid.NewGuid();

        // Act
        using HttpResponseMessage deleteCommentResponse = await RequestToDeleteComment(createdTicket.Id, nonExistentCommentId);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(deleteCommentResponse);

        ReturnTicketDto returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        // Assert
        deleteCommentResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Comment not found");
        problemDetails.Detail.Should().Be("No comment could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task DeleteComment_ShouldReturnNotFound_WhenCommentIsAlreadyDeleted()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        ReturnCommentDto createdComment = await CreateCommentInTicketAsync(createdTicket.Id);

        // Act
        using HttpResponseMessage deleteCommentResponse1 = await RequestToDeleteComment(createdTicket.Id, createdComment.Id);
        deleteCommentResponse1.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage deleteCommentResponse2 = await RequestToDeleteComment(createdTicket.Id, createdComment.Id);
        deleteCommentResponse2.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(deleteCommentResponse2);

        ReturnTicketDto returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        // Assert
        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Comment not found");
        problemDetails.Detail.Should().Be("No comment could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.Should().BeEquivalentTo(createdTicket);
    }

    [Fact]
    public async Task DeleteComment_ShouldReturnNotFound_WhenTicketDoesNotRelateToThisComment()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketAsync(1);
        ReturnTicketDto createdTicket2 = await CreateTicketAsync(2);

        ReturnCommentDto createdComment = await CreateCommentInTicketAsync(createdTicket1.Id);

        // Act
        using HttpResponseMessage deleteCommentResponse = await RequestToDeleteComment(createdTicket2.Id, createdComment.Id);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(deleteCommentResponse);

        ReturnTicketDto returnedTicket1 = await GetTicketByIdAsync(createdTicket1.Id);
        ReturnTicketDto returnedTicket2 = await GetTicketByIdAsync(createdTicket2.Id);

        // Assert
        deleteCommentResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Comment not found");
        problemDetails.Detail.Should().Be("No comment could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket1.CommentsCount.Should().Be(1);

        returnedTicket2.Should().BeEquivalentTo(createdTicket2);
    }

    [Fact]
    public async Task DeleteComment_ShouldReturnNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketAsync();

        Guid nonExistentTicketId = Guid.NewGuid();

        ReturnCommentDto createdComment = await CreateCommentInTicketAsync(createdTicket.Id);

        // Act
        using HttpResponseMessage deleteCommentResponse = await RequestToDeleteComment(nonExistentTicketId, createdComment.Id);
        ProblemDetails? problemDetails = await ReadFromJsonAsync<ProblemDetails>(deleteCommentResponse);

        ReturnTicketDto returnedTicket = await GetTicketByIdAsync(createdTicket.Id);

        // Assert
        deleteCommentResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        problemDetails.Should().NotBeNull();
        problemDetails.Title.Should().Be("Ticket not found");
        problemDetails.Detail.Should().Be("No ticket could be found with this ID.");
        problemDetails.Status.Should().Be(StatusCodes.Status404NotFound);
        problemDetails.Type.Should().NotBeNullOrWhiteSpace();
        problemDetails.Extensions.Should().ContainKey("traceId");
        problemDetails.Extensions["traceId"].Should().NotBeNull();

        returnedTicket.CommentsCount.Should().Be(1);
    }
    #endregion
}
