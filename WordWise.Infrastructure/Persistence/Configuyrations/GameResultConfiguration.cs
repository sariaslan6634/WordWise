using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Configurations;

namespace WordWise.Infrastructure.Persistence.Configuyrations
{
    public class GameResultConfiguration : IEntityTypeConfiguration<GameResult>
    {
        public void Configure(EntityTypeBuilder<GameResult> builder)
        {
            BaseEntityConfiguration.Configure(builder);
            builder.ToTable("GameResults");

            builder.Property(x => x.DayKey).IsRequired().HasMaxLength(10);
            builder.Property(x => x.Label).IsRequired().HasMaxLength(200);

            builder.HasIndex(x => new { x.UserId, x.DayKey, x.Game });
            builder.HasIndex(x => new { x.DayKey, x.Game });
        }
    }

    public class ParollaGameConfiguration : IEntityTypeConfiguration<ParollaGame>
    {
        public void Configure(EntityTypeBuilder<ParollaGame> builder)
        {
            BaseEntityConfiguration.Configure(builder);
            builder.ToTable("ParollaGames");

            builder.Property(x => x.DayKey).IsRequired().HasMaxLength(10);
            builder.Property(x => x.StateJson).IsRequired();

            builder.HasIndex(x => new { x.UserId, x.DayKey }).IsUnique();
        }
    }

    public class WordleGameConfiguration : IEntityTypeConfiguration<WordleGame>
    {
        public void Configure(EntityTypeBuilder<WordleGame> builder)
        {
            BaseEntityConfiguration.Configure(builder);
            builder.ToTable("WordleGames");

            builder.Property(x => x.DayKey).IsRequired().HasMaxLength(10);
            builder.Property(x => x.Answer).IsRequired().HasMaxLength(5);
            builder.Property(x => x.GuessesJson).IsRequired();

            builder.HasIndex(x => new { x.UserId, x.DayKey }).IsUnique();
        }
    }
}
