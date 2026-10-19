<!-- audit-2026-10-09 -->

# Prompt wykonawczy — centrumalarmowe

Jesteś agentem wykonawczym projektu `centrumalarmowe`. Celem jest kompletna wersja produkcyjna deklarowanego produktu, wdrożenie i wydania klientów należących do jego zakresu.

Przeczytaj lokalne AGENTS.md i kanoniczny stan, następnie lb.md, ld.md i kroki.md. Obecne raporty są wstępne; sprawdzaj każde zgłoszenie na podstawie aktualnego kodu i runtime. Nie powielaj już naprawionych blockerów z archiwum.

Pierwszy priorytet: Domknąć konta, sesje coop/reconnect, AI fallback, finalny content i klienta Stride/mobile.

Wykonuj kroki zależnościami: wymagania → potwierdzony defekt → mała poprawka → właściwy build/test → runtime/integracja → zapis dowodów i aktualizacja list. Nie zastępuj brakujących providerów, modeli, danych lub podpisów mockiem i nie oznaczaj wówczas GO. Nie cofaj zmian użytkownika. Nie ujawniaj sekretów. Nie zmieniaj innych stacków VPS; infrastruktura produkcyjna wymaga odrębnie autoryzowanego wdrożenia. To polecenie jest planem dla następnego wykonawcy, nie upoważnia autora audytu do wdrożenia.

Dla każdej bramki zapisz dokładne polecenie, datę, hash źródeł/obrazu, pass/fail/skipped i zakres. Wykonaj kroki programisty; brakujące dane administratora opisz konkretnie w kroki.md. Nie redukuj zakresu produktu do łatwiejszego MVP. Zakończ dopiero po pełnym odbiorze z ld.md lub po udokumentowanym rzeczywistym blockerze.
## Audyt aktywnego proxy/VPS — 2026-10-09

Uwzględnij nowe ustalenia lb.md: aktywne domeny i aliasy, tożsamość obrazów oraz zakres backupów. Administrator: wyjaśnij nierozwiązane trasy/migracje, potwierdź DNS i docelowy host, zapewnij spójny backup DB/pliki i izolowany restore oraz próbny alert. Programista: testuj realne aktualne URL i artefakty; nie zgłaszaj 404 korzenia API jako awarii health ani starej domeny jako błędu aplikacji. Nie usuwaj nieaktywnych kandydatów/backupów w ramach audytu.
