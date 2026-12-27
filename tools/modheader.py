"""Writes MeitouPathfinding.mod: an FCS type 17 header (author, description, no dependencies or references) with 0 records.
Usage: python3 tools/modheader.py <description.txt> <out.mod> <header version>"""
import struct, sys
desc = open(sys.argv[1], encoding='utf-8').read().strip().replace('\n', '\r\n').encode('utf-8')
author = b'kayser195'
version = int(sys.argv[3])
body = struct.pack('<i', len(author)) + author + struct.pack('<i', len(desc)) + desc + struct.pack('<i', 0) + struct.pack('<i', 0)
# merged section (2 ints and a count byte) and delete requests (count byte), as FCS writes them for a fresh mod
body += struct.pack('<ii', 2, 0) + b'\x00' + b'\x00'
header = struct.pack('<i', version) + body
out = struct.pack('<iI', 17, len(header)) + header + struct.pack('<ii', 0, 0)
open(sys.argv[2], 'wb').write(out)
print(f'{sys.argv[2]}: {len(out)} bytes, description {len(desc)} bytes, header version {version}')
