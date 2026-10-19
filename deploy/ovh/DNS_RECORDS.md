# Obowiązkowe rekordy DNS dla uzgodnionej domeny

> Projekt `112 Centrum Alarmowe` nie jest jeszcze potwierdzony jako wdrożony produkcyjnie.
> Przed zmianą DNS potwierdź właściciela strefy i docelową domenę. Poniższy wariant używa
> domeny `centrumalarmowe.gbcom.pl` oraz serwera `51.38.129.135`.

```text
Typ | Nazwa                              | Cel / Wartość | TTL
----------------------------------------------------------------
A   | centrumalarmowe.gbcom.pl           | 51.38.129.135 | 300
```

## Tymczasowe Adresy Dostępne Natychmiast (przed propagacją DNS)

- **Landing / Web App**: `https://centrumalarmowe.51.38.129.135.sslip.io`
- **Backend API Health**: `https://centrumalarmowe.51.38.129.135.sslip.io/health`

## Produkcyjne Adresy (obecnie odpowiadające starej publikacji)

- **Landing / Web App**: `https://centrumalarmowe.gbcom.pl`
- **Backend API Health**: `https://centrumalarmowe.gbcom.pl/health`
