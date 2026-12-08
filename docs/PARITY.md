# Shipyard — feature parity checklist

Reference app: `laravel-go` (Laravel for Go + Inertia v3 + React).
Port: ASP.NET Core 10 Minimal APIs (vertical slices) + Angular (standalone, signals, zoneless).

Legend: `[x]` done and covered by a test or verified by running the app, `[ ]` not done yet,
`[~]` done with a deliberate difference (see the note on that line).

## Out of scope (Go-specific learning content)

The reference app ships a Go course and learning tools. They teach Go and Laravel-for-Go internals, so
they are **not** ported:

- `/learn`, `/learn/inertia`, `/learn/source` (`handlers/learnsource`), `/language`, `/language/{lesson}`
  (`handlers/golessons`), `/tours`, `/compare`, `/help`, `/docs` redirect
- `resources/js/learn/**`, the Learning Mode toggle, `Explain` badges and the code drawer
- the `learning_mode` preference is kept as a stored preference only, so the API shape matches
- The `inspire` command and its hourly schedule entry are replaced by a .NET flavoured `inspire` command (kept, it's trivial)

## Architecture mapping

| Reference (Laravel for Go)          | Shipyard .NET                                                                 |
|-------------------------------------|-------------------------------------------------------------------------------|
| `routes/web.go` + Inertia pages     | `/api/*` JSON endpoints (`MapGroup` per feature) + Angular routes             |
| `routes/api.go` (bearer token)      | same paths `/api/version`, `/api/me`, `/api/tasks`, `/api/tasks/{id}/completion`, bearer **or** cookie |
| `routes/channels.go` (Reverb)       | SignalR hub `/hubs/realtime` with authorized groups                           |
| Session auth                        | ASP.NET Core Identity cookie + antiforgery (`XSRF-TOKEN` cookie / `X-XSRF-TOKEN` header) |
| Policies (`auth.Ability`)           | Resource-based `IAuthorizationHandler`s + operation requirements              |
| Model events + listeners            | EF Core `SaveChangesInterceptor` → in-process domain events → handlers         |
| Queue jobs, chains, schedule        | Hangfire (PostgreSQL storage), continuations, recurring jobs                  |
| Durable workflows                   | DB-backed state machine (`task_reviews`) + delayed Hangfire jobs              |
| Pennant-style features              | Microsoft.FeatureManagement + DB-backed contextual feature filter             |
| Cache (`cache.Remember/Flexible`)   | HybridCache (memory L1 + Redis L2)                                            |
| Storage disks                       | `IFileStorage` over S3 API (MinIO locally)                                    |
| Mail + templates                    | MailKit + Razor components rendered with `HtmlRenderer`, Mailpit locally      |
| Console commands                    | CLI mode of the API project (`dotnet run --project src/Shipyard.Api -- users:promote`) via System.CommandLine |
| Seeders + factories                 | EF `UseSeeding`/`UseAsyncSeeding` + Bogus                                     |
| Feature tests                       | xUnit v3 + `WebApplicationFactory` + Testcontainers Postgres + Respawn + Shouldly |

## Auth & account

- [x] Register (`POST /register`, throttle 10/min) — name ≤120, unique lowercase email, password min 8 with letters+numbers, confirmed, terms accepted; logs in, sends verification email, redirects to dashboard
- [x] Login (`POST /login`) — lowercase email, remember me, 5 failed attempts per email+IP per minute → error on `email` field with seconds
- [x] Logout (`POST /logout`)
- [x] Forgot password (`POST /forgot-password`, throttle 3/min) — always shows the same status message
- [x] Reset password page (`GET /reset-password/{token}?email=`) shows whether the token is valid
- [x] Reset password (`POST /reset-password`) — logs in and goes to dashboard
- [x] Email verification notice page (`GET /verify-email`), resend (`POST /verify-email`, 6/min), verify link (`GET /verify-email/{id}/{hash}`, 6/min) with invalid/expired message
- [x] `verified` middleware: workspace routes require a verified email
- [ ] Profile page (`GET /profile`) — summary, has_api_token, must_verify, preferences
- [ ] Update profile (`POST /profile`) — name, email (unique ignoring self; change clears verification and re-sends link), avatar image ≤2 MB stored on public disk, old avatar deleted
- [x] Delete account (`DELETE /profile`) — requires current password, logs out
- [x] Change password (`PUT /password`) — current password, new password rules, confirmed
- [x] Log out other sessions (`DELETE /other-sessions`) — requires current password
- [x] Preferences (`PATCH /preferences`) — partial: theme in system/light/dark, digest, learning_mode
- [x] Personal API token: issue (`POST /api-token`, 5/min; shows plain `shp_…` token once), revoke (`DELETE /api-token`); stored as SHA-256 hex (64 chars)
- [x] Guest-only pages redirect authenticated users; auth pages redirect guests to login

## Shared page data (Inertia shared props → `/api/session`)

- [x] `name`, `auth.user` (summary), `auth.is_admin`, `auth.verified`, `auth.preferences`
- [ ] `features` (maintenance_banner global; kanban_board + dashboard_insights per user), refreshed on every page load
- [ ] `unread` inbox count, live over the user channel
- [x] `project_colors` (validation list)
- [~] `recent_projects` (last 4 visited) — kept per user in browser storage instead of the server session (SPA)
- [x] Theme applied from preferences (system/light/dark)

## Projects

- [ ] Index (`GET /projects`) — member projects (admin sees all), owner + latest task + counts (tasks, open, members), search by name, archived toggle, ordered by updated_at desc
- [ ] Create (`POST /projects`) — name ≤120, description ≤1000, color in list (default indigo); slug `name-xxxxxx`; owner attached as `owner`; activity "created project X"; dashboard stats cache cleared
- [ ] Show (`GET /projects/{slug}`) — role (admin → owner), can.update (not archived), can.manage, filters (status, priority, search), project, members, tasks (ordered completed_at, due_on, id desc; counts of comments/attachments/checklist), stats (cached 10 min), activity (20)
- [ ] Board view (`GET /projects/{slug}/board`) — gated by `kanban_board` feature; when off, back with "The Kanban board feature is currently turned off for your account."
- [ ] Edit page (`GET /projects/{slug}/edit`) — `has_secret`
- [ ] Update (`PUT/PATCH /projects/{slug}`) — name, description, color required, webhook_url (URL, https only), webhook_secret (16–255, encrypted at rest, only replaced when given), wait_for_checks; 423 when archived
- [ ] Delete (`DELETE /projects/{slug}`) — owner/admin only
- [ ] Archive / restore (`POST|DELETE /projects/{slug}/archive`) — owner/admin
- [ ] Members JSON (`GET /projects/{slug}/members`) — summary + role + open task count
- [ ] Invite member (`POST /projects/{slug}/members`) — email must exist, not already a member, role editor/viewer; activity; inbox notice "You joined X"; ProjectChanged broadcast
- [ ] Remove member (`DELETE /projects/{slug}/members/{user}`) — owner can't be removed
- [ ] Streamed JSON task export (`GET /projects/{slug}/tasks`) — `{ "tasks": [...] }` as attachment `{slug}.json`
- [ ] CSV export (`POST /projects/{slug}/export`, 2/min) — queued chain write → email, failure handler; progress in cache
- [ ] Export progress stream (`GET /projects/{slug}/export`) — Server-Sent Events `progress` until done/failed
- [ ] Archived project mutations return **423 Locked** with a message (create task, update task, checklist, attachments, duplicate, project update)

## Tasks

- [ ] My tasks (`GET /tasks`) — scope assigned (default) / created / all, status, priority, full-text `q`, paginated 12, member projects only (admin all); `projects` list = active projects where user is not a viewer
- [ ] Create in project (`POST /projects/{slug}/tasks`) — title ≤160, body ≤10000, status, priority, due_on today or later, assignee must exist and be a project member; viewers 403
- [ ] Show (`GET /tasks/{id}`) — project, members, me, can (update/delete/review), review_pending, checks_pending, checklist, task with relations, comments window (10, `before` cursor for older), comments_total, likes summary, activity (20)
- [ ] Update (`PUT/PATCH /tasks/{id}`) — partial ("sometimes") fields; assignee must be a member; transitions handled (assign → notify; enter review → start review; leave review → cancel; done ↔ completed_at)
- [ ] Delete (`DELETE /tasks/{id}`) — creator, project owner or admin
- [ ] Complete / reopen (`POST|DELETE /tasks/{id}/completion`)
- [ ] Duplicate (`POST /tasks/{id}/copies`) — "Copy of …" (≤160), status todo, checklist copied unchecked, redirect to copy
- [ ] Checklist replace (`PUT /tasks/{id}/checklist`) — ≤20 items, title required ≤120; broadcast TaskChanged "checklist"
- [ ] Review decision (`POST /tasks/{id}/review`) — approve / changes (note required for changes, ≤1000); "No active review…" when none
- [ ] Signed approval link (`GET /tasks/{id}/approvals/{reviewer}`) — only that reviewer, expires after 72 h
- [ ] Attachments upload (`POST /tasks/{id}/attachments`) — ≤10 MB, png/jpg/gif/webp/pdf/zip or UTF-8 txt/csv/md/log, EICAR virus signature rejected on `file`
- [ ] Attachment download (`GET /attachments/{id}`) and delete (`DELETE /attachments/{id}`, file removed in background)
- [ ] Comments: post (`POST /tasks/{id}/comments`, ≤2000, 10/min), delete own (admin any) (`DELETE /comments/{id}`)
- [ ] Likes: like/unlike idempotent with row lock + `likes_count` (`POST|DELETE /comments/{id}/like`)

## Authorization rules (policies)

- [ ] View project: admin, or member — otherwise **404** (hide existence)
- [ ] Update project: admin, or member who is not a viewer ("Viewers can't change this project.") — non-member 404
- [ ] Manage project (delete, archive, members): admin or owner ("Only the project owner can do that.")
- [ ] View task: admin or project member (404 otherwise)
- [ ] Update task: admin, owner/editor, or viewer when assigned to them ("Viewers can only update tasks assigned to them.")
- [ ] Delete task: admin, creator, or project owner
- [ ] Review task: admin, owner, or editor who is not the assignee
- [ ] Delete comment: admin or author ("You can only delete your own comments.")
- [ ] Admin area (`/admin/*`, `/hangfire`): non-admins get 404

## Dashboard

- [ ] Stats (cached, stale-while-revalidate 1 min / 10 min): active projects, my open tasks, overdue, done this week
- [ ] Due soon (6 open assigned tasks by due date)
- [ ] Activity feed (15) across member projects (deferred)
- [ ] Insights when `dashboard_insights` is on: tasks by status, 3 busiest projects (deferred; failure shows inline message)
- [ ] System pulse (5 s poll): server time in viewer's time zone (`X-Timezone`), queued + running jobs
- [ ] Tips (cached once for 24 h)

## Notifications (inbox)

- [ ] Inbox page (`GET /notifications`) — cursor paginated 15, infinite scroll
- [ ] Mark all read (`POST /notifications/read`) — broadcasts InboxUpdated
- [ ] Inbox channel: stores `inbox_items` row and pushes InboxUpdated to `users.{id}`
- [ ] TaskAssignedNotice — mail + inbox (queued, 3 tries, 10 s backoff; skipped when assigning yourself)
- [ ] DueSoonNotice — inbox always, mail only when `digest` preference is on
- [ ] ReviewRequestedNotice — mail (with approve link) + inbox
- [ ] InboxNotice — generic inbox-only (export ready/failed, joined project, review timed out)

## Mail

- [ ] Welcome, Getting started tips, Task assigned, Due soon, Review requested, Export ready (CSV attachment `{slug}-tasks.csv`)
- [ ] Verify email, reset password
- [ ] Mail previews (`GET /mail-preview/welcome`, `/mail-preview/due-soon`) — authenticated, development only

## Events, listeners & realtime

- [ ] User created → start onboarding (welcome mail now, tips after 48 h if no tasks created)
- [ ] Task created → activity, TaskChanged(created), refresh stats
- [ ] Task updated → activity (status/priority/assignee/due/title/body summary), TaskChanged(updated), refresh stats
- [ ] Task deleted → project activity, TaskDeleted, TaskChanged(deleted), refresh stats
- [ ] Project updated → activity (archived / restored / renamed / updated), ProjectChanged
- [ ] Comment created → CommentPosted, TaskChanged(commented), refresh stats
- [ ] Comment deleted → CommentDeleted, TaskChanged(uncommented), refresh stats
- [ ] TaskAssigned → queued notify assignee
- [ ] TaskCompleted → queued webhook delivery `task.completed`
- [ ] Slow job warning (> 5 s) and failed review log
- [ ] Broadcast "to others": the sender's socket is excluded (`X-Socket-ID` header)
- [ ] Channel `projects.{id}` (private, member or admin): TaskChanged, ProjectChanged, ProjectStatsRefreshed
- [ ] Channel `tasks.{id}` (private): TaskChanged, TaskDeleted, CommentPosted, CommentDeleted, CommentLikesChanged
- [ ] Channel `users.{id}` (private, self only): InboxUpdated
- [ ] Presence `projects.{id}.viewers`: who is viewing, plus "typing" whispers on task pages

## Jobs, queues & schedule

- [ ] RefreshProjectStats — debounced per project (5 s), writes cache, broadcasts ProjectStatsRefreshed
- [ ] DeliverWebhook — queue `webhooks`, 5 attempts with 10 s/1 m/5 m backoff, 5/s per project, HMAC-SHA256 `X-Shipyard-Signature: sha256=…`, `X-Shipyard-Event`, `X-Shipyard-Delivery`, User-Agent, timeout from config, permanent failure logged
- [ ] WriteExport (queue `exports`, 2 min timeout, no overlap per project) → EmailExport (3 tries) ; ExportFailed sets progress `failed` and sends inbox notice
- [ ] SendDueReminders (daily 08:00) → RemindAssignee per user (3 tries)
- [ ] Due reminder batch "finally" summary — Hangfire batches are a paid feature; the fan-out job logs the count instead
- [ ] SnapshotProjects (daily 23:55) — upsert per-project open/done counts
- [ ] `tasks:overdue --quiet` hourly, without overlapping
- [ ] `workflow:recover`, `workflow:prune`, `queue:prune-batches`, `cache:prune` — Hangfire handles retries/expiry itself; replaced by a daily `ReviewMaintenance` job that expires stale review rows
- [ ] Hangfire dashboard at `/hangfire` (admins only)

## Workflows

- [ ] OnboardUser — welcome mail, wait 48 h, send tips if user created no tasks
- [ ] ReviewTask — load reviewers (non-viewer members, excluding the assignee unless they own the project); optional external checks (webhook with callback URL, waits up to 1 h, failed checks → back to in progress + comment); notify reviewers with signed approve links; needs min(max(reviewers,1),2) distinct approvals; changes requested → in progress + comment; each approval adds a comment "Approved (n of m)."; times out after 72 h with inbox notice to the assignee; completes the task when approved
- [ ] Leaving review status cancels the pending review

## Reports

- [ ] Page (`GET /reports`) with deferred groups `charts` and `lists`
- [ ] Daily throughput (14 days zero-filled, running total — window function)
- [ ] Trend (30 days of snapshots)
- [ ] Workload (next 14 days due — recursive series)
- [ ] Leaderboard (completed in 30 days, `rank()` window, top 5)
- [ ] Needs attention (overdue + stale in-progress > 7 days, 8)
- [ ] Latest activity per project (8)

## Search

- [ ] Search (`GET /search?q=`) — full-text tasks (title weighted over body, 20, member projects) + projects by name (10, with counts)

## Admin

- [ ] Feature flags page (`GET /admin/features`) — values for me and for everyone
- [ ] Update flag (`PUT /admin/features`) — feature in list, scope me/everyone; maintenance_banner is global
- [ ] Users (`GET /admin/users`) — search name/email, counts of projects and assigned tasks, paginated 10

## Feature flags

- [ ] `kanban_board` — per user: admins on, others 50 % lottery (resolved once and stored)
- [ ] `dashboard_insights` — per user: on when email verified
- [ ] `maintenance_banner` — global, default off; shows banner in app layout

## Public API (bearer token)

- [ ] `GET /api/version`
- [ ] `GET /api/me` (401 without token)
- [ ] `GET /api/tasks?status=` — assigned tasks, paginated 25
- [ ] `POST /api/tasks/{id}/completion` — 201 `{id, completed_at}`
- [ ] 60 requests/min throttle

## Console commands

- [ ] `users:promote [email]` — interactive when no email (lists non-admins), confirm prompt
- [ ] `api-tokens:issue <email>` — prints token and a curl example
- [ ] `tasks:overdue [--days N] [--quiet]` — table, exit code 1 when any are overdue
- [ ] `inspire`

## Pages (Angular)

- [ ] Welcome (`/`)
- [ ] About (`/about`)
- [ ] Error page (404/403/500) and Errors/ProjectArchived (423), Errors/TooManyAttempts (429)
- [x] Guest layout: login, register, forgot password, reset password, verify email
- [ ] App layout: inset sidebar (collapsible, ⌘B), mobile sheet, workspace nav, admin nav, recent projects, user card, unread badge, maintenance banner, toasts
- [ ] Dashboard
- [ ] Projects index (search debounce, archived toggle, new project dialog)
- [ ] Project show: header actions (edit, archive/restore, delete with confirm, export menu), members panel (invite, remove), viewers presence, stats, list/board tabs, filters, task table, kanban board (drag to change status), activity, live updates + toasts
- [ ] Project edit (webhooks + checks)
- [ ] Tasks index (filters, scope tabs, pagination, new task dialog with project picker)
- [ ] Task show: edit fields inline, status/priority/assignee/due, complete/reopen, duplicate, delete, checklist editor, comments (load older, live, typing indicator), likes, attachments, review panel (approve/changes), activity
- [ ] Notifications (infinite scroll, mark all read)
- [ ] Reports (charts + lists)
- [ ] Search
- [ ] Profile (profile, avatar, password, preferences, API token, other sessions, delete account)
- [ ] Admin features, admin users

## Seed data

- [x] Test User (admin) `test@example.com`, Abigail, James, 5 random teammates; password `password`
- [x] Website relaunch (6 named tasks with comments + checklists, 18 open + 20 done generated tasks, 14 days of snapshots)
- [x] Mobile app (4 tasks), Infrastructure (3 tasks)
- [x] Welcome inbox item for Test User

## Tests (mirroring `tests/feature`)

- [x] Auth: register → verify mail queued → logout → wrong password error → login
- [x] Preferences + API token issue/revoke
- [ ] Bearer API: 401, me, tasks, completion
- [ ] Projects CRUD, members, viewer 403, archive 423, restore, streamed JSON
- [ ] Tasks: partial patch, checklist validation, duplicate, comments, idempotent likes, EICAR attachment, download, kanban gate
- [ ] Webhook HMAC signing
- [ ] Export jobs: CSV, email, progress done, inbox notice
- [ ] Onboarding: welcome then tips after 48 h (fake clock)
- [ ] Review: two distinct approvals complete the task
- [ ] Reports against seeded data
- [ ] Admin features 404 for non-admin, mail previews, mark notifications read
