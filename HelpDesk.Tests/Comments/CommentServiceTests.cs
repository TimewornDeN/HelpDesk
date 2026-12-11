using FluentAssertions;
using HelpDesk.API.Common;
using HelpDesk.API.Features.Comments;
using HelpDesk.API.Features.Comments.Contracts;
using HelpDesk.API.Features.Tickets;
using HelpDesk.API.Features.Tickets.Contracts;
using HelpDesk.Tests.Customisation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using System.Linq.Expressions;

namespace HelpDesk.Tests.Comments;

[Collection("Postgres")]
public class CommentServiceTests(PostgresFixture fixture) : IAsyncLifetime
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
    private static CreateCommentDto CreateValidCommentDto() => new()
    {
        Author = "Test Author",
        Text = "This is a test comment."
    };

    private async Task<ReturnCommentDto?> CreateCommentAsync(Guid ticketId, CreateCommentDto createCommentDto)
    {
        await using var context = _fixture.CreateContext();
        var commentService = new CommentService(context, _timeProvider);
        return await commentService.CreateCommentAsync(ticketId, createCommentDto, TestContext.Current.CancellationToken);
    }

    private async Task<Paginator<ReturnCommentDto>?> GetCommentsAsync(Guid ticketId, CommentQuery query)
    {
        await using var context = _fixture.CreateContext();
        var commentService = new CommentService(context, _timeProvider);
        return await commentService.GetCommentsAsync(ticketId, query, TestContext.Current.CancellationToken);
    }

    private static readonly Expression<Func<Ticket, ReturnTicketDto>> MapToReturnTicketDtoExpression = t => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        ReporterEmail = t.ReporterEmail,
        Priority = t.Priority,
        Status = t.Status,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt,
        Comments = t.Comments.Select(c => new ReturnCommentDto
        {
            Id = c.Id,
            TicketId = c.TicketId,
            Author = c.Author,
            Text = c.Text,
            CreatedAt = c.CreatedAt
        }).ToList()
    };

    private static readonly Func<Ticket, ReturnTicketDto> MapToReturnTicketDto = MapToReturnTicketDtoExpression.Compile();

    private async Task<ReturnTicketDto> CreateTicketInDatabase()
    {
        var utcNow = _timeProvider.GetUtcNow();

        var ticket = new Ticket
        {
            Id = Guid.CreateVersion7(),
            Title = "Test Ticket",
            Description = "This is a test ticket.",
            ReporterEmail = "example@example.com",
            Priority = TicketPriority.Medium,
            Status = TicketStatus.Open,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        await using var context = _fixture.CreateContext();
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return MapToReturnTicketDto(ticket);
    }

    private async Task<ReturnTicketDto?> GetTicketFromDatabase(Guid ticketId)
    {
        await using var assertionContext = _fixture.CreateContext();
        return await assertionContext.Tickets
            .AsNoTracking()
            .Where(t => t.Id == ticketId)
            .Select(MapToReturnTicketDtoExpression)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
    }
    #endregion

    #region CreateCommentAsync Tests
    [Fact]
    public async Task CreateCommentAsync_ShouldReturnComment_WhenCommentIsCreated()
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto = CreateValidCommentDto();

        // Act
        ReturnCommentDto? createdComment = await CreateCommentAsync(ticket.Id, createCommentDto);

        ReturnTicketDto? retrievedTicket = await GetTicketFromDatabase(ticket.Id);

        // Assert
        createdComment.Should().NotBeNull();
        createdComment.Author.Should().Be(createCommentDto.Author);
        createdComment.Text.Should().Be(createCommentDto.Text);

        retrievedTicket.Should().NotBeNull();
        retrievedTicket.Comments.Should().ContainSingle();
        retrievedTicket.Comments.Should().ContainEquivalentOf(createdComment);
    }

    [Fact]
    public async Task CreateCommentAsync_ShouldReturnNull_WhenTicketDoesNotExist()
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        CreateCommentDto createCommentDto = CreateValidCommentDto();

        // Act
        ReturnCommentDto? createdComment = await CreateCommentAsync(nonExistentTicketId, createCommentDto);

        // Assert
        createdComment.Should().BeNull();
    }
    #endregion

    #region GetCommentsAsync Tests
    [Fact]
    public async Task GetCommentsAsync_ShouldReturnComments_WhenQueryIsDefaultAndTicketExists()
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        CreateCommentDto createCommentDto1 = CreateValidCommentDto();
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        CreateCommentDto createCommentDto2 = CreateValidCommentDto();

        ReturnCommentDto? createdComment1 = await CreateCommentAsync(ticket.Id, createCommentDto1);
        ReturnCommentDto? createdComment2 = await CreateCommentAsync(ticket.Id, createCommentDto2);

        // Act
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(ticket.Id, new CommentQuery());

        // Assert
        comments.Should().NotBeNull();
        comments.TotalCount.Should().Be(2);
        comments.Items.Count.Should().Be(2);
        comments.Items.Should().ContainEquivalentOf(createdComment1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);
    }

    [Fact]
    public async Task GetCommentsAsync_ShouldReturnComments_WhenQueryIsAppliedAndTicketExists() 
    {
        // Arrange
        ReturnTicketDto ticket = await CreateTicketInDatabase();

        CreateCommentDto createCommentDto1 = CreateValidCommentDto();
        CreateCommentDto createCommentDto2 = CreateValidCommentDto();

        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        _ = await CreateCommentAsync(ticket.Id, createCommentDto1);
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        ReturnCommentDto? createdComment2 = await CreateCommentAsync(ticket.Id, createCommentDto2);

        // Act
        var query = new CommentQuery
        {
            Page = 2,
            PageSize = 1
        };
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(ticket.Id, query);

        // Assert
        comments.Should().NotBeNull();
        comments.TotalCount.Should().Be(2);
        comments.Page.Should().Be(2);
        comments.PageSize.Should().Be(1);
        comments.Items.Count.Should().Be(1);
        comments.Items.Should().ContainEquivalentOf(createdComment2);
    }

    [Fact]
    public async Task GetCommentsAsync_ShouldReturnNull_WhenTicketDoesNotExist() 
    {
        // Arrange
        Guid nonExistentTicketId = Guid.NewGuid();

        // Act
        Paginator<ReturnCommentDto>? comments = await GetCommentsAsync(nonExistentTicketId, new CommentQuery());

        // Assert
        comments.Should().BeNull();
    }
    #endregion
}