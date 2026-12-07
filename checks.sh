#!/usr/bin/env bash
# Проверки Teletome — «CI на ноутбуке» (как у Rynda: без GitHub Actions и без раннера на dorm — он перегревается).
#
#   ./checks.sh                  сборка решения, тесты, APK для телефона, сборка под Windows (так — перед каждым push в main)
#   ./checks.sh --quick          только сборка и тесты (для частых коммитов)
#   ./checks.sh --install-hook   ставит git-хук pre-push: перед push в main — эти проверки
#
# Падает на первой ошибке и говорит, на какой. Ревью кода — отдельный обязательный шаг перед push; скрипт его не заменяет.
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"

mode="${1:-}"
case "$mode" in
  ""|--quick) ;;
  --install-hook)
    git config core.hooksPath .githooks
    echo "Хук стоит: перед push в main запускается ./checks.sh (обойти разово — git push --no-verify)"
    exit 0 ;;
  *)
    # Опечатка в режиме не должна молча превращаться в другой прогон
    echo "Неизвестный режим «$mode». Есть: без параметров, --quick, --install-hook" >&2
    exit 2 ;;
esac

step() { printf '\n== %s\n' "$1"; }
fail() { printf '\n✗ Не прошло: %s\n' "$1"; exit 1; }
started=$(date +%s)

# Без хука push в main уходит без проверок — а README обещает, что они есть. Напоминаем, а не молчим
[[ "$(git config core.hooksPath || true)" == ".githooks" ]] \
  || echo "⚠ Хук pre-push в этой копии не стоит: ./checks.sh --install-hook"

step "Сборка решения (Release)"
dotnet build Teletome.slnx -c Release -v q -nologo || fail "сборка решения"

step "Тесты"
dotnet test --project tests/Teletome.Tests -c Release --no-build || fail "тесты"

if [[ "$mode" == "--quick" ]]; then
  printf '\n✓ Сборка и тесты зелёные за %s с (APK и Windows не проверялись — --quick)\n' "$(( $(date +%s) - started ))"
  exit 0
fi

step "APK для телефона (Release, arm64)"
out=src/Teletome.App.Android/bin/Release/net10.0-android
rm -f "$out"/*-Signed.apk
dotnet publish src/Teletome.App.Android -c Release -f net10.0-android -v q -nologo || fail "сборка APK"
# «|| true»: без него при pipefail пустой список роняет само присваивание, и скрипт молча обрывается до понятного fail
apk=$(ls "$out"/*-Signed.apk 2>/dev/null | head -1 || true)
[[ -n "$apk" ]] || fail "сборка APK — publish завершился, а подписанного APK в $out нет"
echo "APK: $apk ($(du -h "$apk" | cut -f1))"

step "Сборка под Windows (win-x64)"
# Старую сборку убираем: иначе проверка ниже нашла бы прошлый exe, даже если этот publish его не обновил
rm -rf bin/win-x64
dotnet publish src/Teletome.App.Desktop -c Release -r win-x64 --self-contained -v q -nologo -o bin/win-x64 || fail "сборка под Windows"
[[ -f bin/win-x64/Teletome.Desktop.exe ]] || fail "сборка под Windows — нет bin/win-x64/Teletome.Desktop.exe"

printf '\n✓ Всё зелёное за %s с\n' "$(( $(date +%s) - started ))"
