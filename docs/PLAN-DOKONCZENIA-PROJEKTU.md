# Plan dokończenia projektu

Dokument jest roboczą checklistą wynikającą z instrukcji z katalogu `D:\projekty_start\Prompty`.
Zakres dotyczy `112: Centrum Alarmowe`; repozytorium nie zawiera projektu AI Relay ani jego
endpointów `/api/v1/jobs`, dlatego integracja jest wyłącznie backendowym adapterem klienta
do zewnętrznej usługi i pozostaje nieaktywna bez sekretu.

## Stan i kolejność prac

1. **Audyt** — rozpoznano .NET 10 / ASP.NET Core / AdminWeb / Stride / Blazor WASM,
   API sesji i SignalR, Docker Compose, Caddy, testy xUnit oraz istniejące mechanizmy
   fail-closed reklam i dokumentacji prawnej.
2. **Produkt i UX** — utrzymać one-page landing, poprawić komunikację korzyści,
   mobile-first, dostępność, SEO, instrukcję oraz stany błędów. Webowy runtime ma teraz
   wybór konkretnego incydentu przed wysłaniem jednostki, pokazuje wynik akcji z backendu
   i odświeża autorytatywny snapshot przez SignalR z reconnectem oraz pollingiem awaryjnym.
3. **Platformy** — utrzymać web `/game/`, natywny Stride Windows, Android i iOS;
   testy fizycznych urządzeń pozostają osobnym etapem wydawniczym.
4. **Reklamy i zgody** — reklamy pozostają wyłączone do czasu konfiguracji Google CMP/UMP,
   produkcyjnych identyfikatorów i serwerowej weryfikacji SSV. Nie dodawać pozornego bannera.
5. **Prawo i prywatność** — publikować wyłącznie treści zgodne z rzeczywistym zakresem demo;
   brakujące dane kontaktowe i decyzje operatora są blockerami produkcji.
6. **DevOps** — używać prefiksowanych usług Compose, wspólnego Caddy, backupu,
   rollbacku i smoke testów; nie wykonywać zmian na VPS bez potwierdzonego dostępu i backupu.
7. **CMS contentu** — scenariusze mają trwały workflow Draft → Validation → Playtest → Approved
   → Released → Archived, edytor JSON w AdminWeb, publikację, rollback i audyt PostgreSQL.
8. **Telemetria i LiveOps** — trwały event store PostgreSQL, zgoda użytkownika, agregaty
   dashboardu AdminWeb oraz kolejka feedbacku z priorytetem, właścicielem i statusem są gotowe
   dla MVP; zewnętrzne BI/tracing i harmonogram release pozostają etapem produkcyjnym.
9. **Weryfikacja** — buildy, testy, lokalny stack, endpointy publiczne, mobile artifacts,
   accessibility/SEO i końcowy raport.

Po ostatnim kroku lokalnie działa także domenowa state machine sesji: przejścia są walidowane,
disconnect/reconnect obsługuje `Recovery`, a akcje gameplayu są blokowane po zakończeniu rundy.

## Rzeczywiste blokery zewnętrzne

- odczytowy dostęp SSH działa, a na `gbcom2` istnieje działająca starsza instancja pod
  `/opt/apps/centrum-alarmowe`; domena i wspólny Caddy odpowiadają, ale katalog nie jest
  repozytorium Git i wymaga kontrolowanego dostarczenia aktualnego checkoutu/paczki oraz backupu;
- brak produkcyjnych adresów kontaktowych wymaganych przez dokumentację prawną;
- brak zatwierdzonej konfiguracji Google Privacy & Messaging / UMP i iOS AdMob;
- brak fizycznych urządzeń i macOS/Xcode do testu iOS;
- prompt `promptvideo.txt` opisuje osobne repozytorium (`AI Relay`) i nie tworzy lokalnego
  silnika wideo; `integracjaPrompt.md` jest realizowany przez `IRelayClient`.

Blokery nie uzasadniają udawania gotowości produkcyjnej. Wszystkie możliwe lokalnie elementy
mają być wdrażane i testowane niezależnie.
