# Webowy dashboard operacyjny

## Cel

`Alarm112.AdminWeb` udostępnia pełnoekranowy, responsywny widok dyspozytorski pod ścieżką `/ops`. Nie jest portem silnika Stride: to osobny klient przeglądarkowy korzystający z tego samego hosta .NET 10 i przygotowany do podłączenia do tych samych kontraktów API/SignalR.

## Aktualny zakres

- mapa miasta z pozycjami zgłoszeń i jednostek;
- kolejka trzech zgłoszeń, cztery jednostki, ETA oraz trasy do aktualnie wybranego incydentu;
- dolny pasek decyzji: medycy, straż, policja i eskalacja;
- ustawienia przeglądarkowe: skala fontów, gęstość paneli i pełny ekran;
- dane demonstracyjne przez `GET /api/ops/dashboard`.

## Uruchomienie

```powershell
.\tools\run-local.ps1
```

Następnie otwórz `http://localhost:5081/ops`.

## Następny krok integracyjny

Zastąpić dane demonstracyjne adapterem `SessionNetworkClient`/SignalR: lista incydentów, pozycje jednostek i efekty akcji w dolnym pasku muszą pochodzić z wybranej sesji, z zachowaniem idempotencji `CorrelationId`.
