# Report Room Polish and Demo Final Flow

## Report Room
Pół-statyczna scena 2D po misji z:
- stolikiem raportowym,
- ścianą monitorów,
- mapą miasta w tle,
- reward reveal,
- statusem miasta,
- gwiazdkami i odznakami.

## Wiersze SLA w scenie raportu (v61)
- Panel `PODSUMOWANIE DYZURU` (`client-stride/Alarm112.Windows/StrideHudRenderSystem.cs:570-588`) pokazuje wiersze `RoundReportModel.MetricLines`: przy zerze naruszen `SLA: 0 naruszen - pelne punkty`, przy naruszeniu `SLA: N <odmiana> (-X pkt)` i wiersz limitu `Limit SLA L zachowany - max 2 gwiazdki` albo `Limit SLA L przekroczony - 1 gwiazdka`.
- Licznik i kara nie sa liczone ponownie po stronie klienta: przychodza z raportu serwera (metryka `metric.incidents.sla_breaches`), a wartosc kary jest odtworzona z tego samego knoba `slaPenalty`, ktory uzyl serwer w `src/Alarm112.Application/Services/SessionReportGrader.cs:101-108`.
- Widoczna kara ma sens tylko razem z gwiazdkami: `client-stride/Alarm112.Game/Scripts/Session/RoundFlowModel.cs:233-235` bramkuje trzy gwiazdki zerem naruszen, a dwie gwiazdki progiem `MaxBreachesTwoStars`, wiec gracz widzi przyczyne utraty gwiazdki, nie tylko jej skutke.
- Szczegoly i uzasadnienie parity klient/serwer: `docs/implementation/54_SLA_REPORT_LINES_CLIENT.md`.
1. Home
2. Chapter Map
3. Mission Entry
4. Briefing
5. Readiness
6. Runtime
7. Recovery card
8. Complete or Fail
9. Report room
10. Retry / Next / Home
