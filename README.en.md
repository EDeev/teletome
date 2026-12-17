# Teletome

[Русский](README.md) · **English**

Teletome opens a chat export from Telegram Desktop and shows the conversation much like Telegram itself: with search,
jump to date, media, members and statistics. The name joins «tele» and «tome»: a chat archive as a book you can page
through.

**Status:** coursework project (topic 20, Mobile Application Development, 2026), release 1.1.1 · project page [lightearth.ru/teletome](https://lightearth.ru/teletome)

![Teletome on desktop: chat list with folders, group feed and the Info panel](docs/screenshots/app-desktop.png)

**Stack:** C# · .NET 10 · Avalonia 12 · CommunityToolkit.Mvvm · System.Text.Json · xUnit v3

> [!NOTE]
> Teletome is not an official Telegram app. It reads the folder or archive that Telegram Desktop saves with «Export chat
> history» in JSON format. You do not sign in to Telegram, and Teletome itself makes no network requests.

## Features

- Opens an export folder, a `.zip` or a `.7z` archive. Several exports of one chat merge into one feed without duplicates, with a
  marker at seams and gaps.
- A Telegram-like feed: replies, forwards, reactions, pinned messages, polls, service messages, «This is me» (your
  messages on the right). The built-in player plays videos, round videos and voice messages; round videos and GIFs play
  muted on their own.
- Search across the whole feed with Author, Period, Photo, Video, Files, Voice, Links and Polls filters; е and ё treated
  alike, other word forms, regular expressions. Jump to date with a calendar and a weekly timeline.
- Chat info: exports, media tiles, members and a member card.
- Statistics: who writes how much, when, by week, an activity calendar, replies, reactions, words; period and member
  filters, comparison with the previous period, export to CSV and a 16:9 image.
- Chat list with folders: folders nest, chats and folders are dragged, each can have its own color, icon or picture.
- Favorites from all chats: a message is stored in the app with its attachment and stays even after the chat is removed.
- A copy of a chat in the app folder: the original export can be deleted or moved.
- `.teletome` sessions, settings (theme, zoom, text size, date format, search options).
- Desktop (Linux, Windows) and Android with the same features.
- The `teletome` command: summary, statistics, filtered search, a day, a message, media, members, export to CSV,
  Markdown and JSON.

## Quick start

Ready-made files are in the [releases](https://github.com/EDeev/teletome/releases): a `.deb` for Ubuntu and Debian, a
Windows installer and an APK for Android 8+. Each has a SHA-256, all sums are in `SHA256SUMS`.

```sh
sudo apt install ./teletome_1.1.1_amd64.deb    # Linux: the app in the menu and the teletome command
teletome info <folder, .zip or .7z>            # chat summary
teletome search <folder> "text" --from Anna --since 2026-10-01
teletome <folder, .zip or .7z>                 # open in the window
```

Telegram Desktop makes the export: chat, ⋮, «Export chat history», JSON format. Without an export of your own, open the
built-in demo chat with «See an example» on the start screen.

Building from source needs the .NET 10 SDK, and for Android the `android` workload, Android SDK and JDK 17:

```sh
dotnet run --project src/Teletome.App.Desktop          # the window
dotnet run --project src/Teletome.Cli -- --help        # all commands
tools/install-cli.sh                                   # the teletome command in ~/.local/bin
packaging/build-release.sh                             # APK, .deb and Windows installer into artifacts/release/
```

## Screenshots

![Search with filters](docs/screenshots/app-search.png)

![Favorites: messages from all chats](docs/screenshots/app-favorites.png)

![Group statistics, dark theme](docs/screenshots/app-stats.png)

![Phone: chat list, media and members](docs/screenshots/app-phone.png)

Screenshots are taken in the app itself on the built-in demo chat with fictional members.

## How it works

The logic lives in the `Teletome.Core` library; the desktop window, the phone app and the command line run on top of
it. The export is read as a stream, so a large chat opens without loading the whole file into memory.

| Project | Contents |
| --- | --- |
| `src/Teletome.Core` | Export parsing (folder, `.zip` and `.7z`), message model, merging exports, search, indexes, statistics |
| `src/Teletome.App` | Shared Avalonia UI, launched by `Teletome.App.Desktop` and `Teletome.App.Android` |
| `src/Teletome.Cli` | The `teletome` command |
| `tests/Teletome.Tests` | 200 tests on xUnit v3 using synthetic exports; some drive the window with mouse and keyboard without a display |
| `tools/make-sample` | Generator of synthetic exports: a group chat and a channel |
| `tools/Teletome.Snap` | Headless Avalonia screenshots |
| `notebooks/` | Jupyter notebook with `teletome` examples |
| `docs/design/` | Interactive mockup, the «Stack of exports» logo and the icon generator |
| `packaging/` | Installer builds: APK, `.deb`, Windows installer (NSIS) |

## Development

```sh
./checks.sh                 # build, tests, APK and Windows build
./checks.sh --quick         # build and tests only
./checks.sh --install-hook  # the same checks before pushing to main
python3 tools/make-sample/make_sample.py tests/Teletome.Tests/Data   # regenerate synthetic exports (Pillow, ffmpeg)
```

Real chats are never committed, only synthetic ones. Planning documents (`ТРЕБОВАНИЯ.md`, `РЕШЕНИЯ.md`, `ПЛАН.md`,
`контекст/`) are in Russian.

## License

Coursework project (Mobile Application Development, Moscow Polytechnic University, 2026/2027 academic year). The code is
open for study; there is no separate license.

## Author

**Egor Deev**, student of group 241-327 · [GitHub](https://github.com/EDeev) · [Telegram](https://t.me/DeevEgor) · [egor@deev.space](mailto:egor@deev.space)

---

<div align="center">
  <sub>⭐ If you find this project useful, give it a star on GitHub!</sub>
  <p><sub>Made with ❤️ · <a href="https://deev.space">deev.space</a></sub></p>
</div>
