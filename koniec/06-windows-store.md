<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Krok 6 — Windows i Microsoft Store

## Prompt wykonawczy

1. Wybierz kanoniczny projekt Windows i zarezerwuj nazwę produktu w Partner Center.
2. Preferuj MSIX/MSIXUpload. Ustaw stabilne Identity Name, Publisher zgodny z Partner Center, DisplayName, wersję, architektury x64/arm64 oraz tylko potrzebne capabilities.
3. Release nie może zawierać localhost, demo credentials, test ad IDs, symboli debug ani sekretów. Base URL ma wskazywać produkcyjne HTTPS.
4. Zbuduj czysty, powtarzalny pakiet. Microsoft podpisuje ponownie MSIX po certyfikacji; dla ścieżki EXE/MSI potrzebny jest prawidłowy Authenticode i niezmienny, wersjonowany HTTPS URL instalatora.
5. Uruchom Windows App Certification Kit lub równoważną walidację oraz test fresh install, upgrade, uninstall, standard user, offline, DPI, klawiatura/screen reader, crash recovery.
6. Przygotuj listing PL/EN, opis, kategorię, age rating, co najmniej wymagany screenshot, logo, privacy URL, support email/URL i notes for certification z kontem testowym bez umieszczania sekretu w repo.
7. Zapisz artifact hash, wersję, commit SHA i wynik certyfikacji.

## Dowód zakończenia

- MSIX/MSIXUpload albo zatwierdzony wariant EXE/MSI;
- SHA-256 i SBOM;
- raport WACK/testów instalacji;
- komplet pól Partner Center i wynik certification submission.
