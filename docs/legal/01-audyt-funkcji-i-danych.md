# Audyt funkcji i danych — 2026-08-01

## Stan faktyczny

`112: Centrum Alarmowe` jest demonstracyjną grą coop. Publiczny landing posiada formularz kontaktowy (imię, e-mail, firma opcjonalnie, wiadomość); dashboard gracza jest demo, a panel operatora korzysta z Basic Auth. API posiada JWT dev dla czterech ról wewnętrznych i logi/audyt techniczny. Klienci Stride są dostępni dla Androida, iOS i Windows; Android używa wyłącznie uprawnienia Internet, stanu sieci i wibracji.

Nie znaleziono: rejestracji użytkowników końcowych, OAuth/social loginu, newslettera, SMS/push, płatności, subskrypcji, okresu próbnego, uploadu, aparatu, galerii, mikrofonu, lokalizacji, kontaktów, SDK reklamowych, analityki, CMP, cookies marketingowych, plików użytkownika, komentarzy/ocen ani zewnętrznego API generatywnego AI.

Boty `BotDirector` są regułową automatyzacją rozgrywki i fallbackiem ról; nie przyjmują danych użytkownika ani nie generują treści dla użytkownika. Nie potwierdzono wdrożenia systemu AI w rozumieniu AI Act — wymaga ponownej oceny po dodaniu modelu ML/LLM.

## Dane i odbiorcy

| Proces | Dane | Lokalizacja / odbiorca | Stan |
|---|---|---|---|
| Formularz kontaktowy | imię, e-mail, firma, wiadomość | log aplikacji AdminWeb; bez wysyłki e-mail | demo, retencja nieustalona |
| Basic Auth administratora | login/hasło w nagłówku, IP techniczne | AdminWeb / reverse proxy | demo/beta |
| Sesja gry | identyfikatory sesji, role, akcje, correlation ID | API, Redis/PostgreSQL opcjonalnie | działa |
| Diagnostyka | health i logi techniczne | API/AdminWeb | retencja nieustalona |

**Wniosek:** przed produkcją należy ustalić role stron, retencję, hosting, odbiorców i konfigurację kontaktową. Nie wolno przedstawiać projektowanych reklam, płatności ani AI jako obecnie działających.
