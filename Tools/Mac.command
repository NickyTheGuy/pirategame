#!/bin/zsh
# Build in a disposable copy so Unity can import and migrate assets without changing the checkout.
set -eu
umask 077
root="${0:A:h:h}"
cd "$root"
mode="${1:-play}"
version=$(awk '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)
app="$root/Builds/Mac/Pirate Game.app"
workBase="$HOME/ChatGPT/Pirate Game"
mkdir -p "$workBase"
work=$(mktemp -d "$workBase/run.XXXXXXXX")
print "Run folder: $work"

export TMPDIR="$work/tmp/"
mkdir -p "$TMPDIR"
editor="${UNITY_EDITOR:-$HOME/.Unity/Editor/$version/Unity.app}"
if [[ -z "${UNITY_EDITOR:-}" && ! -x "$editor/Contents/MacOS/Unity" ]]; then
    editor="/Applications/Unity/Hub/Editor/$version/Unity.app"
fi

prepare() {
    mkdir "$work/project"
    for folder in Assets Packages ProjectSettings; do
        ditto "$root/$folder" "$work/project/$folder"
    done
    mkdir -p "$work/project/Tools"
    cp "$root/Tools/PaperWindow.mm" "$root/Tools/PlayerIcon.icns" "$work/project/Tools/"
    ditto "$root/Pirate Game.icon" "$work/project/Pirate Game.icon"
    # A checkout without git-lfs may contain pointers. Resolve those in the build copy.
    local store
    store=$(git rev-parse --git-path lfs/objects 2>/dev/null || echo .git/lfs/objects)
    /usr/bin/python3 - "$work/project/Assets" "$store" <<'PY'
import hashlib, pathlib, re, sys

assets, store = map(pathlib.Path, sys.argv[1:])
count = 0
for path in assets.rglob('*'):
    if not path.is_file() or path.stat().st_size > 1024:
        continue
    data = path.read_bytes()
    if not data.startswith(b'version https://git-lfs.github.com/spec/v1'):
        continue
    pointer = re.fullmatch(rb'version https://git-lfs.github.com/spec/v1\noid sha256:([0-9a-f]{64})\nsize (\d+)\n?', data)
    if not pointer:
        sys.exit(f'Invalid Git LFS pointer: {path}')
    oid, size = pointer[1].decode(), int(pointer[2])
    obj = store / oid[:2] / oid[2:4] / oid
    content = obj.read_bytes() if obj.is_file() else None
    if content is None or len(content) != size or hashlib.sha256(content).hexdigest() != oid:
        sys.exit(f'Missing or damaged Git LFS object for {path.name}. Restore the original model before building.')
    path.write_bytes(content)
    count += 1
print(f'Restored {count} verified LFS files in the build copy.')
PY
}

case "$mode" in
    prepare) prepare; exit 0 ;;
    play|build) ;;
    *) print -u2 "Usage: $0 [play|build|prepare]"; exit 2 ;;
esac

if [[ "$mode" == build || ! -d "$app" ]]; then
    if [[ ! -x "$editor/Contents/MacOS/Unity" ]]; then
        print -u2 "Missing Unity $version editor at $editor"
        exit 1
    fi
    [[ "$(/usr/libexec/PlistBuddy -c 'Print :CFBundleVersion' "$editor/Contents/Info.plist")" == "$version" ]] || {
        print -u2 "Wrong editor version. This checkout requires $version."
        exit 1
    }
    prepare
    cd "$work/project"
    print "Building the macOS player. See $work/build.log"
    if ! "$editor/Contents/MacOS/Unity" -batchmode -quit -projectPath "$PWD" \
        -buildTarget StandaloneOSX -executeMethod PirateBuild.MacClient -logFile "$work/build.log"; then
        grep -Ei 'error CS|build failed|canceling displaydialog|exception:' "$work/build.log" | tail -12
        exit 1
    fi
    output="$work/project/Builds/Mac/Pirate Game.app"
    executable=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$output/Contents/Info.plist")
    /usr/bin/lipo -verify_arch arm64 "$output/Contents/MacOS/$executable"
    /usr/bin/codesign --verify --deep --strict "$output"
    mkdir -p "${app:h}"
    # Preserve the previous working application if this is a rebuild.
    if [[ -d "$app" ]]; then mv "$app" "$work/previous.app"; fi
    mv "$output" "$app"
    print "Built $app"
    if [[ "$mode" == build ]]; then exit 0; fi
fi

if (( $# )); then shift; fi
open "$app" --args -screen-fullscreen 1 -logFile "$work/player.log" "$@"
