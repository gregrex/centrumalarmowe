# Content balance tables

## Tabele, które muszą istnieć
- incident spawn weights,
- response SLA per severity - ZREALIZOWANE v59: `data/config/incident_sla_rules.json` (progi 75/150/240/300 s) plus polityka serwera `IncidentSlaPolicy`, patrz docs/implementation/52_INCIDENT_SLA_ON_WIRE.md,
- SLA score penalty per breach - ZREALIZOWANE v60: `data/config/round_grading.json` (`slaPenalty` default 40 pkt na naruszenie, knob clamp do 200; `slaMaxBreachesTwoStars` default 2, knob clamp do 10) w polityce `SessionReportGrader`, wynik calosci clamp 0-1000, patrz docs/implementation/53_SLA_BREACH_GRADING.md,
- unit travel modifiers,
- congestion modifiers,
- bot decision delays,
- score multipliers,
- failure thresholds,
- role workload thresholds,
- fatigue gain for long sessions,
- session rewards.

## Minimalny format tabeli
- id,
- name,
- category,
- value,
- min,
- max,
- default,
- scenario_override_allowed,
- notes.
