"""Ensure the update package contains the compiled shell, not the legacy engine."""
import pathlib, json, hashlib, re
from importlib.machinery import SourceFileLoader
m=SourceFileLoader('legacy_engine',str(pathlib.Path(__file__).with_name('legacy-engine.py'))).load_module()
setup=pathlib.Path('LockOn-Pilot-Setup.exe').read_bytes()
app=pathlib.Path('LockOn Pilot.exe').read_bytes()
items=list(m.pe_members(m.unpack_solid(setup)))
assert any(m.sha(x)==m.sha(app) for x in items),'Application missing from update package'
assert not any(m.sha(x)==m.ENGINE_SHA for x in items),'Legacy engine unexpectedly included'
assert m.ENGINE_SHA != m.sha(app)
version=re.search(r'AssemblyVersion\("(\d+\.\d+\.\d+)\.',pathlib.Path('Program.cs').read_text()).group(1)
meta=dict(wersja=version,sha256=hashlib.sha256(setup).hexdigest(),rozmiar=len(setup),opis='Telefactory: telefony i korekty razem, tylko dni z telefonami, automatyczna korekta od utargu w wypłatach oraz edycja części odjętej wcześniej.',pilne=False)
pathlib.Path('wersja.json').write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding='utf-8');print('Verified update-only package',version)


