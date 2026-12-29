# Publikuje zbudowany LockOn-Pilot-Setup.exe w gałęzi „aktualizacje”. Użycie: bash publikuj.sh "Opis zmian" [pilne]
set -e; cd "$(dirname "$0")"; V=$(grep -oP 'AssemblyVersion\("\K\d+\.\d+\.\d+' Program.cs); R=${REPO_DIR:-../lockon-pilot}
git -C "$R" checkout -q aktualizacje && git -C "$R" pull -q --ff-only
cp LockOn-Pilot-Setup.exe "$R/"; python3 - "$R" "$V" "$1" "${2:-}" <<'P'
import json,hashlib,sys
r,v,opis,p=sys.argv[1:5]; d=open(r+'/LockOn-Pilot-Setup.exe','rb').read()
json.dump({"wersja":v,"sha256":hashlib.sha256(d).hexdigest(),"rozmiar":len(d),"opis":opis,"pilne":p=="pilne"},open(r+'/wersja.json','w',encoding='utf-8'),ensure_ascii=False,indent=2)
P
git -C "$R" add -- LockOn-Pilot-Setup.exe wersja.json && git -C "$R" commit -qm "Wersja $V" && git -C "$R" push -q origin aktualizacje && echo "Opublikowano $V"
