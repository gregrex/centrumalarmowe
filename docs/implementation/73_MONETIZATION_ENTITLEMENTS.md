# 73. Monetyzacja i entitlementy (v106, R5: input `Platnosci.md`)

> Autorytet: backend jest zrodlem prawdy o posiadanych uprawnieniach (`D:\\projekty_start\\Prompty\\Platnosci.md` sekcja 15, 25 i 44). Klient WASM/Android nigdy nie deklaruje "premium" u siebie - pokazuje wylacznie to, co serwer zweryfikowal u wydawcy. Dziki kill switchowi, brakowi weryfieria Play i brakowi kont graczy (R6) sprzedaz jest ZAMKNIETA fail-closed, a nie "czesciowo otwarta".

## Podzial warstw (bez mieszania)
- Model i domena: `src/Alarm112.Application/Models/MonetizationModels.cs` - `MonetizationSettings`, `MonetizationProduct`, `MonetizationPurchase`, `PlayerEntitlement`, `MonetizationPurchaseState`, `PlayerEntitlementSource`, `EntitlementKeys`, `VerifyPurchaseRequest`, `MonetizationPurchaseDecision`.
- Kontrakty warstw: `src/Alarm112.Application/Interfaces/IMonetizationConfigurationService.cs`, `IPurchaseVerifier.cs`, `IEntitlementStore.cs`, `IEntitlementService.cs`, `IEntitlementContextService.cs`.
- Gameplay/logika: `src/Alarm112.Application/Services/EntitlementService.cs` (maszyna stanow + bramy), `MonetizationConfigurationService.cs` (config), `EntitlementContextService.cs` (most entitlement -> reklamy).
- Infra/persistence: `src/Alarm112.Infrastructure/Persistence/PostgresEntitlementStore.cs`, `InMemoryEntitlementStore.cs`, `src/Alarm112.Infrastructure/Advertising/UnavailablePurchaseVerifier.cs`.
- API/siec: `src/Alarm112.Api/Endpoints/MonetizationEndpoints.cs` (sciezki gracza), `MonetizationAdminEndpoints.cs` (sciezki admina).
- Content/liveops: `data/config/monetization.settings.json`; migracja `db/schema/027_monetization_entitlements.sql`.
- DI: `src/Alarm112.Api/ServiceCollectionExtensions.cs:138`; mapowania tras: `src/Alarm112.Api/Program.cs:451`.

## Trasy, kody i mechainika JSON
- `GET /api/monetization/catalog` - `canSell` plus produkty (`productKey`, `platform`, `playProductId`, `entitlementKey`, `durationDays`, `priceLabelPln`). Przy kill switchu `canSell=false`, a lista produktow zostaje pusta.
- `GET /api/monetization/entitlements` - bez tozsamosci z JWT: 401 `subject_required`; z tozsamoscia: lista uprawnien (`entitlementKey`, `source`, `grantedAtUtc`, `expiresAtUtc`).
- `POST /api/monetization/purchases/verify` - 400 `product_key_required`; 503 gdy `!canSell` albo weryfier nie jest skonfigurowany; inaczej decyzja z kodem i stanem.
- `POST /api/monetization/purchases/restore` - 400 `purchase_tokens_required` lub `too_many_purchase_tokens` (limit 50, `MaxRestoreTokens`); przy kill switchu zwraca decyzje `monetization_disabled`, czyli restore NIE dostaje bramy 503.
- `GET /api/admin/monetization/readiness` (`AdminOnly`) - `version`, `monetizationEnabled`, `killSwitch`, `isProductionConfigured`, `canSell`, `verifierConfigured`, `configuredProducts`, `totalProducts`, `missingRequirements`, `products`.
- `POST /api/admin/monetization/purchases/revoke` (`AdminOnly`) - 400 `product_key_and_order_id_required`; brak zamowienia = `purchase_not_found` bez tworzenia czegokolwiek.
- Kontrakt API pozostaje v26 (`src/Alarm112.Api/OperationalHealth.cs:10`, `src/Alarm112.Api/Middleware/ApiVersioningMiddleware.cs:242`); monetizacja wchodzi w existing v26, bez bumpa.

## Maszyna stanow zakupu (`MonetizationPurchaseState`)
- `pending -> purchased -> acknowledged -> verified`, a kursorem cofniecia jest `refunded` i `revoked`. Check w bazie trzyma te szesc nazw (`db/schema/027_monetization_entitlements.sql`, constraint `ck_monetization_purchases_state`).
- PENDING NIGDY nie daje dostepu (sekcja 18 inputu): `hasAccess=false` z kodem `purchase_pending`.
- Acknowledgement jest obowiazkowy (sekcja 19): bez `acknowledgedAtUtc` zakup pozostaje `awaiting_acknowledgement` i nie zostaje uprawnieniem.
- Refund/revoke (sekcja 35): `RevokePurchaseAsync` w `src/Alarm112.Application/Services/EntitlementService.cs:242` ustawia stan `Refunded` z kodem `purchase_refunded`; uprawnienie jest cofane, a nie "zamrazane po cichu".
- Idempotentnosc (sekcja 23): pelna weryfikacja plus aktywne uprawnienie = `access_granted` bez ponownego wywolania weryfieria (`src/Alarm112.Application/Services/EntitlementService.cs:96`).
- Restore (sekcja 24 i 25): przy uruchomieniu klient podaje tokeny, serwer oddaje decyzje per token; token juz przypisany do innego subjectu = `purchase_token_owned_by_other_subject`.
- Uprawnienie z TTL: `expiresAtUtc` (nullable = bezterminowe), indeks aktywnych i wygasajacych w `ix_player_entitlements_active_expiry`.

## Bramy sprzedazowe (kolejnosc ma znaczenie)
- `EvaluateSellGuards` w `src/Alarm112.Application/Services/EntitlementService.cs:266` liczy sie PRZED `verifier.IsConfigured` (`src/Alarm112.Application/Services/EntitlementService.cs:75`): `kill_switch_active` -> `monetization_disabled` -> `monetization_not_configured` -> `unknown_product` -> `platform_not_supported` -> `consumable_not_supported` -> `product_not_configured` -> `purchase_token_required`.
- Dopiero po bramach wchodzi weryfier: `UnavailablePurchaseVerifier` daje `verifier_not_configured`, a endpoint zwraca 503. To swiadomy fail-closed, nie brak implementacji "na wczoraj".
- Zestaw kodow: `subject_required`, `kill_switch_active`, `monetization_disabled`, `monetization_not_configured`, `unknown_product`, `platform_not_supported`, `consumable_not_supported`, `product_not_configured`, `purchase_token_required`, `verifier_not_configured`, `purchase_token_owned_by_other_subject`, `purchase_refunded`, `purchase_revoked`, `access_granted`, `purchase_pending`, `awaiting_acknowledgement`, `access_restored`, `purchase_not_found`, `purchase_not_restorable`, `entitlement_not_granted`.

## Anty-spoofing i brama produkcyjna
- Tozsamosc ONLY z JWT: `ResolveSubjectId` w `src/Alarm112.Api/Endpoints/MonetizationEndpoints.cs:126` bierze `ClaimTypes.NameIdentifier` albo `sub`. Cialo zadania NIE ma pola `SubjectId` - klient nie podszyje sie pod czyje konto (sekcja 38 i 44 inputu).
- Trasy `/api/monetization/*` NIE ma na allowliscie globalnej bramy autoryzacji (`src/Alarm112.Api/Program.cs:307`), wiec przy `Security:RequireAuth=true` anonim dostaje 401 `{"error":"Unauthorized"}` zanim w ogole dotrze do logiki monetizacji.
- To jest swiadoma postawa, nie przypadek: kont graczy nie ma (`src/Alarm112.Api/Endpoints/AuthEndpoints.cs:18` = wylacznie `POST /auth/dev-token`). PUNKT INTEGRACJI: R6 OAuth2/OIDC plus flow logowania w kliencie WASM (luka otwarta w R4).
- Token zakupu nigdy nie jest zapisywany jawnym tekstem: w bazie lezy wylacznie `purchase_token_hash char(64)` (SHA-256) w `db/schema/027_monetization_entitlements.sql`.

## Most entitlement -> reklamy (domkniecie realnej luki)
- `EntitlementContextService.ApplyToAdsViewerAsync` i `ApplyToRewardedAdViewerAsync` uzupelniaja `IsPaidSubscriber`/`IsAdFree` na podstawie aktywnych uprawnien; pusty subject = brak zmian (fail-closed).
- Luka byla mierzalna: `RewardedAdAccessService.GetAccessAsync` w `src/Alarm112.Application/Services/RewardedAdAccessService.cs:46` od wczesniej czyta `IsPaidSubscriber || IsAdFree`, ale zaden producent nie ustawial tych pol, wiec platny gracz dostawal reklamy.
- Bramka reklam pozostaje fail-closed niezaleznie od uprawnien: `data/config/ads.settings.json` ma `adsEnabled=false` i `cmpConfiguredForProduction=false`, a brama jest w `src/Alarm112.Infrastructure/Advertising/AdsConfigurationService.cs:16`.
- PUNKT INTEGRACJI: web (Blazor) nie wola `ApplyToAdsViewerAsync`, bo `AdsViewerContext` nie nosi tozsamosci gracza (`src/Alarm112.Application/Services/EntitlementContextService.cs:11`).

## Gotowosc wydawnicza i konfiguracyjne minimum
- Stan `data/config/monetization.settings.json`: `monetizationEnabled=false`, `killSwitch=true`, dwa produkty (`remove_ads_lifetime` -> `ads_free`, `premium_mission_pack` -> `content_premium`), oba z pustym `playProductId` -> `configuredProducts=0` przy `totalProducts=2`.
- `IsSellingAllowed` = `MonetizationEnabled && !KillSwitch && IsProductionConfigured` (`src/Alarm112.Application/Models/MonetizationModels.cs:79`); `IsProductionConfigured` wymaga pakietu Play, konfiguracji rozliczen Play, service accountu i RTDN.
- `MissingProductionRequirements` (`src/Alarm112.Application/Models/MonetizationModels.cs:82`) zwraca nazwy brakow przez `nameof`, wiec panel admina nie zgaduje - `MonetizationEnabled`, `KillSwitch`, `PlayPackageName`, `PlayBillingConfiguredForProduction`, `PlayServiceAccountConfigured`, `RealTimeDeveloperNotificationConfigured`, `Products`.
- Produkt produkcyjny = `playProductId` + `entitlementKey` + brak consumable + `durationDays >= 0` (`src/Alarm112.Application/Models/MonetizationModels.cs:50`).
- Bramy wydawnicze w `docs/deployment/release-inputs.json` pozostaja `releaseStatus: HOLD`; monetizacja ich nie zamyka, tylko doklada liste wymagan.

## Baza danych (migracja 027)
- `monetization_purchases`: ledger zakupu (subject, produkt, platforma, hash tokenu unique, order id, stan, flagi `is_acknowledged`/`is_verified`, czasy `purchase/verified/acknowledged/refunded/revoked`, `failure_reason`, `audit_data jsonb`). Unikalnosc aktywnego zamowienia: `uq_monetization_purchases_active_order` po `lower(product_key), order_id` z pominieciem `revoked`.
- `player_entitlements`: przyznane uprawnienia (`source` w `play_purchase` / `promotion` / `administrator`, FK do `monetization_purchases`, TTL, cofniecie z `revoked_at_utc` i `revocation_reason`, `created_by`, audit). Unikalnosc aktywnego uprawnienia: `uq_player_entitlements_active`.
- Dwie nowe tabele: po deployu na gbcom2 `schema_migrations` 26 -> 27 oraz `tabel` 59 -> 61. Deploy migracji to krok ludzki, nie automat tej tury.

## Wejscia zewnetrzne (decyzje i konfiguracja czlowieka)
- Play Console: utworzyc dwa produkty niekonsumpcyjne i wkleic ich `playProductId` do `data/config/monetization.settings.json`; wrocic z service accountem (JSON) i podlaczyc Real-Time Developer Notifications przez Pub/Sub. Do podlaczenia w `src/Alarm112.Api/Endpoints/MonetizationAdminEndpoints.cs:10`.
- AdMob: publishery sa juz w `data/config/ads.settings.json` (`adSensePublisherId`, `adMobPublisherId`, appId i `rewardedAdUnitId`); `D:\\projekty_start\\Prompty\\kluczegooglemobile.txt` niesie odciski certyfikatu APK (MD5 47 znakow, SHA1 59 znakow), potrzebne do rejestracji aplikacji w AdMob i limitow.
- CMP/UMP: forma zgody musi istniec w konsoli AdMob, inaczej `cmpConfiguredForProduction` nie da sie ustawic na true; to bloker po stronie konsoli, nie kodu.
- Prawo i podatki: sekcja 45 (RODO) i 46 (VAT/faktury) inputu wymagaja decyzji operatora; dane podmiotu sa w `data/config/legal.settings.json` (GBCOM, KRS 0000238955, NIP 7792261894).
- Sekrety: produkcyjne `JWT_SIGNING_KEY`, `POSTGRES_PASSWORD`, `ADMIN_PASSWORD` zostaly zrotowane w tury v103 (`docs/deployment/STATUS.md`); plaintext nowych hasel lezy poza repo na gbcom2 i czeka na odebranie plus usuniecie.

## Straznicy i pomiar
- `tests/Alarm112.Api.Tests/MonetizationEntitlementTests.cs` - trzy klasy plus helper: `MonetizationEntitlementTests` (maszyna stanow, bramy, idempotentnosc, refund/revoke, TTL, most do reklam), `MonetizationEndpointTests` (kontrakt HTTP przy `RequireAuth=false`), `MonetizationAdminEndpointTests` (gotowosc admina, revoke, `ProductionGate_KeepsMonetizationClosedWithoutPlayerIdentity`), helper `MonetizationTestTokens` (ten sam klucz i issuer/audience co w fabrykach).
- Podzial klas nie jest kosmetyka: przy RequireAuth=true monetyzacja celowo NIE jest na allowliscie, dlatego testy logiki (bez bramy autoryzacji) i testy postawy produkcyjnej (z brama autoryzacji) musza byc rozne.
- Pomiar tej tury: `dotnet test tests/Alarm112.Api.Tests -c Release` = 616/616, `dotnet test tests/Alarm112.Game.UI.Tests -c Release` = 725/725, build Release `Alarm112.sln` = 0 bledow i 0 ostrzezen.

## Ograniczenia MVP i punkty integracji
- `IPurchaseVerifier` = `UnavailablePurchaseVerifier` dopoki nie ma service accountu Play - to swiadomy stub z kodem `verifier_not_configured` i HTTP 503.
- Consumables sa odrzucane przez MVP (`consumable_not_supported`); web checkout (sekcja 28 i 51 inputu) i subskrypcje z free trial (sekcja 29 i 30) pozostaja do nastepnej iteracji.
- Brak webhooka RTDN = refund wykrywalny dopiero przez restore albo revoke admina; to jest udokumentowane, nie ukryte.
- Brak kont graczy (R6) oznacza, iz realna sprzedaz mobilna odpala sie dopiero po OAuth2/OIDC plus logowaniu w kliencie WASM.
- Brak telemetry biznesowej (sekcja 40 inputu) w tej turze: zdarzenia purchase ida do ledgera i audit_data, nie do `telemetry_events`.
