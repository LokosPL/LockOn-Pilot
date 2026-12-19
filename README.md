# Aktualizacje LockOn Pilot

Zainstalowane programy co 3 godziny czytają `wersja.json` z tej gałęzi i pobierają `LockOn-Pilot-Setup.exe`.
Instalator jest uruchamiany tylko wtedy, gdy jego suma SHA-256 zgadza się z `wersja.json`.

Nie zmieniaj nazw plików. Aby wycofać wersję, przywróć poprzedni `wersja.json` razem z poprzednim instalatorem.
