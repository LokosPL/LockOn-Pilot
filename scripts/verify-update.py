"""Verify the single-app installer: only a sanitized embedded engine may ship."""
import pathlib, json, hashlib, re
from importlib.machinery import SourceFileLoader
m=SourceFileLoader('legacy_engine',str(pathlib.Path(__file__).with_name('legacy-engine.py'))).load_module()
setup=pathlib.Path('LockOn-Pilot-Setup.exe').read_bytes()
app=pathlib.Path('LockOn Pilot.exe').read_bytes()
safe=pathlib.Path('GSM_VAPE.exe').read_bytes()
assert m.sha(safe)=='ae4c937dc8ca349ef7e9bd53bde9473b54ed3de607ef64c63b378024754d1146','Unexpected sanitized engine'
assert app.count(safe)==1,'Sanitized engine must be embedded exactly once'
payload=m.unpack_solid(setup)
items=list(m.pe_members(payload))
assert any(m.sha(x)==m.sha(app) for x in items),'Application missing from installer'
assert not any(m.sha(x)==m.ENGINE_SHA for x in items),'Original engine unexpectedly included'
assert payload.count(app)==1 and payload.count(safe)==1,'Separate engine unexpectedly included'
for data in [safe,app,payload]:
    assert b'GOCSPX-' not in data and 'GOCSPX-'.encode('utf-16le') not in data,'OAuth credential marker present'
    assert b'LockOn.NoGoogleData\0' in data,'Sanitized resource absent'
version=re.search(r'AssemblyVersion\("(\d+\.\d+\.\d+)\.',pathlib.Path('Program.cs').read_text()).group(1)
meta=dict(wersja=version,sha256=hashlib.sha256(setup).hexdigest(),rozmiar=len(setup),opis='Hotfix Telefactory: poprawiony wybór i odczyt pliku wypłat ODS, wklejanie ścieżki oraz przeciąganie pliku. Czytelny komunikat błędu bez utraty dotychczasowych rozliczeń.',pilne=False)
pathlib.Path('wersja.json').write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding='utf-8')
print('Verified full installer and sanitized embedded engine',version)
