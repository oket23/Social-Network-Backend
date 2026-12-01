using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Application.Users;

public interface IUserRepository : IRepository<User>
{
    Task<bool> IsUsernameTaken(string username, Guid exceptUserId, CancellationToken ct = default);

    Task<User?> FindByPhoneNumber(string phoneNumber, CancellationToken ct = default);

    /// <summary>Для показу (без трекінгу), без урахування регістру.</summary>
    Task<User?> FindByUsername(string username, CancellationToken ct = default);

    /// <summary>Нік починається з prefix (без урахування регістру). Спершу точний збіг, далі за алфавітом.</summary>
    Task<List<User>> SearchByUsername(string prefix, int take, CancellationToken ct = default);
}
