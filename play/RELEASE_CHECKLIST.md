# Google Play release checklist

## 1. Konto i dane wydawcy

- [ ] Konto dewelopera Google Play jest zweryfikowane.
- [ ] Payments profile i dane prawne są zgodne z dokumentami.
- [ ] Dla konta organizacji przygotowano dokument rejestracyjny, ID reprezentanta i D-U-N-S, jeśli wymagane.
- [ ] Uzupełniono nazwę prawną, adres, e-mail supportu i numer telefonu w Play Console.
- [ ] Włączono 2FA dla konta i ograniczono dostęp do zespołu.

## 2. Build techniczny

- [x] Package ID: `pl.centrumalarmowe.alarm112`.
- [x] Target API 36 / Android 16 — wymagany dla nowych aplikacji i aktualizacji od 2026-08-31.
- [x] Min SDK 26.
- [ ] Zwiększono `ApplicationVersion` względem ostatniej wersji w Play Console.
- [ ] AAB zbudowany w `Release`.
- [ ] AAB podpisany upload key; Play App Signing skonfigurowane.
- [ ] Sprawdzono AAB w bundletool / Play Console i nie ma błędnego manifestu.
- [ ] Zweryfikowano arm64-v8a na urządzeniu; dodatkowe ABI wynikają z finalnej strategii dystrybucji.
- [ ] Usunięto ostrzeżenia bibliotek natywnych `XA0141` albo udokumentowano akceptację; AAB przetestowany w środowisku 16 KB.
- [ ] Release nie zawiera development API, testowych kluczy ani sekretów.

## 3. Store listing

- [ ] App name ≤30 znaków.
- [ ] Short description ≤80 znaków.
- [ ] Full description ≤4000 znaków i zgodny z faktyczną funkcją.
- [ ] Ikona Play: 512×512, PNG 32-bit z alfa, ≤1 MB.
- [ ] Feature graphic: 1024×500, JPEG/24-bit PNG bez alfa.
- [ ] Minimum dwa screenshoty; rekomendowane cztery pionowe screenshoty telefonu.
- [ ] Screenshoty pokazują aktualny build, nie makiety ani niedostępne funkcje.
- [ ] Każdy asset ma opis alternatywny ≤140 znaków.
- [ ] Brak logo Google Play, rankingów, ceny, obietnic nagród i graficznej przemocy.
- [ ] Dodano lokalizację PL; EN tylko po sprawdzeniu jakości tłumaczenia.

## 4. App content i polityki

- [ ] Privacy policy URL działa publicznie i treść jest finalna.
- [ ] Wypełniono Data safety na podstawie finalnego AAB i SDK.
- [ ] Ustawiono Ads zgodnie z faktycznym zachowaniem binarki.
- [ ] Wypełniono Target audience and content.
- [ ] Wypełniono IARC Content rating.
- [ ] Potwierdzono brak kont lub wdrożono account deletion.
- [ ] Potwierdzono zgodność treści, praw do grafiki, audio, znaków i domen.
- [ ] Uzupełniono App access / reviewer instructions.

## 5. QA

- [ ] Internal testing: AAB instaluje się i uruchamia.
- [ ] Test na AVD Google Play API 36.1.
- [ ] Test na fizycznym telefonie Android.
- [ ] Start dyżuru, wybór incydentu, wysłanie jednostki, reconnect i bot fallback.
- [ ] Brak crashy przy braku sieci, powrocie z tła i obrocie/zmianie rozmiaru.
- [ ] Sprawdzono logcat pod kątem `FATAL EXCEPTION`, błędów TLS i błędów SignalR.
- [ ] Sprawdzono Data safety po włączeniu/wyłączeniu zgody telemetrycznej.

## 6. Closed test i production access

- [ ] Utworzono closed testing track.
- [ ] Zaproszono minimum 12 testerów, jeśli dotyczy osobistego konta utworzonego po 2023-11-13.
- [ ] Każdy z wymaganych testerów pozostawał opted-in przez 14 kolejnych dni.
- [ ] Zebrano feedback i poprawiono blokujące problemy.
- [ ] Wysłano production access request z prawdziwymi odpowiedziami o testach.
- [ ] Dopiero po akceptacji rozpoczęto rollout produkcyjny.
