#!/bin/bash
# Установка или обновление командной строки teletome на этом компьютере (Linux): самодостаточная сборка (.NET ставить
# не нужно) в ~/.local/opt/teletome и ссылка ~/.local/bin/teletome. Запуск из корня репозитория: tools/install-cli.sh
set -euo pipefail
cd "$(dirname "$0")/.."
dest="$HOME/.local/opt/teletome"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export NuGetAudit=false
dotnet publish src/Teletome.Cli -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o "$tmp" -v q
[ -x "$tmp/teletome" ] || { echo "✗ сборка не дала teletome" >&2; exit 1; }
mkdir -p "$dest" "$HOME/.local/bin"
install -m 755 "$tmp/teletome" "$dest/teletome"
ln -sfn "$dest/teletome" "$HOME/.local/bin/teletome"
echo "✓ teletome $("$HOME/.local/bin/teletome" --version) — $HOME/.local/bin/teletome"
case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) echo "  ~/.local/bin нет в PATH — добавьте в ~/.profile: export PATH=\"\$HOME/.local/bin:\$PATH\"";; esac
