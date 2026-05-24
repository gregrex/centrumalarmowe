-- Performance indices for Alarm112 v27

-- Speed up session lookups and sorting
create index if not exists idx_sessions_created_at on sessions(created_at desc);
create index if not exists idx_sessions_status on sessions(status);

-- Speed up member lookups by session
create index if not exists idx_session_members_session_id on session_members(session_id);

-- Speed up telemetry analysis
create index if not exists idx_telemetry_session_id on telemetry_events(session_id);
create index if not exists idx_telemetry_event_name on telemetry_events(event_name);

-- Add some tracking columns if missing (best practices)
alter table sessions add column if not exists updated_at timestamp not null default current_timestamp;

-- Clean up any orphaned members (optional but good for data integrity)
delete from session_members where session_id not in (select id from sessions);
