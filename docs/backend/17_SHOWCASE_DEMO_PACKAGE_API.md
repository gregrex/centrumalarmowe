# Showcase Demo Package API

## Endpointy
- GET `/api/showcase-mission/demo`
- GET `/api/showcase-mission/localized/demo?lang=...`
- GET `/api/onboarding-flow/demo`
- GET `/api/hint-system/demo`
- GET `/api/demo-presentation-flow/demo`
- GET `/api/player-facing-polish/demo`
- GET `/api/demo-capture-plan/demo`

## Zasady
Każdy endpoint zwraca deterministyczny payload dla buildów demo i materiałów nagraniowych.
Wariant `localized` zwraca również zlokalizowane tytuły misji i kroków showcase przy zachowaniu bazowych identyfikatorów.
