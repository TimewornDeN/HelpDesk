using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.API.Mappings;
using HelpDesk.Tests.Customisation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace HelpDesk.Tests.Comments;

[Collection("Postgres")]
public class CommentServiceTests(PostgresFixture fixture) : IAsyncLifetime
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

    private async Task<ReturnCommentDto?> CreateCommentAsync(Guid ticketId, CreateCommentDto createCommentDto)
    {
        await using var context = _fixture.CreateContext();
        var commentService = new CommentService(context, _fakeTimeProvider);
        return await commentService.CreateCommentAsync(ticketId, createCommentDto, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<ReturnCommentDto>?> GetCommentsAsync(Guid ticketId, CommentQuery commentQuery)
    {
        await using var context = _fixture.CreateContext();
        var commentService = new CommentService(context, _fakeTimeProvider);
        return await commentService.GetCommentsAsync(ticketId, commentQuery, TestContext.Current.CancellationToken);
    }

    private async Task<DeleteCommentOutcome> DeleteCommentAsync(Guid ticketId, Guid commentId)
    {
        await using var context = _fixture.CreateContext();
        var commentService = new CommentService(context, _fakeTimeProvider);
        return await commentService.DeleteCommentAsync(ticketId, commentId, TestContext.Current.CancellationToken);
    }

    private async Task<int> GetCommentsCountInDatabase()
    {
        await using var context = _fixture.CreateContext();
        return await context.Comments.CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<ReturnCommentDto>> GetTicketCommentsFromDatabase(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        return await context.Comments
            .AsNoTracking()
            .Where(c => c.TicketId == ticketId)
            .Select(CommentMappings.MapToReturnCommentDtoExpression)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<ReturnTicketDto?> GetTicketFromDatabase(Guid ticketId)
    {
        await using var context = _fixture.CreateContext();
        return await context.Tickets
            .AsNoTracking()
            .Where(t => t.Id == ticketId)
            .Select(TicketMappings.MapToReturnTicketDtoExpression)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
    }

    private async Task<ReturnTicketDto> CreateTicketInDatabase(int ticketNum = 1)
    {
        var utcNow = _fakeTimeProvider.GetUtcNow();

        var createdTicket = new Ticket
        {
            Id = Guid.CreateVersion7(),
            Title = $"Test Ticket {ticketNum}",
            Description = $"This is a test createdTicket num: {ticketNum}.",
            ReporterEmail = $"example{ticketNum}@example.com",
            Priority = TicketPriority.Medium,
            Status = TicketStatus.Open,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        await using var context = _fixture.CreateContext();
        context.Tickets.Add(createdTicket);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return TicketMappings.MapToReturnTicketDto(createdTicket);
    }
    #endregion

    #region CreateCommentAsync Tests
    [Fact]
    public async Task CreateCommentAsync_ShouldReturnComment_WhenCommentIsCreated()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto = CreateValidCommentDto();

        // Act
        ReturnCommentDto? createdComment = await CreateCommentAsync(createdTicket.Id, createCommentDto);

        ReturnTicketDto? returnedTicket = await GetTicketFromDatabase(createdTicket.Id);
        List<ReturnCommentDto> returnedTicketComments = await GetTicketCommentsFromDatabase(createdTicket.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        createdComment.Should().NotBeNull();
        createdComment.Author.Should().Be(createCommentDto.Author);
        createdComment.Text.Should().Be(createCommentDto.Text);

        returnedTicket.Should().NotBeNull();
        returnedTicket.CommentsCount.Should().Be(1);

        returnedTicketComments.Count.Should().Be(1);
        returnedTicketComments.Should().ContainEquivalentOf(createdComment);

        commentsCount.Should().Be(1);
    }

    [Fact]
    public async Task CreateCommentAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        CreateCommentDto createCommentDto = CreateValidCommentDto();

        // Act
        ReturnCommentDto? createdComment = await CreateCommentAsync(nonExistentTicketId, createCommentDto);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        createdComment.Should().BeNull();

        commentsCount.Should().Be(0);
    }
    #endregion

    #region GetCommentsAsync Tests
    [Fact]
    public async Task GetCommentsAsync_ShouldReturnComments_WhenQueryIsDefaultAndTicketExists()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto1 = CreateValidCommentDto(1);
        ReturnCommentDto? createdComment1 = await CreateCommentAsync(createdTicket.Id, createCommentDto1);
        createdComment1.Should().NotBeNull();

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateCommentDto createCommentDto2 = CreateValidCommentDto(2);
        ReturnCommentDto? createdComment2 = await CreateCommentAsync(createdTicket.Id, createCommentDto2);
        createdComment2.Should().NotBeNull();

        CommentQuery commentQuery = CreateCommentQuery();

        // Act
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(createdTicket.Id, commentQuery);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        comments.Should().NotBeNull();
        comments.Page.Should().Be(commentQuery.Page);
        comments.PageSize.Should().Be(commentQuery.PageSize);
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(2);
        comments.Items.Should().ContainEquivalentOf(createdComment1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);

        commentsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetCommentsAsync_ShouldReturnComments_WhenQueryIsAppliedAndTicketExists()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto1 = CreateValidCommentDto(1);
        ReturnCommentDto? createdComment1 = await CreateCommentAsync(createdTicket.Id, createCommentDto1);
        createdComment1.Should().NotBeNull();

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateCommentDto createCommentDto2 = CreateValidCommentDto(2);
        ReturnCommentDto? createdComment2 = await CreateCommentAsync(createdTicket.Id, createCommentDto2);
        createdComment2.Should().NotBeNull();

        CommentQuery commentQuery = CreateCommentQuery(2, 1);

        // Act
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(createdTicket.Id, commentQuery);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        comments.Should().NotBeNull();
        comments.Page.Should().Be(commentQuery.Page);
        comments.PageSize.Should().Be(commentQuery.PageSize);
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);

        commentsCount.Should().Be(2);
    }

    [Fact]
    public async Task GetCommentsAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        CommentQuery commentQuery = CreateCommentQuery();

        // Act
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(nonExistentTicketId, commentQuery);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        comments.Should().BeNull();

        commentsCount.Should().Be(0);
    }
    #endregion

    #region DeleteCommentAsync Tests
    [Fact]
    public async Task DeleteCommentAsync_ShouldReturnCommentSuccessfullyDeleted_WhenCommentIsDeleted()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto1 = CreateValidCommentDto(1);
        ReturnCommentDto? createdComment1 = await CreateCommentAsync(createdTicket.Id, createCommentDto1);
        createdComment1.Should().NotBeNull();

        _fakeTimeProvider.Advance(TimeSpan.FromMinutes(5));

        CreateCommentDto createCommentDto2 = CreateValidCommentDto(2);
        ReturnCommentDto? createdComment2 = await CreateCommentAsync(createdTicket.Id, createCommentDto2);
        createdComment2.Should().NotBeNull();

        // Act
        DeleteCommentOutcome deleteCommentOutcome = await DeleteCommentAsync(createdTicket.Id, createdComment2.Id);

        ReturnTicketDto? returnedTicket = await GetTicketFromDatabase(createdTicket.Id);
        List<ReturnCommentDto> returnedTicketComments = await GetTicketCommentsFromDatabase(createdTicket.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        deleteCommentOutcome.Should().Be(DeleteCommentOutcome.CommentSuccessfullyDeleted);

        returnedTicket.Should().NotBeNull();
        returnedTicket.CommentsCount.Should().Be(1);

        returnedTicketComments.Count.Should().Be(1);
        returnedTicketComments.Should().ContainEquivalentOf(createdComment1);

        commentsCount.Should().Be(1);
    }

    [Fact]
    public async Task DeleteCommentAsync_ShouldReturnCommentNotFound_WhenCommentDoesNotExist()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        Guid nonExistentCommentId = Guid.NewGuid();

        // Act
        DeleteCommentOutcome deleteCommentOutcome = await DeleteCommentAsync(createdTicket.Id, nonExistentCommentId);

        ReturnTicketDto? returnedTicket = await GetTicketFromDatabase(createdTicket.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        deleteCommentOutcome.Should().Be(DeleteCommentOutcome.CommentNotFound);

        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);

        commentsCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteCommentAsync_ShouldReturnCommentNotFound_WhenCommentIsAlreadyDeleted()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto = CreateValidCommentDto();
        ReturnCommentDto? createdComment = await CreateCommentAsync(createdTicket.Id, createCommentDto);
        createdComment.Should().NotBeNull();

        // Act
        DeleteCommentOutcome deleteCommentOutcome1 = await DeleteCommentAsync(createdTicket.Id, createdComment.Id);
        deleteCommentOutcome1.Should().Be(DeleteCommentOutcome.CommentSuccessfullyDeleted);

        DeleteCommentOutcome deleteCommentOutcome2 = await DeleteCommentAsync(createdTicket.Id, createdComment.Id);
        deleteCommentOutcome2.Should().Be(DeleteCommentOutcome.CommentNotFound);

        ReturnTicketDto? returnedTicket = await GetTicketFromDatabase(createdTicket.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        returnedTicket.Should().NotBeNull();
        returnedTicket.Should().BeEquivalentTo(createdTicket);

        commentsCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteCommentAsync_ShouldReturnCommentNotFound_WhenTicketDoesNotRelateToThisComment()
    {
        // Arrange
        ReturnTicketDto createdTicket1 = await CreateTicketInDatabase(1);
        ReturnTicketDto createdTicket2 = await CreateTicketInDatabase(2);

        CreateCommentDto createCommentDto = CreateValidCommentDto();
        ReturnCommentDto? createdComment = await CreateCommentAsync(createdTicket1.Id, createCommentDto);
        createdComment.Should().NotBeNull();

        // Act
        DeleteCommentOutcome deleteCommentOutcome = await DeleteCommentAsync(createdTicket2.Id, createdComment.Id);

        ReturnTicketDto? returnedTicket1 = await GetTicketFromDatabase(createdTicket1.Id);
        List<ReturnCommentDto> returnedTicketComments1 = await GetTicketCommentsFromDatabase(createdTicket1.Id);

        ReturnTicketDto? returnedTicket2 = await GetTicketFromDatabase(createdTicket2.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        deleteCommentOutcome.Should().Be(DeleteCommentOutcome.CommentNotFound);

        returnedTicket1.Should().NotBeNull();
        returnedTicket1.CommentsCount.Should().Be(1);
        returnedTicketComments1.Count.Should().Be(1);

        returnedTicket2.Should().NotBeNull();
        returnedTicket2.Should().BeEquivalentTo(createdTicket2);

        commentsCount.Should().Be(1);
    }

    [Fact]
    public async Task DeleteCommentAsync_ShouldReturnTicketNotFound_WhenTicketDoesNotExist()
    {
        // Arrange
        ReturnTicketDto createdTicket = await CreateTicketInDatabase();

        Guid nonExistentTicketId = Guid.NewGuid();

        CreateCommentDto createCommentDto = CreateValidCommentDto();
        ReturnCommentDto? createdComment = await CreateCommentAsync(createdTicket.Id, createCommentDto);
        createdComment.Should().NotBeNull();

        // Act
        DeleteCommentOutcome deleteCommentOutcome = await DeleteCommentAsync(nonExistentTicketId, createdComment.Id);

        ReturnTicketDto? returnedTicket = await GetTicketFromDatabase(createdTicket.Id);
        List<ReturnCommentDto> returnedTicketComments = await GetTicketCommentsFromDatabase(createdTicket.Id);

        int commentsCount = await GetCommentsCountInDatabase();

        // Assert
        deleteCommentOutcome.Should().Be(DeleteCommentOutcome.TicketNotFound);

        returnedTicket.Should().NotBeNull();

        returnedTicket.CommentsCount.Should().Be(1);
        returnedTicketComments.Count.Should().Be(1);

        commentsCount.Should().Be(1);
    }
    #endregion
}