#!/usr/bin/env python3
"""Install the previously built experimental multiplayer payload into a staged game.

This does not build multiplayer or modify the user's installed game. Only the
known DLLs and license are extracted from the checked, pinned archive.
"""
import hashlib
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parent.parent
ARCHIVE = ROOT / 'multiplayer/updates/safety/SFS-1.6-Host-Chat-Backup-Update.zip'
SHA256 = 'cdcdce3818e99e9f028d1b4054d4632fc74f3c786bcd8a9b46855035a1729e45'
FILES = {
    'Mods/Multiplayer/Multiplayer.dll': 'Mods/Multiplayer/Multiplayer.dll',
    'Mods/UITools/UITools.dll': 'Mods/UITools/UITools.dll',
    'Spaceflight Simulator_Data/Managed/Lidgren.Network.dll': 'Spaceflight Simulator_Data/Managed/Lidgren.Network.dll',
    'Multiplayer-LICENSE.txt': 'Multiplayer-LICENSE.txt',
    'START-HERE.txt': 'Multiplayer-Update-Info.txt',
}

def install(destination):
    actual = hashlib.sha256(ARCHIVE.read_bytes()).hexdigest()
    if actual != SHA256:
        raise ValueError('Multiplayer update archive checksum mismatch')
    with zipfile.ZipFile(ARCHIVE) as archive:
        entries = {}
        for info in archive.infolist():
            normalized = info.filename.replace('\\', '/')
            if normalized in entries:
                raise ValueError('Duplicate archive entry: ' + normalized)
            entries[normalized] = info
        for source, dest in FILES.items():
            if source not in entries:
                raise ValueError('Missing archive entry: ' + source)
            path = Path(destination) / dest
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(archive.read(entries[source]))
    print('Installed verified experimental multiplayer payload into staged game.')

if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit('Usage: install_multiplayer_payload.py STAGED_GAME_DIRECTORY')
    install(sys.argv[1])
