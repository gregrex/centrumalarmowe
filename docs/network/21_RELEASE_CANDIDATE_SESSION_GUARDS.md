# Release candidate session guards

## Guards
- offline fallback,
- bot fill when missing players,
- reconnect timeout budget,
- safe retry flow,
- stale HUD reset after report.

## Production access boundary

Anonymous runtime access is limited to explicitly enabled `demo-*` sessions in non-production environments. Production startup fails if `Security:AllowAnonymousDemoSessions=true`, because session ownership and participant membership are not yet enforced across accounts. Authenticated SignalR role claims also require a stable JWT subject; the connection ID fallback applies only to anonymous dev/test connections. The public session creation endpoint does not make subsequent reads or role actions public by itself.

The legacy `GET /api/sessions` route returns the active session ID list and is restricted to `AdminOnly`; player clients must use a created or explicitly shared session instead of enumerating all sessions.

SignalR role claims update the session snapshot under the per-session lock. A role already held by a stable occupant cannot be reassigned to another occupant; reconnects from that same occupant remain valid. The three legacy demo/quick-play seed IDs (`operator-1`, `coord-1`, `player.local`) can be replaced by the first real claimant. This prevents later account takeover, but does not establish session membership or invitations across accounts.

The concurrent-claim regression verifies that two claimants racing for the same bot slot produce one accepted occupant in the persisted snapshot. This is process-level lock evidence; multi-node membership/ownership still requires a durable session member model and integration coverage.

## RC monitoring
- session start success rate,
- retry exit rate,
- onboarding skip rate,
- runtime fail branch count.
