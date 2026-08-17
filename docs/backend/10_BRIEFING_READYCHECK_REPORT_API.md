# API — Briefing, Readiness, Report

## Endpoints
- GET /api/mission-briefing/demo?missionId=
- GET /api/mission-briefing/localized/demo?missionId=&lang=
- GET /api/team-readiness/demo?missionId=
- GET /api/postround-report/demo?missionId=
- GET /api/mission-complete-flow/demo?missionId=

## Zwracane dane
- objectives,
- risk tags,
- unit suggestions,
- team slots,
- ready states,
- grade,
- stars,
- rewards,
- timeline summary,
- next steps.

Wariant `localized` zwraca te same dane briefingowe plus teksty rozwinięte dla objectives, risk tags, recommended roles i linii operatora.
