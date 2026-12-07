#!/usr/bin/env bash
# Выпуск Teletome: три файла для установки в artifacts/release/<версия>/
#   teletome-<версия>-android.apk       - Android 8+, подпись своим ключом (обновления ставятся поверх)
#   teletome_<версия>_amd64.deb         - Linux x64 (Ubuntu, Debian): приложение, команда teletome, ярлык в меню
#   teletome-<версия>-windows-setup.exe - Windows 10/11 x64: установщик NSIS (ярлыки, удаление через «Приложения»)
# и SHA256SUMS. Версия - из Directory.Build.props.
#
# Нужно: .NET 10 SDK с модулем android, dpkg-deb, fakeroot, makensis (sudo apt install nsis), python3 + Pillow.
# Ключ подписи Android - снаружи репозитория:
#   TELETOME_KEYSTORE=/путь/к/teletome-release.keystore TELETOME_KEYSTORE_PASS=... packaging/build-release.sh
# Без ключа (TELETOME_KEYSTORE не задан) Android пропускается, остальное собирается.
# Встроенный плеер: на Windows и Android libvlc внутри пакета, на Linux - системная (пакет её рекомендует).
set -euo pipefail
export NuGetAudit=false   # проверка уязвимостей NuGet на ноутбуке подвисает
cd "$(dirname "$0")/.."

VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Версия «$VERSION» не X.Y.Z" >&2; exit 1; }
OUT="artifacts/release/$VERSION"
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
rm -rf "$OUT"
mkdir -p "$OUT"
echo "Teletome $VERSION -> $OUT"

# ---------- Android ----------
if [[ -n "${TELETOME_KEYSTORE:-}" ]]; then
    : "${TELETOME_KEYSTORE_PASS:?нужен пароль ключа в TELETOME_KEYSTORE_PASS}"
    [[ -f "$TELETOME_KEYSTORE" ]] || { echo "Нет файла ключа $TELETOME_KEYSTORE" >&2; exit 1; }
    echo "== Android"
    # С чистого листа: иначе publish возьмёт APK, уже подписанный отладочным ключом (например, после ./checks.sh)
    rm -rf src/Teletome.App.Android/bin/Release src/Teletome.App.Android/obj/Release
    dotnet publish src/Teletome.App.Android -c Release -f net10.0-android -o "$WORK/android" \
        -p:AndroidKeyStore=true -p:AndroidSigningKeyStore="$(realpath "$TELETOME_KEYSTORE")" -p:AndroidSigningKeyAlias=teletome \
        -p:AndroidSigningStorePass=env:TELETOME_KEYSTORE_PASS -p:AndroidSigningKeyPass=env:TELETOME_KEYSTORE_PASS -v:q -nologo
    cp "$WORK"/android/*-Signed.apk "$OUT/teletome-$VERSION-android.apk"
    # Подпись - своим ключом, не отладочным: иначе обновление поверх установленного выпуска не встанет
    # apksigner - в том же Android SDK, что и у сборки (ANDROID_HOME, AndroidSdkDirectory или ~/Android/Sdk); без него
    # подпись не проверить - выпуск останавливается, а не уходит непроверенным
    SDK="${ANDROID_HOME:-${AndroidSdkDirectory:-$HOME/Android/Sdk}}"
    APKSIGNER=$(find "$SDK/build-tools" -maxdepth 2 -name apksigner -type f 2>/dev/null | sort -V | tail -1 || true)
    [[ -n "$APKSIGNER" ]] || { echo "Нет apksigner в $SDK/build-tools: подпись APK не проверить (задайте ANDROID_HOME)" >&2; exit 1; }
    signer=$("$APKSIGNER" verify --print-certs "$OUT/teletome-$VERSION-android.apk" | sed -n 's/^Signer #1 certificate DN: //p')
    [[ "$signer" != *"Android Debug"* && -n "$signer" ]] || { echo "APK подписан не тем ключом: «$signer»" >&2; exit 1; }
    echo "   подпись: $signer"
else
    echo "== Android пропущен: не задан TELETOME_KEYSTORE"
fi

# ---------- компьютер: приложение и команда teletome в одной папке (общая среда .NET внутри) ----------
publish_desktop() {
    local rid=$1 dir=$2
    dotnet publish src/Teletome.App.Desktop -c Release -r "$rid" --self-contained -o "$dir" -p:DebugType=none -v:q -nologo
    dotnet publish src/Teletome.Cli -c Release -r "$rid" --self-contained -o "$dir" -p:DebugType=none -v:q -nologo
    # Отладочные файлы родных библиотек (DebugType=none их не убирает: одна libSkiaSharp.pdb - 81 МБ) пользователю не нужны
    find "$dir" -name '*.pdb' -delete
    # libvlc для Windows приходит сразу под x86, x64 и arm64 (300 МБ); установщик - только для x64
    if [[ -d "$dir/libvlc" ]]; then find "$dir/libvlc" -mindepth 1 -maxdepth 1 -type d ! -name "$rid" -exec rm -rf {} +; fi
}

# ---------- Linux .deb ----------
echo "== Linux"
DEB="$WORK/deb"
publish_desktop linux-x64 "$DEB/opt/teletome"
mkdir -p "$DEB/DEBIAN" "$DEB/usr/bin" "$DEB/usr/share/applications"
ln -s /opt/teletome/teletome "$DEB/usr/bin/teletome"
# Окно запускается сценарием, а не ссылкой: своя HarfBuzz приложения подгружается раньше системной. Иначе при первом
# запуске, пока fontconfig строит кэш шрифтов, вызовы двух разных HarfBuzz смешиваются и окно падает
# (free(): invalid pointer в hb_font_create; проверено в чистой Ubuntu 26.04: без этого 3 из 3, с этим 0 из 6)
cat > "$DEB/usr/bin/teletome-app" <<'SH'
#!/bin/sh
LD_PRELOAD="/opt/teletome/libHarfBuzzSharp.so${LD_PRELOAD:+:$LD_PRELOAD}" exec /opt/teletome/Teletome.Desktop "$@"
SH
chmod 755 "$DEB/usr/bin/teletome-app"
cp packaging/linux/ru.lightearth.teletome.desktop "$DEB/usr/share/applications/"
# Значки меню - из teletome.ico (там есть 16…256 px)
python3 - "$DEB" <<'PY'
import os, sys
from PIL import Image
root = sys.argv[1]
ico = Image.open("src/Teletome.App/Assets/teletome.ico")
for size in (16, 24, 32, 48, 64, 128, 256):
    ico.size = (size, size)
    d = f"{root}/usr/share/icons/hicolor/{size}x{size}/apps"
    os.makedirs(d, exist_ok=True)
    ico.copy().convert("RGBA").save(f"{d}/ru.lightearth.teletome.png")
PY
# Права как у системных пакетов: папки 755, файлы без записи для группы и остальных
find "$DEB" -type d -exec chmod 755 {} +
find "$DEB" -type f -exec chmod go-w {} +
SIZE=$(du -sk "$DEB/opt" | cut -f1)
sed -e "s/@VERSION@/$VERSION/" -e "s/@SIZE@/$SIZE/" packaging/linux/control > "$DEB/DEBIAN/control"
fakeroot dpkg-deb --build -Zxz "$DEB" "$OUT/teletome_${VERSION}_amd64.deb" >/dev/null

# ---------- Windows: установщик ----------
echo "== Windows"
publish_desktop win-x64 "$WORK/win/app"
# Список установленного для удаления: только свои файлы, папки - лишь пустые (чужое в папке установки не трогаем)
python3 - "$WORK/win/app" "$WORK/win/uninstall-files.nsh" "$WORK/win/uninstall-dirs.nsh" <<'PY'
import os, sys
root, out_files, out_dirs = sys.argv[1], sys.argv[2], sys.argv[3]
files, dirs = [], []
for base, subdirs, names in os.walk(root):
    rel = os.path.relpath(base, root)
    if rel != ".": dirs.append(rel)
    files += [os.path.normpath(os.path.join(rel, n)) for n in names]
win = lambda p: p.replace("/", "\\")
with open(out_files, "w", encoding="utf-8") as f:   # уже удалённое (повторное удаление) пропускается, не считаясь ошибкой
    for p in sorted(files):
        f.write(f'IfFileExists "$INSTDIR\\{win(p)}" 0 +2\n  Delete "$INSTDIR\\{win(p)}"\n')
with open(out_dirs, "w", encoding="utf-8") as f:
    for d in sorted(dirs, key=lambda d: -d.count(os.sep)): f.write(f'RMDir "$INSTDIR\\{win(d)}"\n')
PY
makensis -V2 -DVERSION="$VERSION" -DSOURCE="$WORK/win/app" \
    -DUNINSTALL_FILES="$WORK/win/uninstall-files.nsh" -DUNINSTALL_DIRS="$WORK/win/uninstall-dirs.nsh" \
    -DOUTFILE="$(realpath "$OUT")/teletome-$VERSION-windows-setup.exe" -DICON="$(realpath src/Teletome.App/Assets/teletome.ico)" \
    packaging/windows/teletome.nsi

# ---------- контрольные суммы ----------
(cd "$OUT" && sha256sum -- * > SHA256SUMS)
echo "Готово:"
ls -lh "$OUT"
