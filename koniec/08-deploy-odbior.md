<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 8 — Wdrożenie, sklepy i odbiór

## Prompt wykonawczy

1. Zamroź release candidate: czysty commit, tag, SBOM, checksums, dependency/secret scan i zielone CI exact SHA.
2. Wdróż najpierw staging z tą samą topologią: backup, obrazy przypięte tagiem/digestem, migracje expand/contract, health/readiness, smoke i obserwowalność.
3. Smoke jak prawdziwy użytkownik: landing, rejestracja/login, główne flow, błędne dane, mail, eksport/deletion, płatność/NoAds, consent/ads, logout i powrót. Dla aplikacji natywnych wykonaj install/upgrade/device tests.
4. Skonfiguruj dashboard, log redaction, metryki, alerty 5xx/latency/queue/disk/cert expiry/backup failure i syntetyczny health check.
5. Przećwicz rollback obrazu i kompatybilność DB; zapisz maksymalny czas oraz warunki automatycznego/manualnego wycofania.
6. Produkcję wdrażaj tylko po zatwierdzeniu brakujących danych zewnętrznych. Nie restartuj cudzych usług ani wspólnego proxy bez kontroli konfiguracji.
7. Po produkcji ponów DNS/TLS, security headers, publiczne legal/support/deletion URLs, ads.txt/app-ads.txt, CMP/UMP, kluczowe API i logi.
8. Wyślij do Google Play/Microsoft Store tylko artefakty z tego samego release SHA. Zapisz submission ID i wynik review; odrzucenie wraca jako P0/P1 do naprawy i ponownego pełnego gate.

## Końcowy GO

GO wymaga jednocześnie: wszystkie właściwe wiersze STATUS.md PASS, zero P0/P1 bez akceptacji, zweryfikowany backup/restore, działający rollback, zdrowa produkcja, monitoring, dostęp do support mail i zatwierdzone listingi/sklepy. W przeciwnym razie decyzja pozostaje HOLD/STOP z konkretnym blockerem i właścicielem.
