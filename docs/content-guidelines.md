# Zasady treści i komunikacji

## Głos produktu

`112: Centrum Alarmowe` mówi językiem decyzji i efektu: użytkownik widzi, co ma zrobić,
dlaczego to ważne i co stanie się dalej. Technologia (SignalR, API, bot director) jest
opisywana na stronach dla administratora/dewelopera, nie jako główna obietnica landing page.

Preferuj: „Wyślij pomoc”, „Przejmij dyżur”, „Sprawdź demo”, „Sesja działa — możesz dołączyć”.
Unikaj: „Uruchom endpoint”, „Zainicjalizuj moduł”, „Brak rekordów”, „Backend error”.

## Stany interfejsu

- loading: powiedz, co właśnie jest przygotowywane;
- empty: wyjaśnij, dlaczego lista jest pusta i jaki jest następny krok;
- error: krótko opisz problem i daj możliwość ponowienia;
- success: potwierdź rezultat, nie sam fakt wykonania żądania.

## Grafiki

Grafika musi wspierać konkretną treść: mapa pokazuje orientację operacyjną, panel pokazuje
podział ról, a ilustracja scenariusza wzmacnia sytuację. Każdy znaczący obraz ma opis
alternatywny; dekoracje używają pustego `alt` albo są tworzone w CSS.

## Reklamy i prywatność

Reklamy są obecnie wyłączone. Nie dodawaj skryptu reklamowego ani fikcyjnego bannera CMP.
Przed aktywacją reklam trzeba skonfigurować certyfikowany CMP/UMP, polityki dostępu i SSV.
