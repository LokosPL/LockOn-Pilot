# LockOn Pilot

LockON Pilot to aplikacja desktopowa Windows (C#/.NET Framework 4.7.2, WinForms). Główne okno, system aktualizacji, zasoby i instalator są w repozytorium. Silnik z przekazanego archiwum jest binarną zależnością; jego źródła nie były w archiwum. Od 6.3.0 silnik jest umieszczony w pliku LockOn Pilot.exe po usunięciu wbudowanej konfiguracji OAuth. Oryginał nie jest śledzony przez Git ani publikowany w nowym pakiecie.

## Instalacja (Windows)

1. [Pobierz pełny instalator](https://raw.githubusercontent.com/LokosPL/LockOn-Pilot/aktualizacje/LockOn-Pilot-Setup.exe).
2. Uruchom pobrany plik LockOn-Pilot-Setup.exe i zakończ instalację; program instaluje się dla bieżącego użytkownika bez praw administratora. Wymaga .NET Framework 4.7.2 lub nowszego.
3. Uruchom skrót LockON Pilot. Nie potrzebujesz osobnego GSM_VAPE.exe.
4. Aktualizacje: Ustawienia → Program → Sprawdź aktualizacje (lub automatycznie po schowaniu programu). Ten sam instalator nadaje się do pierwszej instalacji i aktualizacji.

Google jest opcjonalny. Nowe instalacje: w Ustawienia → Konto Google kliknij **Wczytaj konfigurację Google (JSON)** i wybierz firmowy plik klienta OAuth typu aplikacja komputerowa (Desktop), otrzymany prywatnie od administratora projektu Google. Następnie kliknij Połącz z Google. Konfiguracja pozostaje lokalna i nie jest publikowana. Nie przesyłaj plików konfiguracji ani tokenów do repozytorium. Wcześniejsza lokalna konfiguracja konta jest zachowywana przy aktualizacji; w razie potrzeby ponownie wczytaj plik JSON. Praca na lokalnych arkuszach i Telefactory nie wymaga połączenia Google.

## Budowanie

Na Linuxie: `mono-devel`, `binutils-mingw-w64-x86-64`, `gcc`, `nsis`. Uruchom `python3 scripts/legacy-engine.py` (lub `--source /ścieżka/GSM_VAPE.exe` z zaufanym oryginałem), aby przygotować oczyszczoną zależność, następnie `bash wydanie.sh`. Zależność do kompilacji pobierana jest z istniejącego, przypiętego instalatora i weryfikowana sumą; wyłącznie oczyszczona wersja trafia do zasobu aplikacji. Budowanie bez prawidłowej sumy kontrolnej oczyszczonego silnika jest blokowane. GitHub Actions weryfikuje logikę rozliczeń, testuje czystą instalację i aktualizację na Windows, po czym publikuje instalator w gałęzi `aktualizacje` wraz z wersją i sumą kontrolną. Nie umieszczaj oryginalnego silnika, dokumentów wypłat, ustawień ani danych logowania w repozytorium.

## Rozliczenia Telefactory – 6.3.1

Przycisk **Telefactory** nad Ustawieniami w menu otwiera zintegrowaną zakładkę głównego okna (Ctrl+4). Wybierz oryginalny plik wypłat ODS przyciskiem, wklej jego pełną ścieżkę i kliknij **Wczytaj ze ścieżki** albo przeciągnij plik na pole ścieżki. Dopiero po pomyślnym wczytaniu dodaj wiele zestawień ODS, których nazwa zawiera datę i imię lub imiona pracowników. Program wyszukuje `TELEFAKTORY`, `TELEFACTORY`, `TELEFAKTOR` i `TELEFACTOR` niezależnie od wielkości liter, pozycji oznaczenia w opisie, odstępów ODS i wcześniejszych wierszy „Suma”, dla gotówki i karty. Koszt zakupu wpisuje się bezpośrednio w tabeli. Prowizja to 10% marży, zaokrąglona do grosza na telefon. W razie straty lub brakujących kosztów zapis jest zablokowany (wymaga uzgodnienia zasad). Zapisuje kopię ODS z poprawionym utargiem i premią 3%, wierszem prowizji pod wypłatami i arkuszem szczegółowym Telefactory. Nie zmienia dokumentów wejściowych; powtórny eksport wykonaj na oryginalnym pliku wypłat. Działa lokalnie bez przesyłania danych.

Obsługiwany jest dostarczony układ ODS: raport z gotówką A/B, kartą H/I, dziennym utargiem H/I; wypłaty z datami w A3:A34, dwoma pracownikami, utargami G/K, sumami w 35 i wypłatami w 38. Inne układy i XLSX nie są jeszcze obsługiwane. Próg 3% jest opcjonalny: przy braku progu użytkownik potwierdza dotychczasową kwalifikację, a pusty/zerowy utarg pozostaje niekwalifikowany. Gdy próg jest podany, skorygowany uprzednio kwalifikowany utarg musi go przekroczyć. Wspólne zmiany rozpoznają nagłówki takie jak „Ala 9-14” i „Olek 14-19” niezależnie w gotówce i karcie. Utarg pracownika jest sumą kwot w jego sekcji (euro wg kursu 4,2 z obsługiwanego szablonu); suma pracowników musi odpowiadać dziennemu utargowi. Podstawą korekty jest utarg wpisany w wypłatach. Jeżeli jest równy pełnemu utargowi raportu lub niższy o mniej niż cena najtańszego telefonu, program odejmuje pełną sumę telefonów (zakładając brak równoważących dopłat). Gdy wpisana kwota odpowiada pełnemu utargowi po odjęciu telefonów, nie odejmuje ich ponownie. Przy większej, niejednoznacznej różnicy należy wpisać faktyczną kwotę jeszcze do odjęcia (0, gdy już odjęto wszystkie). Automatyczne kwoty również można skorygować; program sprawdza górne i dolne granice. Dni bez telefonów nie są wyświetlane w korektach ani zmieniane w wypłatach. Telefony i korekta są widoczne jednocześnie, bez przełączania podzakładek. Nie zgaduje pracownika przy braku nagłówków. Dane pozostają w zakładce podczas nawigacji, lecz nie są zapamiętywane po zakończeniu programu; automatyczna aktualizacja czeka na zapis lub wyczyszczenie rozliczeń.

## Historia źródeł

Odtworzono projekt z przekazanego archiwum źródłowego 6.1.0. Instalator produkcyjny wcześniej był w wersji 6.1.1; nowy kod zawiera własne usprawnienia buforowania i przełączania ekranów, a nie gwarantowaną kopię zmian 6.1.1.



