using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WordWise.Domain.Entities;
using WordWise.Infrastructure.Persistence.Configurations;

namespace WordWise.Infrastructure.Persistence.Configuyrations
{
    public class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
    {
        public void Configure(EntityTypeBuilder<UserNotification> builder)
        {
            BaseEntityConfiguration.Configure(builder);
            builder.ToTable("UserNotifications");

            builder.Property(x => x.Type).IsRequired().HasMaxLength(40);
            builder.Property(x => x.Title).IsRequired().HasMaxLength(120);
            builder.Property(x => x.Message).IsRequired().HasMaxLength(500);

            builder.HasIndex(x => new { x.UserId, x.IsRead });
        }
    }
}
