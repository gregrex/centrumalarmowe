-- Play Billing purchase ledger and server-granted player entitlements.
-- Purchase tokens are never stored; only a SHA-256 digest is kept for idempotency.
-- Rows are not FK-linked to legacy sessions because subject_id is a technical identifier.
create table if not exists monetization_purchases (
    purchase_id varchar(64) primary key,
    subject_id varchar(200) null,
    product_key varchar(100) not null,
    platform varchar(32) not null,
    play_product_id varchar(200) not null,
    order_id varchar(200) null,
    purchase_token_hash char(64) not null unique,
    purchase_state varchar(32) not null,
    is_acknowledged boolean not null default false,
    is_verified boolean not null default false,
    purchase_time_utc timestamptz null,
    verified_at_utc timestamptz null,
    acknowledged_at_utc timestamptz null,
    refunded_at_utc timestamptz null,
    revoked_at_utc timestamptz null,
    failure_reason text null,
    audit_data jsonb not null,
    constraint ck_monetization_purchases_state
        check (purchase_state in ('pending','purchased','acknowledged','verified','refunded','revoked'))
);

create unique index if not exists uq_monetization_purchases_active_order
    on monetization_purchases(lower(product_key), order_id)
    where order_id is not null and purchase_state <> 'revoked';

create index if not exists ix_monetization_purchases_subject_product
    on monetization_purchases(subject_id, lower(product_key));

create table if not exists player_entitlements (
    entitlement_id varchar(64) primary key,
    subject_id varchar(200) not null,
    entitlement_key varchar(100) not null,
    source varchar(32) not null,
    purchase_id varchar(64) null references monetization_purchases(purchase_id),
    granted_at_utc timestamptz not null,
    expires_at_utc timestamptz null,
    revoked_at_utc timestamptz null,
    revocation_reason text null,
    created_by varchar(200) not null,
    audit_data jsonb not null,
    constraint ck_player_entitlements_source
        check (source in ('play_purchase','promotion','administrator')),
    constraint ck_player_entitlements_expiry
        check (expires_at_utc is null or expires_at_utc > granted_at_utc)
);

create unique index if not exists uq_player_entitlements_active
    on player_entitlements(subject_id, lower(entitlement_key))
    where revoked_at_utc is null;

create index if not exists ix_player_entitlements_active_expiry
    on player_entitlements(expires_at_utc)
    where revoked_at_utc is null;
