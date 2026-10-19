# Release candidate session guards

## Guards
- offline fallback,
- bot fill when missing players,
- reconnect timeout budget,
- safe retry flow,
- stale HUD reset after report.

## Production access boundary

Anonymous runtime access is limited to explicitly enabled `demo-*` sessions in non-production environments. Production startup fails if `Security:AllowAnonymousDemoSessions=true`, because session ownership and participant membership are not yet enforced across accounts. Authenticated SignalR role claims also require a stable JWT subject; the connection ID fallback applies only to anonymous dev/test connections. The public session creation endpoint does not make subsequent reads or role actions public by itself.

## RC monitoring
- session start success rate,
- retry exit rate,
- onboarding skip rate,
- runtime fail branch count.
