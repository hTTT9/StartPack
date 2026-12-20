#!/usr/bin/env bash
# Рабочая папка — linux. При автономной сборке можно указать локальные инструменты.
set -euo pipefail
out=${1:-out}
version=${2:?version required}
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
dir="$out/AppDir"
name=StartPack-x86_64.AppImage
mkdir -p "$dir/usr/bin" "$dir/usr/share/metainfo" "$dir/usr/share/applications"
cp packaging/io.github.hTTT9.StartPack.metainfo.xml "$dir/usr/share/metainfo/"
cp packaging/startpack.desktop "$dir/usr/share/applications/"
cp "$out/publish/startpack" "$dir/usr/bin/startpack"
cp packaging/startpack.desktop "$dir/startpack.desktop"
cp ../assets/app-256.png "$dir/startpack.png"
cat > "$dir/AppRun" <<'EOF'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/startpack" "$@"
EOF
chmod +x "$dir/AppRun" "$dir/usr/bin/startpack"
tool=${APPIMAGETOOL:-"$out/appimagetool"}
if [[ -z "${APPIMAGETOOL:-}" ]]; then
    curl -fsSL --retry 3 -o "$tool" https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
    chmod +x "$tool"
fi
extra=()
if [[ -n "${APPIMAGE_RUNTIME:-}" ]]; then extra+=(--runtime-file "$APPIMAGE_RUNTIME"); fi

# releases/latest у проекта указывает на Windows. Постоянный адрес для Linux
# содержит только индекс, а URL внутри него ведёт на конкретный выпуск.
info="zsync|https://github.com/hTTT9/StartPack/releases/download/linux-updates/$name.zsync"
ARCH=x86_64 "$tool" --appimage-extract-and-run --no-appstream "${extra[@]}" -u "$info" "$dir" "$out/$name"
test "$("$out/$name" --appimage-updateinformation)" = "$info"
# Пересобираем индекс с абсолютным URL, не меняя бинарную часть вручную.
(
    cd "$out"
    zsyncmake -u "https://github.com/hTTT9/StartPack/releases/download/linux-v$version/$name" -o "$name.zsync" "$name"
    test -s "$name.zsync"
    grep -aqx "SHA-1: $(sha1sum "$name" | cut -d' ' -f1)" "$name.zsync"
    grep -aqx "URL: https://github.com/hTTT9/StartPack/releases/download/linux-v$version/$name" "$name.zsync"
)
