using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecureChat.Common.Models;

namespace SecureChat.Database.Configurations;

public class ChatsConfiguration : IEntityTypeConfiguration<Chats>
{
    public void Configure(EntityTypeBuilder<Chats> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.Algorithm)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.Padding)
            .HasMaxLength(50);

        builder.Property(x => x.ModeCipher)
            .HasMaxLength(50);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.State)
            .IsRequired()
            .HasConversion<string>(); 

        builder.HasOne(c => c.Creator)
            .WithMany(u => u.CreatedChats)
            .HasForeignKey(c => c.CreatorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Participant)
            .WithMany(u => u.ParticipatingChats)
            .HasForeignKey(c => c.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}