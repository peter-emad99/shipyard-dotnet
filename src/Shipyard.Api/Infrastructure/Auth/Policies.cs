using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>Named policies used with <c>.RequireAuthorization(Policies.X)</c> (Laravel: route middleware / Gate::define).</summary>
public static class Policies
{
    /// <summary>Cookie session only (the SPA).</summary>
    public const string Session = "session";

    /// <summary>Signed in and email verified (Laravel: the "verified" middleware).</summary>
    public const string Verified = "verified";

    public const string Admin = "admin";

    /// <summary>Session cookie or personal API token (the public /api routes).</summary>
    public const string ApiAccess = "api";
}

public sealed class VerifiedEmailRequirement : IAuthorizationRequirement;

public sealed class AdminRequirement : IAuthorizationRequirement;

// Resource operations (Laravel: policy methods like view, update, delete).
public static class ProjectOperations
{
    public static readonly OperationAuthorizationRequirement View = new() { Name = "project.view" };
    public static readonly OperationAuthorizationRequirement Update = new() { Name = "project.update" };
    public static readonly OperationAuthorizationRequirement Manage = new() { Name = "project.manage" };
}

public static class TaskOperations
{
    public static readonly OperationAuthorizationRequirement View = new() { Name = "task.view" };
    public static readonly OperationAuthorizationRequirement Update = new() { Name = "task.update" };
    public static readonly OperationAuthorizationRequirement Delete = new() { Name = "task.delete" };
    public static readonly OperationAuthorizationRequirement Review = new() { Name = "task.review" };
}

public static class CommentOperations
{
    public static readonly OperationAuthorizationRequirement Delete = new() { Name = "comment.delete" };
}

/// <summary>
/// Fails with this reason when the resource should look like it doesn't exist (the reference's DenyAsNotFound),
/// so <see cref="Gate"/> answers 404 instead of 403.
/// </summary>
public sealed class NotFoundReason(IAuthorizationHandler handler) : AuthorizationFailureReason(handler, "not_found");

/// <summary>Looks up the user and their project role once per check.</summary>
public sealed class Membership(AppDbContext db, UserManager<User> users)
{
    public async Task<User?> UserAsync(System.Security.Claims.ClaimsPrincipal principal)
    {
        var id = users.GetUserId(principal);
        return long.TryParse(id, out var userId) ? await db.Users.FindAsync(userId) : null;
    }

    public Task<ProjectRole?> RoleAsync(long projectId, long userId) =>
        db.ProjectMembers.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.UserId == userId)
            .Select(m => (ProjectRole?)m.Role)
            .FirstOrDefaultAsync();

    public Task<long> OwnerIdAsync(long projectId) =>
        db.Projects.AsNoTracking().Where(p => p.Id == projectId).Select(p => p.OwnerId).FirstAsync();
}

public sealed class VerifiedEmailHandler(Membership membership) : AuthorizationHandler<VerifiedEmailRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, VerifiedEmailRequirement requirement)
    {
        var user = await membership.UserAsync(context.User);
        if (user?.EmailVerifiedAt is not null)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail(new AuthorizationFailureReason(this, "Your email address is not verified."));
        }
    }
}

public sealed class AdminHandler(Membership membership) : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        var user = await membership.UserAsync(context.User);
        if (user?.IsAdmin == true)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail(new NotFoundReason(this));
        }
    }
}

/// <summary>The project policy (reference: models.ViewProject / UpdateProject / ManageProject).</summary>
public sealed class ProjectAuthorizationHandler(Membership membership)
    : AuthorizationHandler<OperationAuthorizationRequirement, Project>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Project project)
    {
        var user = await membership.UserAsync(context.User);
        if (user is null)
        {
            return;
        }

        if (user.IsAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        if (requirement == ProjectOperations.Manage)
        {
            if (project.OwnerId == user.Id)
            {
                context.Succeed(requirement);
            }
            else
            {
                context.Fail(new AuthorizationFailureReason(this, "Only the project owner can do that."));
            }

            return;
        }

        var role = await membership.RoleAsync(project.Id, user.Id);
        if (role is null)
        {
            context.Fail(new NotFoundReason(this));
            return;
        }

        if (requirement == ProjectOperations.View)
        {
            context.Succeed(requirement);
        }
        else if (requirement == ProjectOperations.Update)
        {
            if (role == ProjectRole.Viewer)
            {
                context.Fail(new AuthorizationFailureReason(this, "Viewers can't change this project."));
            }
            else
            {
                context.Succeed(requirement);
            }
        }
    }
}

/// <summary>The task policy (reference: models.ViewTask / UpdateTask / DeleteTask / ReviewTask).</summary>
public sealed class TaskAuthorizationHandler(Membership membership)
    : AuthorizationHandler<OperationAuthorizationRequirement, TaskItem>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, TaskItem task)
    {
        var user = await membership.UserAsync(context.User);
        if (user is null)
        {
            return;
        }

        if (user.IsAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        if (requirement == TaskOperations.Delete)
        {
            if (task.CreatorId == user.Id || await membership.OwnerIdAsync(task.ProjectId) == user.Id)
            {
                context.Succeed(requirement);
            }
            else
            {
                context.Fail(new AuthorizationFailureReason(this, "Only the task creator or project owner can delete this task."));
            }

            return;
        }

        var role = await membership.RoleAsync(task.ProjectId, user.Id);
        if (role is null)
        {
            context.Fail(new NotFoundReason(this));
            return;
        }

        if (requirement == TaskOperations.View)
        {
            context.Succeed(requirement);
        }
        else if (requirement == TaskOperations.Update)
        {
            if (role != ProjectRole.Viewer || task.AssigneeId == user.Id)
            {
                context.Succeed(requirement);
            }
            else
            {
                context.Fail(new AuthorizationFailureReason(this, "Viewers can only update tasks assigned to them."));
            }
        }
        else if (requirement == TaskOperations.Review)
        {
            if (role == ProjectRole.Owner || (role == ProjectRole.Editor && task.AssigneeId != user.Id))
            {
                context.Succeed(requirement);
            }
            else
            {
                context.Fail(new AuthorizationFailureReason(this, "Only an uninvolved editor or the project owner can review this task."));
            }
        }
    }
}

public sealed class CommentAuthorizationHandler(Membership membership)
    : AuthorizationHandler<OperationAuthorizationRequirement, Comment>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Comment comment)
    {
        var user = await membership.UserAsync(context.User);
        if (user is null || requirement != CommentOperations.Delete)
        {
            return;
        }

        if (user.IsAdmin || user.Id == comment.UserId)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail(new AuthorizationFailureReason(this, "You can only delete your own comments."));
        }
    }
}

/// <summary>
/// Imperative checks inside handlers (Laravel: <c>Gate::authorize</c> / <c>$user-&gt;can()</c>).
/// Throws 404 or 403 ProblemDetails via the exception handler.
/// </summary>
public sealed class Gate(IAuthorizationService authorization, IHttpContextAccessor accessor)
{
    public async Task AuthorizeAsync(object resource, IAuthorizationRequirement requirement)
    {
        var result = await authorization.AuthorizeAsync(Principal, resource, requirement);
        if (result.Succeeded)
        {
            return;
        }

        var reasons = result.Failure?.FailureReasons ?? [];
        if (reasons.Any(r => r is NotFoundReason))
        {
            throw new NotFoundException();
        }

        var message = reasons.Select(r => r.Message).FirstOrDefault(m => !string.IsNullOrEmpty(m));
        throw new ForbiddenException(message ?? "This action is unauthorized.");
    }

    public async Task<bool> CanAsync(object resource, IAuthorizationRequirement requirement) =>
        (await authorization.AuthorizeAsync(Principal, resource, requirement)).Succeeded;

    private System.Security.Claims.ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? new System.Security.Claims.ClaimsPrincipal();
}
