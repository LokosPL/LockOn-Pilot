# Buduje LockOn Pilot.exe i LockOn-Pilot-Setup.exe. Wymaga: mono-complete, binutils-mingw-w64-x86-64, gcc, nsis. Numer wersji: Program.cs i app.rc.
set -e; cd "$(dirname "$0")"; V=$(grep -oP 'AssemblyVersion\("\K\d+\.\d+\.\d+' Program.cs)
# Never accidentally embed the original OAuth client from an unsanitized local binary.
if [ ! -f GSM_VAPE.exe ] || [ "$(sha256sum GSM_VAPE.exe | cut -d' ' -f1)" != "ae4c937dc8ca349ef7e9bd53bde9473b54ed3de607ef64c63b378024754d1146" ]; then
  echo "Najpierw uruchom python3 scripts/legacy-engine.py (oczyszczona zależność)." >&2; exit 1
fi
x86_64-w64-mingw32-windres --preprocessor=gcc --preprocessor-arg=-E --preprocessor-arg=-xc --preprocessor-arg=-DRC_INVOKED -O res app.rc app.res
mcs -sdk:4.7.2 -langversion:7 -target:winexe -platform:anycpu32bitpreferred -optimize+ -win32res:app.res -resource:logo256.png,LockOn5.logo256.png -resource:app.ico,LockOn5.app.ico -resource:GSM_VAPE.exe,LockOn5.Engine -r:GSM_VAPE.exe -r:System.Windows.Forms -r:System.Drawing -r:System.Xml.Linq -r:System.Web.Extensions -r:System.IO.Compression -r:System.IO.Compression.FileSystem -r:System.Net.Http -r:System.Core -out:"LockOn Pilot.exe" *.cs
if [ "${1:-}" = "--app-only" ]; then echo "Gotowe: LockOn Pilot.exe $V"; exit 0; fi
makensis -V2 -INPUTCHARSET UTF8 -DVER=$V setup.nsi
echo "Gotowe: LockOn-Pilot-Setup.exe $V (pełny instalator i aktualizacja)"
