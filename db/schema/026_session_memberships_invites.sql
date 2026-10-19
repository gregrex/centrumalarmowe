-- Durable authenticated role membership and one-time private-session invites.
-- Session IDs are not UUIDs and runtime sessions live in session_snapshots,
-- therefore these records deliberately do not FK to the legacy sessions table.
create table if not exists session_memberships (
    session_id varchar(128) not null,
    subject_id varchar(200) not null,
    role_id varchar(50) not null,
    is_owner boolean not null default false,
    joined_at timestamptz not null default now(),
    revoked_at timestamptz null,
    primary key (session_id, subject_id)
);

create unique index if not exists uq_session_memberships_active_role
    on session_memberships(session_id, lower(role_id))
    where revoked_at is null;

create unique index if not exists uq_session_memberships_active_owner
    on session_memberships(session_id)
    where is_owner and revoked_at is null;

create table if not exists session_invites (
    invite_id uuid primary key default gen_random_uuid(),
    session_id varchar(128) not null,
    role_id varchar(50) not null,
    created_by_subject_id varchar(200) not null,
    token_hash char(64) not null unique,
    created_at timestamptz not null default now(),
    expires_at timestamptz not null,
    accepted_by_subject_id varchar(200) null,
    accepted_at timestamptz null,
    revoked_at timestamptz null,
    constraint ck_session_invites_expiry check (expires_at > created_at)
);

create unique index if not exists uq_session_invites_pending_role
    on session_invites(session_id, lower(role_id))
    where accepted_at is null and revoked_at is null;

create index if not exists ix_session_invites_expiry
    on session_invites(expires_at)
    where accepted_at is null and revoked_at is null;
