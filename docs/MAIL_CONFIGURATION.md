# Konfiguracja poczty

W repozytorium nie zapisujemy hasła SMTP. Formularz kontaktowy w wersji demo domyślnie
zapisuje wyłącznie zdarzenie w logu i nie wysyła poczty (`MAIL_ENABLED=false`). Po podaniu
pełnych sekretów środowiskowych AdminWeb wysyła zgłoszenie przez SMTP; przy błędzie zwraca
503 i nie udaje dostarczenia wiadomości. Limit formularza pozostaje aktywny.

Jeśli wysyłka zostanie zatwierdzona, skonfiguruj ją poza repozytorium przez sekrety środowiska:

```text
Mail__Host=ssl0.ovh.net
Mail__Port=465
Mail__UseSsl=true
Mail__Username=biuro@gbcom.pl
Mail__Password=<sekret poza repozytorium>
Mail__From=biuro@gbcom.pl
Mail__ContactRecipient=<adres odbiorczy poza repozytorium>
```

Wariant produkcyjny Compose i przykłady środowiska VPS przekazują te same zmienne `MAIL_*`.
Przed aktywacją należy dodać kolejkę, retencję logów, obsługę błędów i test adresu docelowego.
Nie używaj danych z `Prompty/Mail.txt` jako hasła produkcyjnego; sekret
oznaczony w tym pliku jako unieważniony musi zostać wygenerowany ponownie poza repozytorium.
