create table if not exists telemetry_event_log (
    id uuid primary key,
    event_name varchar(120) not null,
    player_id varchar(120) null,
    session_id varchar(120) null,
    role_id varchar(80) null,
    screen varchar(120) null,
    action_context varchar(120) null,
    success boolean null,
    duration_ms integer null,
    build_id varchar(120) null,
    payload jsonb null,
    consent_granted boolean not null default false,
    created_at_utc timestamptz not null default now()
);
create index if not exists idx_telemetry_event_log_created on telemetry_event_log(created_at_utc desc);
create index if not exists idx_telemetry_event_log_name on telemetry_event_log(event_name, created_at_utc desc);
create index if not exists idx_telemetry_event_log_session on telemetry_event_log(session_id, created_at_utc desc);

create table if not exists liveops_feedback (
    id bigint generated always as identity primary key,
    build_id varchar(120) not null,
    title varchar(200) not null,
    severity varchar(20) not null,
    description varchar(4000) not null,
    recommended_action varchar(1000) not null,
    owner varchar(120) not null,
    status varchar(30) not null,
    session_id varchar(120) null,
    created_at_utc timestamptz not null default now(),
    updated_at_utc timestamptz not null default now()
);
create index if not exists idx_liveops_feedback_build_status on liveops_feedback(build_id, status, created_at_utc desc);
create index if not exists idx_liveops_feedback_severity on liveops_feedback(severity, created_at_utc desc);
