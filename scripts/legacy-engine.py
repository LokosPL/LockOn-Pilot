"""Prepare the verified legacy assembly with its bundled OAuth configuration removed.
The original binary and credentials are never included in the output or logged.
"""
import argparse
import hashlib
import json
import re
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

def resource_bounds(data):
    pe = struct.unpack_from('<I', data, 60)[0]
    opt = pe + 24
    if data[pe:pe+4] != b'PE\0\0' or struct.unpack_from('<H',data,opt)[0] != 0x10b:
        raise ValueError('Unexpected managed PE')
    sec = opt + struct.unpack_from('<H',data,pe+20)[0]
    sections = [struct.unpack_from('<4I',data,sec+j*40+8) for j in range(struct.unpack_from('<H',data,pe+6)[0])]
    def ptr(v):
        return next(raw+v-rva for vs,rva,rs,raw in sections if rva<=v<rva+max(vs,rs))
    cli = ptr(struct.unpack_from('<I',data,opt+96+14*8)[0])
    if struct.unpack_from('<2I',data,cli+32)!=(0,0):
        raise ValueError('Strong-named assembly needs a different migration')
    rva,size=struct.unpack_from('<2I',data,cli+24)
    return ptr(rva),size

def sanitize(data):
    if sha(data)!=ENGINE_SHA: raise ValueError('Unsupported original engine')
    start,size=resource_bounds(data)
    matches=list(re.finditer(rb'\{\s*"installed"\s*:',data[start:start+size]))
    if len(matches)!=1: raise ValueError('Bundled desktop configuration missing or ambiguous')
    i=start+matches[0].start()
    n=struct.unpack_from('<I',data,i-4)[0]
    if n<20 or i+n>start+size: raise ValueError('Invalid resource size')
    parsed=json.loads(data[i:i+n])
    cfg=parsed.get('installed',{})
    if not cfg.get('client_secret') or not cfg.get('client_id'): raise ValueError('Unexpected OAuth configuration shape')
    old=b'LockOn.GoogleClient\0';new=b'LockOn.NoGoogleData\0'
    if data.count(old)!=1 or len(old)!=len(new): raise ValueError('Unexpected resource name')
    # Remove the entire configuration, and rename its manifest resource so the
    # original constructor skips it and loads only the user's local account.
    safe=(data[:i]+b'{}'+b' '*(n-2)+data[i+n:]).replace(old,new)
    for k in ('client_secret','client_id'):
        v=cfg[k]
        if v.encode('utf-8') in safe or v.encode('utf-16le') in safe:
            raise ValueError('Bundled credential remains')
    if b'GOCSPX-' in safe or 'GOCSPX-'.encode('utf-16le') in safe:
        raise ValueError('OAuth credential marker remains')
    if len(safe)!=len(data): raise ValueError('Unexpected size change')
    return safe

def source():
    with urllib.request.urlopen(PIN,timeout=60) as response: data=response.read(2*1024*1024)
    if sha(data)!=SETUP_SHA: raise ValueError('Unexpected base installer hash')
    candidates=[b for b in pe_members(unpack_solid(data)) if sha(b)==ENGINE_SHA]
    if len(candidates)!=1: raise ValueError('Legacy engine not found or ambiguous')
    return candidates[0]

if __name__ == '__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--source',type=pathlib.Path,help='Local original engine; never redistributed')
    args=parser.parse_args()
    safe=sanitize(args.source.read_bytes() if args.source else source())
    pathlib.Path('GSM_VAPE.exe').write_bytes(safe)
    print('Sanitized build dependency verified:',sha(safe))
