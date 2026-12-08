using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shipyard.Api.Domain;

namespace Shipyard.Api.Infrastructure.Persistence.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("activities");
        builder.Property(a => a.SubjectType).HasMaxLength(20).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(255).IsRequired();
        builder.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(a => new { a.SubjectType, a.SubjectId });
    }
}

public sealed class InboxItemConfiguration : IEntityTypeConfiguration<InboxItem>
{
    public void Configure(EntityTypeBuilder<InboxItem> builder)
    {
        builder.ToTable("inbox_items");
        builder.Property(i => i.Title).HasMaxLength(255).IsRequired();
        builder.Property(i => i.Url).HasMaxLength(2048);
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(i => new { i.UserId, i.ReadAt });
    }
}

public sealed class FeatureValueConfiguration : IEntityTypeConfiguration<FeatureValue>
{
    public void Configure(EntityTypeBuilder<FeatureValue> builder)
    {
        builder.ToTable("features");
        builder.HasKey(f => new { f.Name, f.Scope });
        builder.Property(f => f.Name).HasMaxLength(100);
        builder.Property(f => f.Scope).HasMaxLength(100);
    }
}

public sealed class TaskReviewConfiguration : IEntityTypeConfiguration<TaskReview>
{
    public void Configure(EntityTypeBuilder<TaskReview> builder)
    {
        builder.ToTable("task_reviews");
        builder.Property(r => r.Status).HasConversion<SnakeCaseEnumConverter<ReviewStatus>>().HasMaxLength(30);
        builder.Property(r => r.ChecksToken).HasMaxLength(64);
        builder.Property(r => r.FinishReason).HasMaxLength(255);
        builder.HasIndex(r => r.ChecksToken).IsUnique();
        builder.HasIndex(r => new { r.TaskId, r.Status });
        builder.HasOne<TaskItem>().WithMany().HasForeignKey(r => r.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Approvals).WithOne().HasForeignKey(a => a.ReviewId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(r => r.IsOpen);
    }
}

public sealed class TaskReviewApprovalConfiguration : IEntityTypeConfiguration<TaskReviewApproval>
{
    public void Configure(EntityTypeBuilder<TaskReviewApproval> builder)
    {
        builder.ToTable("task_review_approvals");
        builder.HasIndex(a => new { a.ReviewId, a.ReviewerId }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.ReviewerId).OnDelete(DeleteBehavior.Cascade);
    }
}
