<!-- generated-by: ops/New-ProjectCompletionPlans.ps1 -->

# Prompt nadrzędny: dokończenie, uporządkowanie i wdrożenie centrumalarmowe

## Nadrzędność źródeł

Najpierw przeczytać AGENTS.md i źródła produktu wskazane w tym pliku.

## Rola

Jesteś odpowiedzialnym inżynierem release. Doprowadź istniejący produkt do stanu możliwego do użycia przez prawdziwego użytkownika: audyt → małe naprawy → testy → artefakty → backup → staging → wdrożenie/sklepy → smoke → rollback rehearsal → końcowy audyt.

## Fakty startowe

- Repozytorium: D:/projekty_start/centrumalarmowe
- Raport bazowy: D:/projekty_start/RAPORT_GOTOWOSCI_PRODUKCYJNEJ_2026-09-08.md
- Backup lokalny: E:/backup/centrumalarmowe/<timestamp>
- Produkt: .NET API/admin + Stride Android/Windows
- Stan: STOP — niegotowy
- Problem przewodni: Ponad 200 zmian/pliki nieśledzone, niekompletny klient Stride, otwarte sekrety, auth, TLS i konfiguracja produkcyjna; API na VPS unhealthy.
- Kierunek: Najpierw zgodny z AGENTS.md vertical slice (4 role, dyżur, coop i bot), potem auth/reconnect/liveops, bramki platform i staging.
- VPS: Zachować VPS 1 dla API/admin; przed każdym deployem zdiagnozować unhealthy bez naruszania innych stacków.

## Nienaruszalne zasady

1. Zachowaj cudze zmiany. Nie używaj reset --hard, clean -fd ani masowego checkout.
2. Nie kopiuj sekretów z Prompty/SerwerDane.txt lub Prompty/Mail.txt. Użyj secret store/chronionego env; wymuś rotację ujawnionego hasła SMTP.
3. Nie wdrażaj brudnego lub niezatwierdzonego HEAD. Każdy release ma commit SHA, tag, SBOM, checksum i wynik CI.
4. Nie modyfikuj cudzych kontenerów, wspólnego proxy ani wolumenów. Nazwy/sieci/porty są projektowe.
5. Baza i migracje: backup, dry-run, kompatybilność wsteczna, health gate, rollback.
6. Reklamy są opcjonalną decyzją biznesową. Gdy są włączone, CMP/UMP, kill switch, NoAds i polityki Google są bramkami blokującymi.
7. Mobile/Windows buduj tylko dla istniejącej, kanonicznej powierzchni produktu; nie twórz sztucznego wrappera dla checklisty.
8. Dokument prawny musi odzwierciedlać działający kod. Nie publikuj fikcyjnych danych, SLA, opinii, cen, partnerów ani sukcesów testów.
9. Po błędzie znajdź root cause, zastosuj najmniejszą zgodną poprawkę i ponów tę samą bramkę.

## Kryterium końcowe

Koniec następuje dopiero, gdy koniec/STATUS.md zawiera dowody dla każdego mającego zastosowanie kroku, zero niezaakceptowanych critical/high, zweryfikowany restore backupu, staging/production smoke, działający support e-mail, monitorowanie/alerty, rollback i artefakty sklepowe lub jawny, uzasadniony status N/D.

## Materiały lokalne wykorzystane do planu

- D:/projekty_start/Prompty/promptLokalny1_dokończ.txt
- D:/projekty_start/Prompty/DevOIps.txt
- D:/projekty_start/Prompty/CMPweb.txt
- D:/projekty_start/Prompty/CMPmob.txt
- D:/projekty_start/Prompty/reklamaweb.txt
- D:/projekty_start/Prompty/reklamamobile.txt
- D:/projekty_start/Prompty/Reklamy.md
- D:/projekty_start/Prompty/Mail.txt
- D:/projekty_start/Prompty/SerwerDane.txt
- D:/projekty_start/Prompty/prawo.txt
- D:/projekty_start/Prompty/Platnosci.md
- D:/projekty_start/Prompty/integracjaPrompt.md

## Źródła oficjalne do ponownej weryfikacji w dniu wykonania

- Google CMP dla EOG/UK/Szwajcarii: https://support.google.com/adsense/answer/13554020?hl=en-GB
- Google AdMob UMP/Privacy: https://developers.google.com/admob/android/privacy
- Google AdMob test ads: https://developers.google.com/admob/android/test-ads
- Google AdMob app-ads.txt: https://support.google.com/admob/answer/9363762?hl=en
- Google Play target API: https://support.google.com/googleplay/android-developer/answer/11926878?hl=en
- Google Play Data safety: https://support.google.com/googleplay/android-developer/answer/10787469?hl=en
- Google Play User Data/account deletion: https://support.google.com/googleplay/android-developer/answer/10144311?hl=en
- Microsoft Store — publikacja: https://learn.microsoft.com/windows/apps/package-and-deploy/publish-first-app
- Microsoft Store — MSIX submission: https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/create-app-submission
