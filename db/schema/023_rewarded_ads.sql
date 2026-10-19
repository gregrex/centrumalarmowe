-- Rewarded Ads SSV attempts and server-side content grants.
-- All identifiers are technical; no personal data is required by this schema.
create table if not exists ad_reward_attempts (
    id text primary key,
    user_id text null,
    anonymous_installation_id text null,
    content_key text not null,
    platform text not null,
    ad_unit_id text not null,
    status text not null,
    created_at_utc timestamptz not null,
    expires_at_utc timestamptz not null,
    client_reward_reported_at_utc timestamptz null,
    ssv_received_at_utc timestamptz null,
    verified_at_utc timestamptz null,
    completed_at_utc timestamptz null,
    failed_at_utc timestamptz null,
    failure_reason text null,
    custom_data_nonce_hash text not null unique,
    expected_reward_type text not null,
    expected_reward_amount integer not null,
    reward_unlock_duration_minutes integer not null default 0,
    reward_unlock_usage_limit integer not null default 0,
    admob_transaction_id text null unique,
    ad_network_id text null,
    client_app_version text null,
    device_installation_id_hash text null
);
create index if not exists idx_ad_reward_attempts_user_content on ad_reward_attempts(user_id, content_key);

create table if not exists content_access_grants (
    id text primary key,
    user_id text not null,
    content_key text not null,
    source text not null,
    ad_reward_attempt_id text not null unique references ad_reward_attempts(id),
    admob_transaction_id text not null unique,
    granted_at_utc timestamptz not null,
    expires_at_utc timestamptz null,
    remaining_uses integer not null,
    consumed_at_utc timestamptz null,
    revoked_at_utc timestamptz null,
    created_by text not null,
    audit_data jsonb not null
);
create index if not exists idx_content_access_grants_user_content on content_access_grants(user_id, content_key);
