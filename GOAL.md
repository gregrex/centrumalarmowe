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

Przed zmianą przeczytaj AGENTS.md, README, logi managera i istniejące testy. Informacje o historii Git zapewnia kierownik; nie uruchamiaj poleceń Git. Jeśli aktualny kod przeczy temu skrótowi, zachowaj dowody i zgłoś rozbieżność.

## Kryteria ukończenia

1. Cel został osiągnięty na podstawie zmienionych plików i zapisanych dowodów.
2. Uruchom testy i usługi projektu przez normalne Docker/Compose hosta, jeśli to właściwa konfiguracja. Codex pracuje w sesji hosta; nie uruchamiaj go w osobnym kontenerze. Dla aplikacji mobilnej użyj emulatora hosta; jeśli go brak, zapisz blokadę. Nie deklaruj nieuruchomionego testu.
3. Zapisz zmienione ścieżki, komendy walidacji, wyniki i ograniczenia w logach managera. Nie wykonuj poleceń ani czynności Git; repozytorium obsługuje kierownik.
4. Zapisuj status i historię prac w logach managera. Nie wykonuj żadnych operacji Git; Git obsługuje wyłącznie kierownik.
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
Uruchomienie Codexa: `startAMDcodex.ps1` albo `startRTXcodex.ps1`; skrypty korzystają z lokalnego profilu Strata i bieżącego CODEX_HOME właściciela, a YOLO dotyczy tej sesji hosta. Sesje mogą startować równolegle także z tego samego katalogu; skrypty nie tworzą blokad globalnych ani projektowych, a właściciel koordynuje równoległą pracę. Pracuj wyłącznie nad tym projektem i zachowaj cudze/istniejące zmiany.
Logi produktu i sesji zapisuj poza repozytorium: bezpośrednio w folderze Sprawy projektu i Sesje projektu pod D:\AI-Management\kierownik. Nie zapisuj sekretów. Użyj dokładnego ID bieżącej sesji Codex.
GOAL.md i skrypty startowe są plikami portfolio w katalogu projektu. Zachowaj je w repozytorium jako pliki projektu i uruchamiaj wybrany skrypt AMD/RTX; nie używaj centralnego workera kontenerowego.

## Komunikacja i historia

Prowadź `status.md` i `changes.md` w D:\AI-Management\kierownik\Sprawy\centrumalarmowe-cecb5941 oraz oddzielny plik Markdown dla każdego pytania w `questions`. Każde pytanie ma unikalny ID, projekt, worker/model, dokładne ID sesji, stan, treść, opcje, rekomendację i dowód. Odpowiedź kierownika trafia do osobnego `<ID>.answer.md`. Przy wznowieniu użyj wyłącznie dokładnego ID sesji; przeczytaj status, zmiany i odpowiedzi na pytania tej sesji. Zachowuj historię.
## Kolejność rozwoju i aktualizacja celu po pracy workera

1. Najpierw doprowadź do poprawnego działania warstwę funkcjonalną: reguły domenowe, dane, API/integracje, przepływy użytkownika, błędy i stabilność. Zbuduj minimalny interfejs potrzebny do przejścia funkcji end-to-end i odbioru testami; nie poleruj jeszcze grafiki ani UX.
2. Po przejściu funkcjonalnych kryteriów i zapisaniu dowodów przejdź do warstwy graficznej oraz UI/UX: układ, styl, responsywność, dostępność, zrozumiałość i dopracowanie interakcji. Zweryfikuj tę warstwę osobnymi kryteriami i testami właściwymi dla projektu.
3. Po otrzymaniu raportu lokalnego workera z potwierdzonymi zmianami zaktualizuj ten plik append-only: dopisz datę, worker/model i ID sesji, dostarczone zachowanie, zmienione pliki/commit, komendy i wyniki walidacji, ograniczenia oraz następny osiągalny cel. Zachowaj historię i pierwotny zakres produktu; zamknięcie najbliższego celu nie oznacza ukończenia całego produktu.
4. Wskaż bieżący etap (funkcjonalny albo wizualny/UI/UX) oraz kryteria jego odbioru. Przejdź do warstwy wizualnej dopiero po odbiorze funkcjonalnym. Nie usuwaj istniejących kryteriów ani nie zastępuj ich samą dokumentacją.

## Dyrektywa kierownika — Git wyłącznie po stronie kierownika

Lokalny agent nie wykonuje żadnych poleceń ani czynności Git. Nie odczytuje statusu, diffów, historii ani gałęzi i nie wykonuje fetch, checkout, stage, commit, pull, merge, push, reset ani clean. Raportuje do logów `Sprawy` tylko zmienione ścieżki, komendy walidacji, wyniki i ograniczenia. Wszystkie odczyty i operacje Git wykonuje kierownik. Ta dyrektywa zastępuje wcześniejsze wzmianki w tym Goal o użyciu Git przez workera.


## Godzinny przegląd odpowiedzi kierownika i publikacja VPS

Na początku sesji/wznowienia oraz co najmniej raz na godzinę podczas aktywnej sesji sprawdzaj właściwą sprawę projektu w `D:\AI-Management\kierownik\Sprawy\<id-projektu>`: nowe pliki `.answer.md` powiązane z wcześniej zgłoszonymi pytaniami, nowe pliki dyrektyw kierownika oraz zmiany `status.md`. Sprawdzaj ID pytania i projekt; nie stosuj odpowiedzi z innego projektu. Po każdym przeglądzie zapisz w `changes.md` czas, wykryte odpowiedzi/dyrektywy albo `brak nowych`, i postępuj według odpowiedzi. Zachowuj historię. Jeśli decyzja blokuje tylko część prac, wstrzymaj tę część i kontynuuj pozostałe dozwolone zadania.

Po ukończeniu pracy funkcjonalnej, następnie UI/UX, i zaliczeniu walidacji, wykonaj publikację na przypisany VPS przez SSH, używając istniejącego lokalnego, bezpiecznego mechanizmu poświadczeń. Stała zgoda kierownika: publikacja przez SSH na przypisany VPS jest wymagana po spełnieniu kryteriów projektu; osobna zgoda dla każdego wdrożenia nie jest potrzebna. Ta dyrektywa zastępuje wcześniejszy wymóg odrębnej zgody na samo wdrożenie. Zachowaj istniejące bramki jakości, legal, prywatności i bezpieczeństwa, wymagaj znanego hosta/ścieżki, backupu i sprawdzonego rollbacku; zgoda nie pozwala zgadywać celu. Odczytaj wcześniej zatwierdzone parametry z dokumentacji projektu i `D:\Projects\Prompty`; nie zapisuj ani nie ujawniaj kodów/sekretów w Goal, logach lub konsoli. Rejestruj cel/wersję, komendy bez sekretów, wynik kontroli zdrowia i procedurę rollbacku. Jeśli brakuje zatwierdzonego hosta, ścieżki, konta/klucza dostępnego lokalnie lub rollbacku, zgłoś pytanie kierownikowi i kontynuuj lokalne prace — nie zgaduj celu ani danych.

Repozytoryjne GitHub Actions są wyłączone przez kierownika. Agent nie włącza, nie zmienia, nie uruchamia ani nie wyłącza workflowów. Agent nie uruchamia, nie włącza, nie zmienia ani nie wyłącza workflowów i nie wykonuje żadnych poleceń/czynności Git; wszystkie działania Git i ustawienia repozytorium pozostają po stronie kierownika.