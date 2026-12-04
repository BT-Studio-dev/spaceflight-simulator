#!/usr/bin/env python3
"""Install the previously built experimental multiplayer payload into a staged game.

This does not build multiplayer or modify the user's installed game. Only the
known DLLs and license are extracted from the checked, pinned archive.

The archive used to live in ``multiplayer/updates/safety/``. That folder is no
longer tracked, so the payload is optional: when it is absent the staged game is
still complete and playable, it just does not bundle the SFSPlayer multiplayer
mod. Pass ``--archive`` to install a copy kept elsewhere, or ``--require`` to
turn a missing archive into a hard failure.
"""
import argparse
import hashlib
from pathlib import Path
import zipfile

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_ARCHIVE = ROOT / 'multiplayer/updates/safety/SFS-1.6-Host-Chat-Backup-Update.zip'
ARCHIVE_NAME = 'SFS-1.6-Host-Chat-Backup-Update.zip'
SHA256 = 'cdcdce3818e99e9f028d1b4054d4632fc74f3c786bcd8a9b46855035a1729e45'
FILES = {
    'Mods/Multiplayer/Multiplayer.dll': 'Mods/Multiplayer/Multiplayer.dll',
    'Mods/UITools/UITools.dll': 'Mods/UITools/UITools.dll',
    'Spaceflight Simulator_Data/Managed/Lidgren.Network.dll': 'Spaceflight Simulator_Data/Managed/Lidgren.Network.dll',
    'Multiplayer-LICENSE.txt': 'Multiplayer-LICENSE.txt',
    'START-HERE.txt': 'Multiplayer-Update-Info.txt',
}


def install(destination, archive, required=False):
    if not archive.is_file():
        message = [
            'Multiplayer payload not found: ' + str(archive),
            '  The staged game will not include the SFSPlayer multiplayer mod.',
            '  To bundle it, put ' + ARCHIVE_NAME + ' in multiplayer/updates/safety/',
            '  or pass --archive PATH.',
        ]
        if required:
            raise SystemExit('\n'.join(message) + '\nFail: --require was given.')
        print('WARNING: ' + message[0])
        for line in message[1:]:
            print('        ' + line)
        print('Skipped the multiplayer payload; the remaining build is unaffected.')
        return False

    actual = hashlib.sha256(archive.read_bytes()).hexdigest()
    if actual != SHA256:
        raise ValueError('Multiplayer update archive checksum mismatch: ' + actual)

    with zipfile.ZipFile(archive) as opened:
        entries = {}
        for info in opened.infolist():
            normalized = info.filename.replace('\\', '/')
            if normalized in entries:
                raise ValueError('Duplicate archive entry: ' + normalized)
            entries[normalized] = info
        for source, dest in FILES.items():
            if source not in entries:
                raise ValueError('Missing archive entry: ' + source)
            path = Path(destination) / dest
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(opened.read(entries[source]))
    print('Installed verified experimental multiplayer payload into staged game.')
    return True


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('staged_game_directory')
    parser.add_argument('--archive', default=str(DEFAULT_ARCHIVE),
                        help='multiplayer payload zip (default: %(default)s)')
    parser.add_argument('--require', action='store_true',
                        help='fail instead of skipping when the archive is missing')
    options = parser.parse_args()
    install(options.staged_game_directory, Path(options.archive), options.require)
