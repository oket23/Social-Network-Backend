using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Infrastructure.Persistence.Configurations.Posts;

public class PostLikeConfiguration : IEntityTypeConfiguration<PostLike>
{
    public void Configure(EntityTypeBuilder<PostLike> builder)
    {
        builder.ToTable("post_likes");

        // Складений ключ: одна вподобайка користувача на допис. Він же — індекс для підрахунку за post_id.
        builder.HasKey(l => new { l.PostId, l.UserId });

        builder.HasOne(l => l.Post)
            .WithMany()
            .HasForeignKey(l => l.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.User)
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Узгоджено з фільтрами на Post і User: вподобайки видалених користувачів не рахуються.
        builder.HasQueryFilter(l =>
            l.Post.DeletedAt == null && l.Post.Author.DeletedAt == null && l.User.DeletedAt == null);
    }
}
