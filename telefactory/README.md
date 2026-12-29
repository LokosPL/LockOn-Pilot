# LockON – Rozliczenia Telefactory (moduł niezależny, 0.1)

Narzędzie Windows do rozliczeń sprzedaży Telefactory na podstawie dziennych zestawień ODS i istniejącego miesięcznego pliku wypłat. Działa lokalnie, bez połączenia z Internetem; nie przesyła danych pracowników ani IMEI. Nie zmienia instalatora ani mechanizmu aktualizacji LockOn Pilot.

## Uruchomienie

1. Pobierz folder `telefactory` z GitHuba (np. ZIP całej gałęzi). Rozpakuj.
2. Zainstaluj Python 3.10+ z Tcl/Tk (standardowy instalator Windows).
3. Uruchom `Uruchom.bat` lub `python app.py` w tym folderze.
4. Wybierz oryginalny plik wypłat ODS. Wczytaj dowolną liczbę zestawień ODS, nazwanych np. `28.12.2026 Punkt Aleksander.ods` (imię musi odpowiadać nagłówkowi w wypłatach).
5. Kliknij dwukrotnie pozycję i uzupełnij cenę zakupu. Sprawdź próg dzienny 3%: jeśli go nie podasz, aplikacja zachowa wcześniejszą kwalifikację wynikającą z wpisanego utargu, więc sprawdź ręcznie dni blisko progu. Pusty/zerowy utarg pozostaje niekwalifikowany. Gdy próg jest podany, skorygowany utarg musi go przekroczyć, aby zachować premię.
6. Zapisz kopię ODS. Otwórz ją w LibreOffice Calc i sprawdź wyniki przed wypłatą.

## Działanie i zakres

- Szuka TELEFAKTORY / TELEFACTORY bez rozróżnienia wielkości liter w opisach gotówkowych i kartowych; cena jest brana z sąsiedniej kolumny GSM.
- Dzienny utarg pomniejsza o cenę sprzedaży, a prowizję liczy jako 10% marży, zaokrąglając każdą prowizję do grosza. Brak ceny lub sprzedaż ze stratą blokuje eksport (wymaga uzgodnienia zasad).
- Weryfikuje datę, pracownika i zgodność kwoty z dotychczasowym utargiem. Nie odejmuje ponownie sprzedaży, jeśli utarg już odpowiada skorygowanemu. Blokuje ponowny import tego samego dnia/pracownika oraz powtórzone IMEI w eksporcie.
- Zachowuje dotychczasowe formuły premii, serwisów i godzin, dokłada pod wypłatami wiersz prowizji oraz oddzielny arkusz `Telefactory` z wyliczeniami każdego telefonu. Nie nadpisuje oryginalnych plików. Ponowne przeliczenie wykonuj zawsze na oryginalnym pliku wypłat.
- Obsługiwany jest konkretny układ ODS: raport z gotówką w A/B, kartą H/I, dziennym utargiem w H/I; wypłaty z datami w A3:A34, dwoma pracownikami i utargami G/K, sumą w wierszu 35 i wypłatami w wierszu 38. Inne układy oraz XLSX nie są obsługiwane w tej wersji. Brak zapamiętywania kosztów między sesjami.
- Przy plikach z kilkoma pracownikami jednego dnia używaj oddzielnych zestawień przypisanych konkretnym osobom. Nie rozdziela automatycznie wspólnych utargów; rozbieżności blokują zapis.

## Testy

`python -m unittest -v test_telefactory.py` uruchamia testy bez danych pracowników. Testy integracyjne modułu wykonano również lokalnie na przekazanych wzorach; nie są publikowane w repozytorium.
