using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shipyard.Api.Domain;

namespace Shipyard.Api.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.Property(u => u.Name).HasMaxLength(120).IsRequired();
        builder.Property(u => u.AvatarPath).HasMaxLength(255);
        builder.Property(u => u.ApiTokenHash).HasMaxLength(64);
        builder.HasIndex(u => u.ApiTokenHash).IsUnique();

        // A jsonb column, like the reference's preferences JSON default.
        builder.OwnsOne(u => u.Preferences, p =>
        {
            p.ToJson("preferences");
            p.Property(x => x.Theme).HasJsonPropertyName("theme");
            p.Property(x => x.Digest).HasJsonPropertyName("digest");
            p.Property(x => x.LearningMode).HasJsonPropertyName("learning_mode");
        });

        builder.Ignore(u => u.AvatarUrl);
        builder.Ignore(u => u.IsVerified);
    }
}

public sealed class UserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<long>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<long>> builder) => builder.ToTable("user_claims");
}

public sealed class UserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<long>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<long>> builder) => builder.ToTable("user_logins");
}

public sealed class UserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<long>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<long>> builder) => builder.ToTable("user_tokens");
}
