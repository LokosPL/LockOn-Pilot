"""Use the already distributed, pinned 6.1.1 installer as a local build dependency only.
The legacy engine is never committed, logged, or included in an update-only package.
"""
import hashlib
import lzma
import pathlib
import struct
import urllib.request

PIN = 'https://raw.githubusercontent.com/LokosPL/LockOn-Pilot/24525d36738bb1e654adf735ae564cbd3e06c15a/LockOn-Pilot-Setup.exe'
SETUP_SHA = '48dbea2c8083f8e30d7ebb638f70e6632cba64f8ad44e789cb8eba9c6f973871'
ENGINE_SHA = '0bbdce7e111bf3dcb637b6e9bc785c49f5d3fbe57757d59b5b59d0f7821fdd4e'

def sha(data): return hashlib.sha256(data).hexdigest()

def unpack_solid(data):
    start = data.find(b'\xef\xbe\xad\xdeNullsoftInst') - 4
    if start < 0: raise ValueError('NSIS header missing')
    p = start + 28
    prop = data[p]
    filters = [{'id': lzma.FILTER_LZMA1,'dict_size':struct.unpack_from('<I',data,p+1)[0], 'lc':prop%9, 'lp':(prop//9)%5, 'pb':prop//45}]
    decoder = lzma.LZMADecompressor(format=lzma.FORMAT_RAW,filters=filters)
    out = decoder.decompress(data[p+5:], max_length=32*1024*1024)
    if not decoder.eof: raise ValueError('Truncated or unsupported NSIS payload')
    return out

def pe_members(data):
    pos=0
    while True:
        start=data.find(b'MZ',pos)
        if start<0:break
        pos=start+2
        if start<4 or start+64>len(data):continue
        pe=struct.unpack_from('<I',data,start+60)[0]
        if pe>1024 or data[start+pe:start+pe+4]!=b'PE\0\0':continue
        size=struct.unpack_from('<I',data,start-4)[0]
        if size<1024 or start+size>len(data):continue
        yield data[start:start+size]

if __name__ == '__main__':
    with urllib.request.urlopen(PIN,timeout=60) as response: data=response.read(2*1024*1024)
    if sha(data)!=SETUP_SHA: raise ValueError('Unexpected base installer hash')
    candidates=[b for b in pe_members(unpack_solid(data)) if sha(b)==ENGINE_SHA]
    if len(candidates)!=1: raise ValueError('Legacy engine not found or ambiguous')
    pathlib.Path('GSM_VAPE.exe').write_bytes(candidates[0]); print('Pinned local build dependency verified.')
