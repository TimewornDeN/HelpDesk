using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.Extensions.Time.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HelpDesk.Tests.Comments;

[Collection("Postgres")]
public class CommentsControllerTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgresFixture;
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private FakeTimeProvider FakeTimeProvider => _factory.FakeTimeProvider;
    private static readonly JsonSerializerOptions JsonOptions = CustomJsonSerializerOptions.JsonOptions;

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
    private static CreateCommentDto CreateValidCommentDto() => new()
    {
        Author = "Test Author",
        Text = "This is a test comment."
    };

    private async Task<ReturnTicketDto> CreateTicketInDatabase()
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/tickets", new CreateTicketDto
        {
            Title = "Test Ticket",
            Description = "This is a test ticket.",
            ReporterEmail = "test@example.com",
            Priority = TicketPriority.Medium
        }, JsonOptions, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnTicketDto? ticket = await response.Content.ReadFromJsonAsync<ReturnTicketDto>(JsonOptions, TestContext.Current.CancellationToken);
        ticket.Should().NotBeNull();
        return ticket;
    }

    private Task<HttpResponseMessage> RequestToCreateComment(Guid ticketId, CreateCommentDto createCommentDto)
        => _client.PostAsJsonAsync($"/api/tickets/{ticketId}/comments", createCommentDto, JsonOptions, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RequestToGetComments(Guid ticketId, CommentQuery commentQuery)
        => _client.GetAsync(
            $"/api/tickets/{ticketId}/comments?" +
            $"Page={commentQuery.Page}&" +
            $"PageSize={commentQuery.PageSize}",
            TestContext.Current.CancellationToken);

    private static Task<T?> ReadFromJsonAsync<T>(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<T>(JsonOptions, TestContext.Current.CancellationToken);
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

        ReturnTicketDto ticket = await CreateTicketInDatabase();

        // Act
        using HttpResponseMessage createCommentResponse = await RequestToCreateComment(ticket.Id, createCommentDto);
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnCommentDto? createdComment = await ReadFromJsonAsync<ReturnCommentDto>(createCommentResponse);

        // Assert
        createdComment.Should().NotBeNull();
        createdComment.TicketId.Should().Be(ticket.Id);
        createdComment.Author.Should().Be(createCommentDto.Author);
        createdComment.Text.Should().Be(createCommentDto.Text);
        createdComment.CreatedAt.Should().Be(FakeTimeProvider.GetUtcNow());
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

        ReturnTicketDto ticket = await CreateTicketInDatabase();

        // Act
        using HttpResponseMessage createCommentResponse = await _client.PostAsJsonAsync(
            $"/api/tickets/{ticket.Id}/comments",
            invalidComment,
            JsonOptions, TestContext.Current.CancellationToken);

        // Assert
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateComment_ShouldReturnNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        CreateCommentDto createCommentDto = CreateValidCommentDto();

        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage createCommentResponse = await RequestToCreateComment(nonExistentTicketId, createCommentDto);

        // Assert
        createCommentResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
    #endregion

    #region GetComments Tests
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1000, 1)]
    [InlineData(1, 100)]
    [InlineData(1000, 100)]
    public async Task GetComments_ShouldReturnComments_WhenQueryIsValidAndTicketExists(int page, int pageSize)
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();

        var commentQuery = new CommentQuery
        {
            Page = page,
            PageSize = pageSize
        };

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(ticket.Id, commentQuery);
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnCommentDto>? comments = await ReadFromJsonAsync<Paginator<ReturnCommentDto>>(getCommentsResponse);
        
        // Assert
        comments.Should().NotBeNull();
        comments.Items.Should().BeEmpty();
        comments.Page.Should().Be(page);
        comments.PageSize.Should().Be(pageSize);
        comments.TotalCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(2001, 20)]
    [InlineData(2, 0)]
    [InlineData(2, 101)]
    [InlineData(2001, 101)]
    public async Task GetComments_ShouldReturnBadRequest_WhenQueryIsInvalid(int page, int pageSize) 
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();

        var commentQuery = new CommentQuery
        {
            Page = page,
            PageSize = pageSize
        };

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(ticket.Id, commentQuery);

        // Assert
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetComments_ShouldReturnNotFound_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(nonExistentTicketId, new CommentQuery());

        // Assert
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetComments_ShouldReturnComments_WhenQueryIsApplied() 
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();

        var comment1 = new CreateCommentDto
        {
            Author = "Author 1",
            Text = "Text 1",
        };

        var comment2 = new CreateCommentDto
        {
            Author = "Author 2",
            Text = "Text 2",
        };

        var commentQuery = new CommentQuery
        {
            Page = 2,
            PageSize = 1
        };

        using HttpResponseMessage createCommentResponse1 = await RequestToCreateComment(ticket.Id, comment1);
        createCommentResponse1.StatusCode.Should().Be(HttpStatusCode.Created);

        FakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage createCommentResponse2 = await RequestToCreateComment(ticket.Id, comment2);
        createCommentResponse2.StatusCode.Should().Be(HttpStatusCode.Created);
        ReturnCommentDto? createdComment2 = await ReadFromJsonAsync<ReturnCommentDto>(createCommentResponse2);
        createdComment2.Should().NotBeNull();

        // Act
        using HttpResponseMessage getCommentsResponse = await RequestToGetComments(ticket.Id, commentQuery);
        getCommentsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        Paginator<ReturnCommentDto>? comments = await ReadFromJsonAsync<Paginator<ReturnCommentDto>>(getCommentsResponse);

        // Assert
        comments.Should().NotBeNull();
        comments.Page.Should().Be(2);
        comments.PageSize.Should().Be(1);
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);
    }
    #endregion
}
