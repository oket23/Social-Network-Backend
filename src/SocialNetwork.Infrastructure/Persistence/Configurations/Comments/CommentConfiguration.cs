using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialNetwork.Domain.Comments;

namespace SocialNetwork.Infrastructure.Persistence.Configurations.Comments;

public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Text).HasMaxLength(2200).IsRequired();

        builder.HasOne(c => c.Post)
            .WithMany()
            .HasForeignKey(c => c.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Author)
            .WithMany()
            .HasForeignKey(c => c.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);

        // Коментарі допису сортують за датою (новіші зверху) — індекс під цей запит.
        builder.HasIndex(c => new { c.PostId, c.CreatedAt }).IsDescending(false, true);

        // Узгоджено з фільтром на Post: коментарі видаленого допису (чи видаленого автора допису) не видно.
        builder.HasQueryFilter(c =>
            c.Post.DeletedAt == null && c.Post.Author.DeletedAt == null && c.Author.DeletedAt == null);
    }
}
