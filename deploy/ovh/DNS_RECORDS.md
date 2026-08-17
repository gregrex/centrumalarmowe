# Obowiązkowe Rekordy DNS OVH (Strefa gbcom.pl)

> Projekt `112 Centrum Alarmowe` został wdrożony na wybranym serwerze **SERVER_2 (`51.38.129.135`)**.
> Dodaj poniższe rekordy A w panelu OVH DNS dla strefy `gbcom.pl`:

```text
Typ | Subdomena                    | Cel / Wartość      | TTL
----------------------------------------------------------------
A   | centrumalarmowe               | 51.38.129.135       | 300
A   | api.centrumalarmowe           | 51.38.129.135       | 300
```

## Tymczasowe Adresy Dostępne Natychmiast (przed propagacją DNS)

- **Landing / Web App**: `https://centrumalarmowe.51.38.129.135.sslip.io`
- **Backend API Health**: `https://api.centrumalarmowe.51.38.129.135.sslip.io/health`

## Produkcyjne Adresy (po dodaniu wpisów w OVH)

- **Landing / Web App**: `https://centrumalarmowe.gbcom.pl`
- **Backend API Health**: `https://api.centrumalarmowe.gbcom.pl/health`
