# centrumalarmowe — cel workera

## Źródło i katalog roboczy

Produkt: gra edukacyjna / aplikacja. 112: Centrum Alarmowe — mobilna gra 2D coop o dyspozytorni, cztery role i boty; nie jest operacyjnym systemem służb ratowniczych.
Źródło: D:\Projects\centrumalarmowe
Katalog roboczy: D:\Projects\centrumalarmowe; lokalny Windows Codex CLI działa bezpośrednio na tym projekcie, z profilem i CODEX_HOME właściciela. Docker służy wyłącznie do testów/usług projektu, gdy wymaga tego jego dokumentacja.
Stan bazowy: branch master, HEAD 0f7f387, niezapisane pozycje właściciela przed plikami portfolio 0, upstream ahead 51, behind 0, ostatni commit 2026-11-22 — chore: synchronize workspace changes and cleanup repository state.
Rekomendowany worker: RTX — iteracyjna implementacja i szybsza pętla lokalna, model q4. Właściciel może wybrać AMD lub RTX.

## Stan, dowody i ograniczenia

Stare opisy 3D i certyfikowanej platformy szkoleniowej nie odpowiadają aktualnemu zakresowi 2D.

W tej turze sprawdzono strukturę, stan Git oraz obecność instrukcji, dokumentacji i katalogów testów. Nie uruchomiono budowy, testów Docker, emulatora, agentów ani publikacji. Wykryte ścieżki: instrukcje/dokumenty: AGENTS.md, README.md, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Web/README.md, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/README.md, _AUDYT_PORZADKOWANIA/build_api_offline/packages/dbup-core/6.1.1/README.md, _AUDYT_PORZADKOWANIA/build_api_offline/packages/microsoft.identitymodel.abstractions/8.19.2/README.md, _AUDYT_PORZADKOWANIA/build_api_offline/packages/microsoft.identitymodel.jsonwebtokens/8.19.2/README.md, _AUDYT_PORZADKOWANIA/build_api_offline/packages/microsoft.identitymodel.logging/8.19.2/README.md; manifesty: Alarm112.sln, _AUDYT_PORZADKOWANIA/build_api_offline/Alarm112.sln, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Android/Alarm112.Android.csproj, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Game/Alarm112.Game.csproj, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Stride.sln, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Web/Alarm112.Web.csproj, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.Windows/Alarm112.Windows.csproj, _AUDYT_PORZADKOWANIA/build_api_offline/client-stride/Alarm112.iOS/Alarm112.iOS.csproj; testy (nazwy/ścieżki, bez uruchomienia): _AUDYT_PORZADKOWANIA/TESTY_PO.md, _AUDYT_PORZADKOWANIA/TESTY_PRZED.md, _AUDYT_PORZADKOWANIA/TEST_CONTENT_PO.txt, _AUDYT_PORZADKOWANIA/TEST_CONTENT_PRZED.txt, _AUDYT_PORZADKOWANIA/TEST_KONTRAKTU_PO.txt, _AUDYT_PORZADKOWANIA/TEST_KONTRAKTU_PRZED.txt, _AUDYT_PORZADKOWANIA/build_api_offline/packages/coverlet.collector/6.0.4/VSTestIntegration.md, _AUDYT_PORZADKOWANIA/build_api_offline/packages/coverlet.collector/6.0.4/coverlet.collector.nuspec.

Materiały do odczytu:
- AGENTS.md
- README.md
- pelenopis.md
- plandokonczenia.md
- braki.md
- docs/
- tests/

## Najbliższy osiągalny cel

Odebrać jeden pełny dyżur w jednym mieście z 20–30 zdarzeniami

Przed zmianą przeczytaj AGENTS.md, README, aktualne statusy, historię i istniejące testy. Jeśli aktualny kod przeczy temu skrótowi, zachowaj dowody i zgłoś rozbieżność.

## Kryteria ukończenia

1. Cel został osiągnięty na podstawie zmienionych plików i zapisanych dowodów.
2. Uruchom testy i usługi projektu przez normalne Docker/Compose hosta, jeśli to właściwa konfiguracja. Codex pracuje w sesji hosta; nie uruchamiaj go w osobnym kontenerze. Dla aplikacji mobilnej użyj emulatora hosta; jeśli go brak, zapisz blokadę. Nie deklaruj nieuruchomionego testu.
3. Zapisz pliki, komendy walidacji, wyniki, ograniczenia i commit. Commituj wyłącznie własne zmiany.
4. Zapisuj status i własne zmiany w logach managera. Commituj tylko własne pliki; nie dodawaj całego repozytorium do indeksu. Przed pull/merge/push sprawdź branch i zmiany właściciela; przy konflikcie, dirty kolizji lub rozbieżnej historii zatrzymaj integrację i zapytaj kierownika. Nie używaj force-push.
5. Dla web/backend przygotuj publikację na skonfigurowanym VPS wraz z rollbackiem; nie wykonuj nieznanego skryptu wdrożeniowego z hosta. Brak zatwierdzonego celu VPS oznacza blokadę i prośbę do kierownika o dokładny cel/komendę. Dla aplikacji mobilnej użyj emulatora. Produkcja, zakup lub wysyłka danych wymagają osobnej zgody.

## Ocena opłacalności i potencjalnych zysków

- Wstępny nakład do kandydata produkcyjnego: 45–120 osobodni (około 2–6 osobomiesięcy), przy założeniu 1 doświadczonego wykonawcy pracującego 20 dni/miesiąc. Zakres ma niepewność co najmniej ±50%, pochodzi ze strukturalnej oceny portfolio z 15.11.2026 i nie uwzględnia czasu oczekiwania na umowy, sprzęt, treści, prawników ani klientów.
- Uproszczony model przychodu do sprawdzenia: sprzedaż gry lub płatne dodatki; wymaga danych o odbiorcach, cenie i retencji.
- Potencjalny zysk pieniężny: obecnie nie da się go wiarygodnie wyliczyć z dostępnych lokalnych dowodów. Nie znaleziono potwierdzonej liczby klientów, ceny, konwersji, kosztu pozyskania ani kosztu miesięcznej obsługi. Nie przedstawiaj wymyślonej kwoty jako prognozy.
- Wymagane w tej pracy: przygotować scenariusze 12-miesięczne niski/bazowy/wysoki. Koszt inwestycji = osobodni do produkcji × pełny koszt osobodnia + jednorazowe koszty uruchomienia. Zysk netto w 12 miesięcy = przychód × marża kontrybucyjna − CAC nowych klientów − koszty stałe usług/hostingu/licencji/supportu − koszt inwestycji. ROI = zysk netto / koszt inwestycji. Próg rentowności licz jako (koszt inwestycji + koszty stałe horyzontu) / (kontrybucja na płacącego klienta − CAC na nowego klienta), tylko jeśli mianownik jest dodatni. Okres zwrotu = koszt inwestycji / miesięczny zysk operacyjny po kosztach zmiennych i stałych, tylko gdy zysk jest dodatni. Podaj źródła ceny, popytu, marży, CAC, kosztów i stawki pracy; oznacz założenia, policz widełki i sensitivity. Nie wymyślaj liczb; gdy brakuje stawki właściciela, poproś kierownika lub pokaż wynik jako funkcję zmiennej. Do sensitivity można użyć wyłącznie jako zewnętrznego benchmarku 1 000–1 300 PLN netto/dzień dla senior B2B w Polsce, z rozbiciem na technologię i cytowaniem [ITDS 2025–2026](https://itds.pl/news/developer-salary-poland/). Benchmark nie jest kosztem właściciela, nie zawiera VAT ani całkowitego narzutu pracodawcy i nie wycenia designu, treści, prawników, marketingu, sprzętu ani operacji.
- Jeśli brakuje dowodów popytu lub kosztów, status opłacalności ustaw jako nierozstrzygnięty, zapisz wnioski do Sprawy projektu i zapytaj kierownika o brakujące dane. Nie kupuj usług ani nie kontaktuj klientów.
- Bramka inwestycyjna: pełną produkcję rekomenduj tylko przy dodatnim bazowym zysku netto 12m opartym na dowodach cen, popytu i kosztów. Jeśli scenariusz bazowy jest ujemny lub kluczowe dane są niepotwierdzone, nie rozszerzaj nakładu; przedstaw kierownikowi ograniczoną walidację, pivot albo wstrzymanie inwestycji. Kontynuuj wyłącznie prace, które w istniejącym zakresie redukują niepewność bez zakupów, kontaktu z klientami lub wdrożenia.

## Walidacja i stop

Kontynuuj cel do spełnienia kryteriów albo rzeczywistej blokady. Po zgłoszeniu blokady zapisz pytanie i zakończ turę. Nie nadpisuj zmian właściciela, nie stage’uj całego repo i nie dołączaj sekretów.
Uruchomienie Codexa: `startAMDcodex.ps1` albo `startRTXcodex.ps1`; skrypty korzystają z lokalnego profilu Strata i bieżącego CODEX_HOME właściciela, a YOLO dotyczy tej sesji hosta. Osobne katalogi projektów mogą uruchamiać niezależne sesje równolegle; blokada obejmuje wyłącznie ten sam projekt. Pracuj wyłącznie nad tym projektem i zachowaj cudze/istniejące zmiany.
Logi produktu i sesji zapisuj poza repozytorium: bezpośrednio w folderze Sprawy projektu i Sesje projektu pod D:\AI-Management\kierownik. Nie zapisuj sekretów. Użyj dokładnego ID bieżącej sesji Codex.
GOAL.md i skrypty startowe są plikami portfolio w katalogu projektu. Zachowaj je w repozytorium jako pliki projektu i uruchamiaj wybrany skrypt AMD/RTX; nie używaj centralnego workera kontenerowego.

## Komunikacja i historia

Prowadź `status.md` i `changes.md` w D:\AI-Management\kierownik\Sprawy\centrumalarmowe-cecb5941 oraz oddzielny plik Markdown dla każdego pytania w `questions`. Każde pytanie ma unikalny ID, projekt, worker/model, dokładne ID sesji, stan, treść, opcje, rekomendację i dowód. Odpowiedź kierownika trafia do osobnego `<ID>.answer.md`. Przy wznowieniu użyj wyłącznie dokładnego ID sesji; przeczytaj status, zmiany i odpowiedzi na pytania tej sesji. Zachowuj historię.



