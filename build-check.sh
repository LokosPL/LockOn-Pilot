#!/bin/bash
# Local build of the application shell only. The original engine is a local dependency.
set -euo pipefail
cd "$(dirname "$0")"
if [ ! -f GSM_VAPE.exe ]; then echo 'Nie znaleziono lokalnej zależności GSM_VAPE.exe. Nie dodawaj jej do publicznego repozytorium.' >&2; exit 1; fi
mcs -langversion:7 -sdk:4.7.2 -r:System.Xml.Linq -r:System.IO.Compression -r:System.IO.Compression.FileSystem -out:/tmp/telefactory-tests.exe Telefactory.cs tests/TelefactoryTests.cs
mono /tmp/telefactory-tests.exe
bash wydanie.sh --app-only
