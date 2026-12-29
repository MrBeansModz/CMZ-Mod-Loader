#!/bin/bash
# Compiles the shaders of CMZ Vanilla + that share Light.fx. For Linux with apt; the first run fetches Wine and Microsoft's compiler.
# usage: compile-shaders.sh .../mods/VanillaPlus/Parts [DeepBlocks Shapes Meadow Water FarLand]
set -e
H=$(cd "$(dirname "$0")" && pwd); PARTS=$(realpath "$1"); shift
mkdir -p ~/fxc && cd ~/fxc
command -v wine >/dev/null && command -v x86_64-w64-mingw32-gcc >/dev/null || apt-get install -y wine64 wine gcc-mingw-w64-x86-64-win32 >/dev/null
[ -f d3dcompiler_47.dll ] || { pip download -q --no-deps --platform win_amd64 --only-binary=:all: PyQt5-Qt5==5.15.2 -d whl; unzip -qjo whl/*.whl '*d3dcompiler_47.dll'; }
[ -f d3dc.exe ] || x86_64-w64-mingw32-gcc -O1 "$H/d3dc.c" -o d3dc.exe
unset TMPDIR      # this Wine crashes when it is set
export WINEDEBUG=-all WINEDLLOVERRIDES="d3dcompiler_47=n;mscoree=;mshtml=" WINEPREFIX=~/fxc/prefix; mkdir -p "$WINEPREFIX"
python3 "$H/compile.py" "$PARTS" "$@"
