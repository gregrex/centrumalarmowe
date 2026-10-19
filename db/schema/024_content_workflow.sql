-- Content workflow history for the AdminWeb CMS vertical slice.
-- Live gameplay files remain immutable until a validated version is explicitly released.
create table if not exists content_bundle_versions (
    id bigserial primary key,
    bundle_key varchar(160) not null,
    revision varchar(64) not null,
    payload jsonb not null,
    lifecycle_state varchar(32) not null,
    notes varchar(2000) null,
    created_by varchar(120) not null,
    created_at_utc timestamptz not null default now(),
    reviewed_by varchar(120) null,
    reviewed_at_utc timestamptz null,
    released_by varchar(120) null,
    released_at_utc timestamptz null,
    archived_at_utc timestamptz null
);
create index if not exists idx_content_bundle_versions_bundle_state
    on content_bundle_versions(bundle_key, lifecycle_state, created_at_utc desc);
create unique index if not exists ux_content_bundle_versions_bundle_revision
    on content_bundle_versions(bundle_key, revision);

create table if not exists content_bundle_audit (
    id bigserial primary key,
    bundle_version_id bigint not null references content_bundle_versions(id),
    action varchar(32) not null,
    actor varchar(120) not null,
    notes varchar(2000) null,
    created_at_utc timestamptz not null default now()
);
create index if not exists idx_content_bundle_audit_version
    on content_bundle_audit(bundle_version_id, created_at_utc desc);
