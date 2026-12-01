using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Users;
using SocialNetwork.Domain.Users;
using SocialNetwork.Infrastructure.Persistence.Repositories.Base;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class UserRepository : RepositoryBase<User>, IUserRepository
{
    private readonly ILookupNormalizer _normalizer;

    public UserRepository(AppDbContext context, ILookupNormalizer normalizer) : base(context)
    {
        _normalizer = normalizer;
    }

    public Task<bool> IsUsernameTaken(string username, Guid exceptUserId, CancellationToken ct = default)
    {
        // Порівнюємо нормалізовані (UPPERCASE) значення — так само, як це робить Identity.
        var normalized = _normalizer.NormalizeName(username);
        return Query.AnyAsync(u => u.Id != exceptUserId && u.NormalizedUserName == normalized, ct);
    }

    public Task<User?> FindByPhoneNumber(string phoneNumber, CancellationToken ct = default) =>
        Query.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, ct);

    public Task<User?> FindByUsername(string username, CancellationToken ct = default)
    {
        var normalized = _normalizer.NormalizeName(username);
        return Query.FirstOrDefaultAsync(u => u.NormalizedUserName == normalized, ct);
    }

    public Task<List<User>> SearchByUsername(string prefix, int take, CancellationToken ct = default)
    {
        var normalized = _normalizer.NormalizeName(prefix);

        // StartsWith EF перетворює на LIKE 'prefix%' і сам екранує '_' та '%' (у LIKE вони означають "будь-що").
        return Query
            .Where(u => u.NormalizedUserName!.StartsWith(normalized))
            .OrderByDescending(u => u.NormalizedUserName == normalized)
            .ThenBy(u => u.NormalizedUserName)
            .Take(take)
            .ToListAsync(ct);
    }
}
