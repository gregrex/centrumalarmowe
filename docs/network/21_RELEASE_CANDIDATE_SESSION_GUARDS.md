# Release candidate session guards

## Guards
- offline fallback,
- bot fill when missing players,
- reconnect timeout budget,
- safe retry flow,
- stale HUD reset after report.

## Production access boundary

Anonymous runtime access is limited to explicitly enabled `demo-*` sessions in non-production environments. Production startup fails if `Security:AllowAnonymousDemoSessions=true`; when the flag is disabled, anonymous requests cannot create demo sessions either. Authenticated SignalR role claims require a stable JWT subject; the connection ID fallback applies only to anonymous dev/test connections. Authenticated owners created through demo, QuickPlay or showcase flows are recorded in the membership store. Owner-only invite creation returns a single-use random code; only its SHA-256 hash is stored, it expires after 24 hours, and acceptance must match the JWT role. Owners can inspect the active roster and revoke pending invites or non-owner members. Reads, REST actions, SignalR claims and SignalR player actions consult active membership, so revocation takes effect on subsequent requests. PostgreSQL schema/store and an isolated-database integration test are present; the hosted PostgreSQL run and deployed-environment audit remain open.

The auth middleware requires authentication for `/api`, `/hubs`, and `/auth` routes. Its public auth exception is limited to the exact `/auth/dev-token` endpoint; `/auth` and any other `/auth/...` path return 401 without a valid token. Other exceptions remain narrowly scoped: health and Swagger path segments, the exact AdMob SSV callback, the rewarded-ads path segment, and explicitly enabled anonymous demo-session routes. Regression tests cover unknown auth paths and longer paths that resemble rewarded-ad routes.

In Production, startup also requires `Cors:AllowedOrigins` to contain at least one absolute HTTPS origin with no wildcard, path, query, fragment, or credentials. Comma-separated values are trimmed before validation. This makes an unset deployment domain or an accidental development HTTP origin fail fast instead of silently serving an unusable CORS policy.

The legacy `GET /api/sessions` route returns the active session ID list and is restricted to `AdminOnly`; player clients must use a created or explicitly shared session instead of enumerating all sessions.

The authorization regression enumerates registered API routes under `/api/admin/` and fails if any route lacks the `AdminOnly` policy or permits anonymous access. This protects the route boundary against newly added unguarded admin endpoints; it does not replace review of what each authorized operation can read or change.

Administrators can inspect an existing session's active membership roster at `GET /api/admin/sessions/{sessionId}/members`. The route requires `AdminOnly`, returns 404 for a missing session, and projects only subject ID, role, owner flag and join time. It is read-only and does not expose invite hashes, pending invites or revoked memberships. Owners retain the existing owner-only roster and membership management routes.

SignalR role claims update the session snapshot under the per-session lock. A role already held by a stable occupant cannot be reassigned to another occupant; reconnects from that same occupant remain valid. One account cannot hold multiple human roles in the same session. The three legacy demo/quick-play seed IDs (`operator-1`, `coord-1`, `player.local`) can be replaced by the first real claimant. Authenticated REST reads require active roster membership; actions additionally require ownership of the requested role. The same check covers session timeline, incident, route, round, report and HUD endpoints. Admins can inspect snapshots. Membership records deliberately do not FK to the runtime snapshot table because session IDs are opaque strings and the runtime store is separate.

The owner authorization regression claims `Dispatcher` over SignalR, verifies the owner can read and dispatch, and verifies a second account with the same JWT role gets 403 for snapshot, timeline, HUD and dispatch. Invite API coverage verifies anonymous access gets 401 for roster, invite create/accept/revoke and member revoke; it also verifies owner-only roster/create, JWT-role binding, malformed-code rejection, rejection of acceptance by a second subject, retry by the accepted subject and immediate access removal after revocation. The invited member also claims their role through SignalR; after owner revocation, the same live connection's next `PlayerAction` is rejected with `membership_revoked`. The admin roster regression verifies role gating, active-member projection, revoked-member exclusion and omission of invite hashes. Store tests cover owner enforcement, role uniqueness, expiry and revocation. PostgreSQL invite creation checks active ownership before it mutates expired invite rows and serializes by session/role with a transaction advisory lock; its integration test races invite creation and acceptance and rejects role-mismatched acceptance. The Release solution suite passes 319/319. The PostgreSQL integration project builds cleanly; its runtime test requires an isolated `ALARM112_TEST_POSTGRES` database and has not yet run.

The concurrent-claim regression verifies that two claimants racing for the same bot slot produce one accepted occupant in the persisted snapshot. This is process-level lock evidence; multi-node membership/ownership still requires a durable session member model and integration coverage.

## RC monitoring
- session start success rate,
- retry exit rate,
- onboarding skip rate,
- runtime fail branch count.
