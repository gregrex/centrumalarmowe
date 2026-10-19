# Integracja z AI Relay

Backend ma adapter `IRelayClient`/`RelayClient` z bazowym adresem domyślnie ustawionym
na `https://serwerai1.gbcom.pl`. Klucz jest pobierany wyłącznie z `RELAY_API_KEY`
(alternatywnie `Relay:ApiKey`) i nigdy nie jest przekazywany do klienta gry ani logowany.
Integracja bez klucza kończy się `RelayNotConfiguredException` przed wykonaniem żądania.

Obsługiwane są:

- capabilities: images, TTS, video i model3d;
- multipart `POST /api/v1/jobs` także bez załączników;
- JSON image/video oraz opcjonalny etap `POST .../submit` dla wideo;
- multipart model3d z polem `payload` i jednym obrazem;
- nagłówki `X-Api-Key` i unikalny `Idempotency-Key`;
- bezpieczne retry dla 429/5xx z zachowaniem tego samego klucza idempotencji;
- polling wyników `202 → 200` z timeoutem i anulowaniem;
- stany `completed`, `failed`, `failedpermanent` i `cancelled`;
- strumieniowe pobieranie artefaktów;
- limity załączników: 5 plików, 10 MB na plik i 20 MB łącznie.

Konfiguracja lokalna:

```text
RELAY_BASE_URL=https://serwerai1.gbcom.pl
RELAY_API_KEY=<sekret poza repozytorium>
```

`noDataRetention=true` jest przekazywane do Relay, ale integracja nie przedstawia tego
jako gwarancji wobec zewnętrznych dostawców. Kod nie loguje promptów, odpowiedzi,
plików ani pełnych payloadów. Testy używają wyłącznie mockowanego HTTP handlera.

Warstwa nie tworzy własnych endpointów Relay ani nie zakłada dostępności konkretnego
modelu; przed użyciem funkcji należy odczytać capabilities.
