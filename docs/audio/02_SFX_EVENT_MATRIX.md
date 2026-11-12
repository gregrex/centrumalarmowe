# SFX Event Matrix

## Krytyczne
- nowy incydent czerwony -> krótki alarm 3-tonowy + wibracja,
- utrata roli gracza -> ostrzejszy alert systemowy,
- przejęcie przez bota -> miękki alert informacyjny,
- blackout -> niski puls + szum zakłóceń,
- naruszenie SLA (termin najpilniejszego zgłoszenia minął) -> alarm SLA + wibracja,
- zdarzenie masowe -> warstwa muzyczna crisis.

## Informacyjne
- nowy średni incydent,
- przyjazd jednostki,
- domknięcie incydentu,
- wzrost obciążenia systemu,
- powrót najpilniejszego zgłoszenia w termin SLA -> miękki sygnał potwierdzenia,
- wezwanie wspólnej akcji -> alert w drugim slocie stacku (ACK nigdy nie zagłusza alarmu krytycznego, docs/audio/05).
