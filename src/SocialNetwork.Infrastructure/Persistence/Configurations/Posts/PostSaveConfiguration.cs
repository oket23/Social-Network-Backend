using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Infrastructure.Persistence.Configurations.Posts;

public class PostSaveConfiguration : IEntityTypeConfiguration<PostSave>
{
    public void Configure(EntityTypeBuilder<PostSave> builder)
    {
        builder.ToTable("post_saves");

        // Складений ключ: один запис користувача на допис. Він же — індекс для списку "збережене".
        builder.HasKey(s => new { s.PostId, s.UserId });

        builder.HasIndex(s => new { s.UserId, s.CreatedAt }).IsDescending(false, true);

        builder.HasOne(s => s.Post)
            .WithMany()
            .HasForeignKey(s => s.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Узгоджено з фільтрами на Post і User: збереження видалених дописів/користувачів не показуються.
        builder.HasQueryFilter(s =>
            s.Post.DeletedAt == null && s.Post.Author.DeletedAt == null && s.User.DeletedAt == null);
    }
}
