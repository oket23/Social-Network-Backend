using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Users;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class FollowRepository : IFollowRepository
{
    private readonly AppDbContext _context;

    public FollowRepository(AppDbContext context)
    {
        _context = context;
    }

    private IQueryable<Follow> Follows => _context.Set<Follow>().AsNoTracking();

    // ON CONFLICT DO NOTHING — як у вподобайок: одночасні натискання не дадуть 500, а вже прийнята
    // підписка не перетвориться назад на запит. Значення в $"..." EF передає як параметри.
    public Task Add(Guid followerId, Guid followeeId, FollowStatus status, CancellationToken ct = default) =>
        _context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO follows (follower_id, followee_id, status, created_at)
             VALUES ({followerId}, {followeeId}, {(int)status}, {DateTime.UtcNow})
             ON CONFLICT (follower_id, followee_id) DO NOTHING
             """, ct);

    public Task Remove(Guid followerId, Guid followeeId, CancellationToken ct = default) =>
        _context.Set<Follow>()
            .IgnoreQueryFilters()
            .Where(f => f.FollowerId == followerId && f.FolloweeId == followeeId)
            .ExecuteDeleteAsync(ct);

    public async Task<FollowStatus?> GetStatus(Guid followerId, Guid followeeId, CancellationToken ct = default) =>
        await Follows
            .Where(f => f.FollowerId == followerId && f.FolloweeId == followeeId)
            .Select(f => (FollowStatus?)f.Status)
            .FirstOrDefaultAsync(ct);

    public async Task<bool> AcceptRequest(Guid followerId, Guid followeeId, CancellationToken ct = default) =>
        await _context.Set<Follow>()
            .Where(f => f.FollowerId == followerId && f.FolloweeId == followeeId && f.Status == FollowStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.Status, FollowStatus.Accepted), ct) > 0;

    public async Task<bool> DeclineRequest(Guid followerId, Guid followeeId, CancellationToken ct = default) =>
        await _context.Set<Follow>()
            .Where(f => f.FollowerId == followerId && f.FolloweeId == followeeId && f.Status == FollowStatus.Pending)
            .ExecuteDeleteAsync(ct) > 0;

    public Task AcceptAllRequests(Guid followeeId, CancellationToken ct = default) =>
        _context.Set<Follow>()
            .IgnoreQueryFilters()
            .Where(f => f.FolloweeId == followeeId && f.Status == FollowStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.Status, FollowStatus.Accepted), ct);

    public async Task<(int Followers, int Following)> GetCounts(Guid userId, CancellationToken ct = default)
    {
        var accepted = Follows.Where(f => f.Status == FollowStatus.Accepted);
        var followers = await accepted.CountAsync(f => f.FolloweeId == userId, ct);
        var following = await accepted.CountAsync(f => f.FollowerId == userId, ct);
        return (followers, following);
    }

    public async Task<List<(User User, DateTime FollowedAt)>> GetFollowers(
        Guid followeeId, FollowStatus status, (DateTime Time, Guid Id)? before, int take, CancellationToken ct = default)
    {
        var rows = Follows.Where(f => f.FolloweeId == followeeId && f.Status == status);
        if (before is { } cursor)
        {
            rows = rows.Where(f => f.CreatedAt < cursor.Time || (f.CreatedAt == cursor.Time && f.FollowerId < cursor.Id));
        }

        var page = await rows
            .OrderByDescending(f => f.CreatedAt)
            .ThenByDescending(f => f.FollowerId)
            .Take(take)
            .Select(f => new { f.Follower, f.CreatedAt })
            .ToListAsync(ct);

        return page.Select(r => (r.Follower, r.CreatedAt)).ToList();
    }

    public async Task<List<(User User, DateTime FollowedAt)>> GetFollowing(
        Guid followerId, (DateTime Time, Guid Id)? before, int take, CancellationToken ct = default)
    {
        var rows = Follows.Where(f => f.FollowerId == followerId && f.Status == FollowStatus.Accepted);
        if (before is { } cursor)
        {
            rows = rows.Where(f => f.CreatedAt < cursor.Time || (f.CreatedAt == cursor.Time && f.FolloweeId < cursor.Id));
        }

        var page = await rows
            .OrderByDescending(f => f.CreatedAt)
            .ThenByDescending(f => f.FolloweeId)
            .Take(take)
            .Select(f => new { f.Followee, f.CreatedAt })
            .ToListAsync(ct);

        return page.Select(r => (r.Followee, r.CreatedAt)).ToList();
    }
}
