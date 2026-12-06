using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Infrastructure.Persistence.Configurations.Users;

public class FollowConfiguration : IEntityTypeConfiguration<Follow>
{
    public void Configure(EntityTypeBuilder<Follow> builder)
    {
        builder.ToTable("follows");

        // Складений ключ: одна підписка на пару людей. Він же — індекс для «на кого я підписаний».
        builder.HasKey(f => new { f.FollowerId, f.FolloweeId });

        builder.HasOne(f => f.Follower)
            .WithMany()
            .HasForeignKey(f => f.FollowerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(f => f.Followee)
            .WithMany()
            .HasForeignKey(f => f.FolloweeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Для «хто підписаний на мене» і лічильника підписників.
        builder.HasIndex(f => new { f.FolloweeId, f.Status });

        // На себе підписатися не можна — правило й у БД, не лише в коді.
        builder.ToTable(t => t.HasCheckConstraint("ck_follows_not_self", "follower_id <> followee_id"));

        // Узгоджено з фільтром на User: підписки видалених користувачів не видно й не рахуються.
        builder.HasQueryFilter(f => f.Follower.DeletedAt == null && f.Followee.DeletedAt == null);
    }
}
