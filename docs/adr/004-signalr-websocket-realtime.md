# ADR-004: SignalR WebSocket dla real-time synchronizacji sesji

**Status:** Zaakceptowany  
**Data:** 2025-Q1  
**Autor:** Prezes / Główny Architekt

---

## Kontekst

Gra multiplayer 4-osobowa wymaga synchronizacji stanu w czasie rzeczywistym:
- Akcje gracza (dysponowanie jednostek, eskalacja incydentów) muszą być widoczne u wszystkich graczy w <1 sekundy
- Server-side events (AI bot ticki, timery rundy, escalation triggers) muszą być pushowane do klientów
- Klient Stride działa na Android/iOS — musi obsługiwać WebSocket

---

## Decyzja

Wybraliśmy **ASP.NET Core SignalR** jako warstwę komunikacji real-time.

Hub: `SessionHub` pod adresem `/hubs/session`

**Protokół:**
- Klient → Server: `JoinSession(sessionId)`, `PlayerAction(SessionActionDto)`
- Server → Klient: `session.envelope` (RealtimeEnvelopeDto), `session.action.ack`, `session.action.rejected`, `session.error`, `session.heartbeat.ack`

---

## Uzasadnienie

- **Stride support:** Microsoft dostarcza oficjalną bibliotekę `Microsoft.AspNetCore.SignalR.Client` kompatybilną z Stride (.NET Standard 2.1)
- **Fallback transport:** SignalR automatycznie degraduje WebSocket → SSE → Long Polling — ważne dla niestabilnych sieci mobilnych
- **ASP.NET Core integration:** Natywna integracja z DI, middleware, JWT auth — brak zewnętrznych zależności
- **Heartbeat:** Wbudowany mechanizm keep-alive — wykrywa rozłączone połączenia

---

## Konsekwencje

**Pozytywne:**
- Klient Stride używa tej samej biblioteki co backend — jeden ekosystem
- Automatyczny fallback transport dla słabych połączeń mobilnych
- Typowane wywołania hubów → łatwiejsze debugowanie

**Negatywne:**
- **Brak backplane (znany dług):** Przy >1 węźle API wiadomości SignalR trafiają tylko do klientów połączonych z tym samym węzłem. Rozwiązanie: `AddStackExchangeRedisBackplane()` — zaplanowane w Fazie 2 planu poprawy (ADR-005 po wdrożeniu)
- Sticky sessions wymagane jeśli backplane nie jest skonfigurowany
- SignalR dodaje overhead vs czysty WebSocket (~5–10% wg benchmarków)

---

## Alternatywy odrzucone

- **Czysty WebSocket (System.Net.WebSockets)** — odrzucony: brak frameworku (własna serializacja, reconnect, transport fallback)
- **Server-Sent Events (SSE)** — odrzucony: unidirectional — klient Stride nie mógłby wysyłać akcji tą samą ścieżką
- **gRPC Streaming** — odrzucony: brak dobrego wsparcia w Stride 2023 bez dodatkowych pluginów
- **Socket.IO** — odrzucony: wymaga Node.js serwera, nienatywny dla .NET ekosystemu

---

## Znane ograniczenia do zaadresowania

- [ ] Redis backplane dla multi-node (patrz: `docs/adr/004b-signalr-redis-backplane.md` po wdrożeniu)
- [ ] Reconnect logic po stronie Stride klienta
