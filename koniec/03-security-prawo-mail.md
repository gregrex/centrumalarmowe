<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 3 — Bezpieczeństwo, prawo i poczta

## Prompt wykonawczy

1. Secret scan bieżącego drzewa i historii. Każdą ujawnioną wartość unieważnij/rotuj; nie wystarczy usunąć z najnowszego commita.
2. Wymuś auth/authz/ownership po stronie serwera, IDOR tests, CSRF dla cookie auth, CORS allowlist, rate limiting, secure cookies, CSP/security headers i redakcję logów.
3. Zrób dependency/container/IaC scan. Critical/high = blokada; moderate musi mieć właściciela, termin i udokumentowaną akceptację.
4. Ustal rolę GBCOM, zakres danych, dostawców, retencję, podstawy prawne, transfery, DSA/UGC, AI Act, małoletnich i dane szczególne. Treści prawne muszą odpowiadać kodowi.
5. Publicznie dostępne bez logowania: dane operatora, regulamin, privacy/cookies, kontakt/support, prawa użytkownika i account deletion, jeśli są konta.
6. Mail: użyj ssl0.ovh.net:465 z implicit TLS, loginu biuro@gbcom.pl i sekretu SMTP pobieranego wyłącznie z secret store/runtime. Hasło występujące w materiałach historycznych uznaj za ujawnione i zrotuj przed użyciem.
7. Dodaj adresy/funkcje support, privacy, security i transactional sender zgodnie z rzeczywistym zakresem. Nie dodawaj SMTP do produktu, który nie wysyła maili; w takim przypadku zapewnij działający link mailto/support.
8. Skonfiguruj SPF, DKIM i DMARC w DNS oraz przetestuj dostawę, bounce, retry/idempotency, redakcję logów i brak header injection. Nie zapisuj hasła ani treści wrażliwych w dowodach.

## Dowód zakończenia

- raport security z zerem niezaakceptowanych critical/high;
- wersjonowane dokumenty prawne i test mechanizmów, nie tylko tekstów;
- wynik testu TLS/dostawy do kontrolowanej skrzynki oraz DNS SPF/DKIM/DMARC;
- lista zrotowanych credential IDs bez ich wartości.
