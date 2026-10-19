# Dane prawne i kontaktowe — wejścia do finalizacji

Ten plik zbiera informacje znalezione w repozytorium i pola, których nie wolno uzupełniać domysłem przed publikacją Google Play.

## Znane dane operatora

- Nazwa: `GBCOM Spółka z ograniczoną odpowiedzialnością` / `GBCOM Sp. z o.o.`
- Adres: `ul. Pogorzelska 2/8, 60-162 Poznań`
- KRS: `0000238955`
- NIP: `7792261894`
- REGON: `300069407`
- Serwis: `https://www.gbcom.pl`
- Strona aplikacji: `https://centrumalarmowe.gbcom.pl/`

Powyższe dane pochodzą z konfiguracji i dokumentu demo. Właściciel musi potwierdzić, że ten podmiot jest właściwym wydawcą aplikacji oraz że dane są aktualne.

## Obowiązkowo uzupełnić przed wysłaniem

- publiczny e-mail supportu;
- e-mail kontaktu prawnego/privacy i ewentualny kontakt DPO;
- telefon oraz dane dewelopera wymagane przez Play Console;
- finalną politykę prywatności: cele, podstawy, dostawcy, transfery, retencja, prawa osoby i telemetryka;
- finalny regulamin oraz zasady moderacji/zgłaszania treści online;
- potwierdzenie hostingu, PostgreSQL/Redis, reverse proxy i okresów retencji;
- zatwierdzenie tekstu przez właściciela i — jeśli wymagane — prawnika.

## Stan sprawdzonych URL-i

Weryfikacja GET z 2026-09-01 zwróciła HTTP 200 dla polityki prywatności i regulaminu. Obie strony zawierają jednak oznaczenia wersji demonstracyjnej, dlatego nie są jeszcze dowodem gotowości prawnej do publikacji.

Nie wpisuj adresu `tester@example.test`, danych administracyjnych ani fikcyjnego adresu e-mail do Play Console. Brak danych kontaktowych jest blockerem, a nie powodem do użycia placeholdera.
