# Release candidate session guards

## Guards
- offline fallback,
- bot fill when missing players,
- reconnect timeout budget,
- safe retry flow,
- stale HUD reset after report.

## Production access boundary

Anonymous runtime access is limited to explicitly enabled `demo-*` sessions in non-production environments. Production startup fails if `Security:AllowAnonymousDemoSessions=true`. Authenticated SignalR role claims require a stable JWT subject; the connection ID fallback applies only to anonymous dev/test connections. Authenticated session reads and actions are tied to the claimed role occupant in the durable session snapshot. A first-party private-lobby invitation flow, revocable member records and deployed-environment audit remain open. The public session creation endpoint does not make subsequent reads or role actions public by itself.

The legacy `GET /api/sessions` route returns the active session ID list and is restricted to `AdminOnly`; player clients must use a created or explicitly shared session instead of enumerating all sessions.

SignalR role claims update the session snapshot under the per-session lock. A role already held by a stable occupant cannot be reassigned to another occupant; reconnects from that same occupant remain valid. One account cannot hold multiple human roles in the same session. The three legacy demo/quick-play seed IDs (`operator-1`, `coord-1`, `player.local`) can be replaced by the first real claimant. Authenticated REST reads require at least one claimed role owned by that subject; actions additionally require ownership of the requested role. The same membership check covers session timeline, incident, route, round, report and HUD endpoints. Admins can inspect snapshots. This does not establish an invitation flow or a separate durable membership roster.

The owner authorization regression claims `Dispatcher` over SignalR, verifies the owner can read and dispatch, and verifies a second account with the same JWT role gets 403 for snapshot, timeline, HUD and dispatch. The full Release solution test suite passes 300/300.

The concurrent-claim regression verifies that two claimants racing for the same bot slot produce one accepted occupant in the persisted snapshot. This is process-level lock evidence; multi-node membership/ownership still requires a durable session member model and integration coverage.

## RC monitoring
- session start success rate,
- retry exit rate,
- onboarding skip rate,
- runtime fail branch count.
