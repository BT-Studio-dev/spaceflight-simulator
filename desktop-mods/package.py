#!/usr/bin/env python3
"""Package the two supplied SFS mod folders without touching existing saves."""
import hashlib
import sys
import zipfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
out = Path(sys.argv[1]).resolve() if len(sys.argv) == 2 else Path('SFS-1.6-MouseYoke-Astronautas-Update.zip').resolve()
mods = ('MouseYoke', 'Astronautas')
required = ('Mods/MouseYoke/MouseYoke.dll', 'Mods/MouseYoke/README.md',
            'Mods/Astronautas/Astronautas.dll', 'Mods/Astronautas/README.md',
            'Mods/Astronautas/OFL.txt', 'Mods/Astronautas/Countries/LICENSE-flag-icons.txt')
files = []
for mod in mods:
    folder = root / 'Mods' / mod
    if not folder.is_dir():
        raise SystemExit(f'Missing folder: {folder}')
    for path in sorted(folder.rglob('*')):
        if path.is_symlink():
            raise SystemExit(f'Symlink not allowed: {path}')
        if path.is_file():
            files.append((path, path.relative_to(root).as_posix()))
if not set(required).issubset({name for _, name in files}):
    raise SystemExit('Required mod files missing')
files.append((root / 'desktop-mods' / 'START-HERE.txt', 'START-HERE.txt'))
out.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(out, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for path, name in files:
        z.write(path, name)
with zipfile.ZipFile(out) as z:
    if z.testzip() is not None or set(z.namelist()) != {name for _, name in files}:
        raise SystemExit('ZIP verification failed')
    for path, name in files:
        if hashlib.sha256(z.read(name)).digest() != hashlib.sha256(path.read_bytes()).digest():
            raise SystemExit(f'ZIP contents differ: {name}')
sha = hashlib.sha256(out.read_bytes()).hexdigest()
Path(str(out) + '.sha256').write_text(f'{sha}  {out.name}\n', encoding='ascii')
print(f'Checked {len(files)} files: {out}\nSHA-256: {sha}')
