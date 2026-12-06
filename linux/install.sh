#!/usr/bin/env bash
set -euo pipefail

VERSION="1.6.00.16"
ASSET_URL="https://github.com/BT-Studio-dev/spaceflight-simulator/releases/download/r/SFS-1.6.00.16-Experimental-Play-Update.zip"
DEFAULT_PREFIX="${XDG_DATA_HOME:-$HOME/.local/share}/sfs-community"
PREFIX="$DEFAULT_PREFIX"
ARCHIVE=""
CREATE_DESKTOP=1

usage() {
  cat <<'EOF'
SFS Community Build — experimental Linux/Wine installer

Usage:
  ./install.sh [--prefix DIR] [--archive ZIP] [--no-desktop]

Options:
  --prefix DIR   Install under DIR (default: ~/.local/share/sfs-community)
  --archive ZIP  Use a previously downloaded Play Update ZIP instead of downloading
  --no-desktop   Do not add an application-menu launcher
  -h, --help     Show this help

This installs the Windows x64 community package. It is not a native Linux port.
Run the game through Wine; see linux/README.md for setup and limitations.
EOF
}

while (($#)); do
  case "$1" in
    --prefix)
      [[ $# -ge 2 ]] || { echo "Missing value for --prefix" >&2; exit 2; }
      PREFIX="$2"; shift 2 ;;
    --archive)
      [[ $# -ge 2 ]] || { echo "Missing value for --archive" >&2; exit 2; }
      ARCHIVE="$2"; shift 2 ;;
    --no-desktop) CREATE_DESKTOP=0; shift ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage >&2; exit 2 ;;
  esac
done

command -v python3 >/dev/null 2>&1 || { echo "Python 3 is required for safe ZIP extraction." >&2; exit 1; }
if [[ -n "$ARCHIVE" && ! -f "$ARCHIVE" ]]; then
  echo "ZIP not found: $ARCHIVE" >&2
  exit 1
fi
if [[ -z "$ARCHIVE" ]]; then
  command -v curl >/dev/null 2>&1 || { echo "curl is required to download the release (or pass --archive)." >&2; exit 1; }
fi

mkdir -p "$PREFIX"
PREFIX="$(cd "$PREFIX" && pwd -P)"
INSTALL_DIR="$PREFIX/Spaceflight-Simulator-$VERSION"
if [[ -e "$INSTALL_DIR" ]]; then
  echo "Install directory already exists: $INSTALL_DIR" >&2
  echo "Remove or back it up yourself, or choose another --prefix. Nothing was changed." >&2
  exit 1
fi

TEMP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/sfs-community-install.XXXXXX")"
trap 'rm -rf "$TEMP_DIR"' EXIT
ZIP_PATH="$ARCHIVE"
if [[ -z "$ZIP_PATH" ]]; then
  ZIP_PATH="$TEMP_DIR/package.zip"
  echo "Downloading experimental SFS $VERSION Windows package..."
  curl --fail --location --retry 2 --output "$ZIP_PATH" "$ASSET_URL"
fi

EXTRACT_DIR="$TEMP_DIR/extracted"
mkdir -p "$EXTRACT_DIR"
python3 - "$ZIP_PATH" "$EXTRACT_DIR" <<'PY'
import os
import pathlib
import stat
import sys
import zipfile

archive = pathlib.Path(sys.argv[1])
destination = pathlib.Path(sys.argv[2]).resolve()
with zipfile.ZipFile(archive) as zf:
    for info in zf.infolist():
        name = info.filename
        if "\\" in name:
            raise SystemExit(f"Refusing non-portable ZIP path: {name!r}")
        rel = pathlib.PurePosixPath(name)
        if rel.is_absolute() or ".." in rel.parts:
            raise SystemExit(f"Refusing unsafe ZIP path: {name!r}")
        mode = info.external_attr >> 16
        if stat.S_ISLNK(mode):
            raise SystemExit(f"Refusing symlink in ZIP: {name!r}")
        target = (destination / pathlib.Path(*rel.parts)).resolve()
        if os.path.commonpath((str(destination), str(target))) != str(destination):
            raise SystemExit(f"Refusing ZIP path outside install directory: {name!r}")
    zf.extractall(destination)
PY

GAME_ROOT="$(python3 - "$EXTRACT_DIR" <<'PY'
import pathlib
import sys

base = pathlib.Path(sys.argv[1])
required_files = ("Spaceflight Simulator.exe", "UnityPlayer.dll")
required_dirs = ("Spaceflight Simulator_Data",)
candidates = []
for executable in base.rglob("Spaceflight Simulator.exe"):
    root = executable.parent
    if all((root / name).is_file() for name in required_files) and all(
        (root / name).is_dir() for name in required_dirs
    ):
        candidates.append(root)
if len(candidates) != 1:
    raise SystemExit(
        "Could not identify exactly one Windows x64 game folder in the ZIP. "
        "Expected Spaceflight Simulator.exe, Spaceflight Simulator_Data/, and "
        "UnityPlayer.dll together in one folder."
    )
print(candidates[0])
PY
)" || {
  echo "This ZIP does not look like the expected Windows x64 game package." >&2
  exit 1
}

mv "$GAME_ROOT" "$INSTALL_DIR"
cat > "$INSTALL_DIR/launch.sh" <<'LAUNCHER'
#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
GAME="$ROOT/Spaceflight Simulator.exe"
WINE_BIN="${SFS_WINE:-}"
if [[ -z "$WINE_BIN" ]]; then
  WINE_BIN="$(command -v wine || command -v wine64 || true)"
fi
if [[ -z "$WINE_BIN" ]]; then
  echo "Wine was not found. Install 64-bit Wine, then run this launcher again." >&2
  echo "See the Linux/Wine notes in the project README." >&2
  exit 127
fi
export WINEPREFIX="${WINEPREFIX:-${XDG_DATA_HOME:-$HOME/.local/share}/sfs-community/wineprefix}"
mkdir -p "$WINEPREFIX"
cd "$ROOT"
exec "$WINE_BIN" "$GAME" "$@"
LAUNCHER
chmod 755 "$INSTALL_DIR/launch.sh"

if ((CREATE_DESKTOP)); then
  APP_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
  mkdir -p "$APP_DIR"
  python3 - "$INSTALL_DIR/launch.sh" "$APP_DIR/sfs-community.desktop" <<'PY'
import pathlib
import sys
launcher = pathlib.Path(sys.argv[1]).resolve()
# Desktop Entry quoted arguments use backslash-escaped quotes/backslashes.
exec_path = str(launcher).replace("\\", "\\\\").replace('"', '\\"')
pathlib.Path(sys.argv[2]).write_text(
    "[Desktop Entry]\n"
    "Type=Application\n"
    "Name=Spaceflight Simulator (Community Build)\n"
    "Comment=Experimental Windows build launched with Wine\n"
    f'Exec="{exec_path}"\n'
    "Terminal=true\n"
    "Categories=Game;\n",
    encoding="utf-8",
)
PY
fi

echo
echo "Installed to: $INSTALL_DIR"
echo "Launch with:  \"$INSTALL_DIR/launch.sh\""
if ((CREATE_DESKTOP)); then
  echo "Application menu entry: $APP_DIR/sfs-community.desktop"
fi
if ! command -v wine >/dev/null 2>&1 && ! command -v wine64 >/dev/null 2>&1 && [[ -z "${SFS_WINE:-}" ]]; then
  echo
echo "Wine is not installed or not on PATH. This installer does not install system packages." 
echo "Install 64-bit Wine using your Linux distribution's package manager, then launch again."
fi

echo
echo "Experimental Windows x64 package only — not a native Linux port. Back up saves before play."
