-- Migracja 028: konta graczy (rejestracja, logowanie, profil).
-- password_hash przechowuje pbkdf2 z iteracjami i saltem w jednej kolumnie.
-- Identyfikator konta trafia do JWT jako sub, dlatego roles nie mieszkaja w bazie.
create table if not exists player_accounts (
    account_id varchar(64) primary key,
    username varchar(32) not null,
    display_name varchar(64) not null,
    password_hash varchar(200) not null,
    created_at_utc timestamptz not null,
    last_login_at_utc timestamptz null,
    audit_data jsonb not null,
    constraint ck_player_accounts_username check (username = lower(username) and char_length(username) between 3 and 32 and username ~ '^[a-z0-9._-]+$'),
    constraint ck_player_accounts_display_name check (char_length(display_name) between 1 and 64),
    constraint ck_player_accounts_password_hash check (password_hash like 'pbkdf2$%' and char_length(password_hash) between 20 and 200)
);

create unique index if not exists uq_player_accounts_username on player_accounts (username);

create index if not exists ix_player_accounts_last_login on player_accounts (last_login_at_utc) where last_login_at_utc is not null;
