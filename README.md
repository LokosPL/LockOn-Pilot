# LockOn Pilot

Oryginalny projekt aplikacji desktopowej LockOn Pilot (C#/.NET Framework 4.7.2, WinForms). Główne okno, system aktualizacji, zasoby i instalator są w repozytorium. `GSM_VAPE.exe` to dotychczasowy, niezmieniony silnik binarny; jego źródła nie były w przekazanym archiwum. Nie jest śledzony przez Git: skanowanie wykryło w nim dane OAuth Google. Nie publikuj go ani nowego instalatora zawierającego te dane przed rozwiązaniem problemu. Program weryfikuje sumę SHA-256 silnika przed startem.

## Budowanie

Na Linuxie: `mono-devel`, `binutils-mingw-w64-x86-64`, `gcc`, `nsis`. Uruchom `bash wydanie.sh`. Po dostarczeniu bezpiecznej zależności `GSM_VAPE.exe` można zbudować instalator. GitHub Actions weryfikuje logikę rozliczeń, buduje pakiet `--update-only` bez silnika OAuth i testuje aktualizację na Windows. Opcja `bash wydanie.sh --app-only` buduje wyłącznie powłokę programu. Pakiet aktualizacyjny wymaga zgodnego, już zainstalowanego silnika 6.1.1; nie nadaje się do świeżej instalacji. Zależność do kompilacji pobierana jest z istniejącego, przypiętego instalatora i weryfikowana sumą; nie jest częścią nowego pakietu. Przed opublikowaniem przetestuj instalację i działanie na Windows, w tym aktualizację istniejącej wersji. Gałąź `aktualizacje` jest kanałem dystrybucji; program pobiera z niej `wersja.json` i instalator. Publikacja wymaga zgodnej sumy SHA-256, rozmiaru i numeru wersji. Wydanie aktualizacyjne bez silnika może zostać opublikowane po udanym teście na Windows; nie publikuj pełnego instalatora zawierającego dotychczasowe dane OAuth. Nie umieszczaj dokumentów wypłat, ustawień ani danych logowania w repozytorium.

## Rozliczenia Telefactory – 6.2.1

Przycisk **Telefactory** w menu otwiera okno w istniejącej aplikacji. Wybierz oryginalny plik wypłat ODS i wiele zestawień ODS, których nazwa zawiera datę i jedno imię pracownika. Program wyszukuje `TELEFAKTORY`, `TELEFACTORY`, `TELEFAKTOR` i `TELEFACTOR` niezależnie od wielkości liter, pozycji oznaczenia w opisie, odstępów ODS i wcześniejszych wierszy „Suma”, dla gotówki i karty. Dwuklik pozycji umożliwia wpisanie kosztu zakupu. Prowizja to 10% marży, zaokrąglona do grosza na telefon. W razie straty lub brakujących kosztów zapis jest zablokowany (wymaga uzgodnienia zasad). Zapisuje kopię ODS z poprawionym utargiem i premią 3%, wierszem prowizji pod wypłatami i arkuszem szczegółowym Telefactory. Nie zmienia dokumentów wejściowych; powtórny eksport wykonaj na oryginalnym pliku wypłat. Działa lokalnie bez przesyłania danych.

Obsługiwany jest dostarczony układ ODS: raport z gotówką A/B, kartą H/I, dziennym utargiem H/I; wypłaty z datami w A3:A34, dwoma pracownikami, utargami G/K, sumami w 35 i wypłatami w 38. Inne układy i XLSX nie są jeszcze obsługiwane. Próg 3% jest opcjonalny: przy braku progu użytkownik potwierdza dotychczasową kwalifikację, a pusty/zerowy utarg pozostaje niekwalifikowany. Gdy próg jest podany, skorygowany uprzednio kwalifikowany utarg musi go przekroczyć. Wspólne utargi kilku pracowników wymagają ręcznej weryfikacji. Koszty w bieżącym oknie nie są zapamiętywane po jego zamknięciu.

## Historia źródeł

Odtworzono projekt z przekazanego archiwum źródłowego 6.1.0. Instalator produkcyjny wcześniej był w wersji 6.1.1; nowy kod zawiera własne usprawnienia buforowania i przełączania ekranów, a nie gwarantowaną kopię zmian 6.1.1.
