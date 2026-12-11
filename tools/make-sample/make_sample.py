#!/usr/bin/env python3
"""Синтетические экспорты Telegram Desktop для тестов, демо-режима и снимков: вымышленные люди, сгенерированные картинки,
звук и видео. Настоящих чатов в репозитории нет (РЕШЕНИЯ.md, п. 10), а у примеров преподавателя — только каналы:
нет участников, ответов, голосовых, кружков, стикеров и служебных сообщений группы.

Запуск: make_sample.py <папка>   → <папка>/group (групповой чат) и <папка>/channel (маленький канал).
Нужно: python3 + Pillow, ffmpeg. Результат одинаковый при каждом запуске (seed), кроме байтов медиа от ffmpeg."""
import datetime as dt
import json
import random
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

R = random.Random(20261203)
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "sample")

PEOPLE = [
    ("user1000001", "Анна Ветрова"),
    ("user1000002", "Борис Ким"),
    ("user1000003", "Вера Соколова"),
    ("user1000004", "Глеб Орлов"),
    ("user1000005", "Дина Лаптева"),
    ("user1000006", "Марк Зуев"),
]
WEIGHTS = [26, 20, 18, 14, 12, 10]

TOPICS = [
    "Кто возьмёт введение? Я могу взять обзор аналогов.",
    "Скинул черновик в общую папку, посмотрите до вечера",
    "Сдача перенесли на пятницу, преподаватель написал в ЛК",
    "У меня сборка падает на Windows, кто-нибудь сталкивался?",
    "Нужно ещё раз прогнать тесты перед показом",
    "Встречаемся в 14:00 в коворкинге на втором этаже",
    "Я поправил таблицу требований, теперь всё сходится",
    "Кто-нибудь знает, в каком формате сдавать отчёт — docx или pdf?",
    "Сегодня не успеваю, завтра с утра доделаю раздел",
    "Отличная работа, презентация получилась аккуратной",
    "Давайте распределим вопросы на защите",
    "Проверил на телефоне — всё открывается, только шрифт мелковат",
    "Напоминаю: в среду консультация в 16:30",
    "А где лежат исходники макета?",
    "Добавил поиск по датам и шкалу по неделям",
    "Можно я возьму раздел про тестирование?",
    "Кофе кто-нибудь будет? Иду в столовую",
    "Нашёл хорошую статью про виртуализацию списков",
    "Получилось сохранить состояние в файл и открыть заново",
    "Переименовал ветку, не забудьте сделать pull",
]
REPLIES = ["Да, согласен", "Беру", "Ок, посмотрю", "Спасибо!", "Не, у меня всё работает", "Сейчас проверю", "+1",
           "Отлично 👍", "Давай после пар", "Я тоже за", "Можно подробнее?", "Готово"]
EMOJI = ["👍", "❤", "🔥", "😁", "👏", "🤔", "🎉", "🙏"]


def text_entities(kind):
    """Сообщение со всеми видами разметки, которые встречаются в экспортах"""
    if kind == 0:
        return [{"type": "plain", "text": "Важно: "}, {"type": "bold", "text": "сдача в пятницу"},
                {"type": "plain", "text": ", подробности — "}, {"type": "text_link", "text": "в объявлении", "href": "https://example.com/news/sdacha"},
                {"type": "plain", "text": " и "}, {"type": "link", "text": "https://example.org/rules"}]
    if kind == 1:
        return [{"type": "plain", "text": "Запуск так: "}, {"type": "code", "text": "teletome stats ./chat"},
                {"type": "plain", "text": "\nа полностью:\n"}, {"type": "pre", "text": "dotnet build\ndotnet test", "language": "bash"}]
    if kind == 2:
        return [{"type": "mention", "text": "@vera_s"}, {"type": "plain", "text": " глянь, пожалуйста, "},
                {"type": "italic", "text": "раздел 2"}, {"type": "plain", "text": " "}, {"type": "hashtag", "text": "#отчёт"},
                {"type": "plain", "text": " "}, {"type": "spoiler", "text": "там опечатка в заголовке"}]
    if kind == 3:
        return [{"type": "blockquote", "text": "Проект должен быть целостным, аккуратным и завершённым."},
                {"type": "plain", "text": "\nЦитата из требований, не забываем 🙂 "}, {"type": "underline", "text": "Срок"},
                {"type": "plain", "text": " — "}, {"type": "strikethrough", "text": "четверг"}, {"type": "plain", "text": " пятница."}]
    return [{"type": "plain", "text": "Почта для вопросов: "}, {"type": "email", "text": "group@example.com"},
            {"type": "plain", "text": ", телефон старосты "}, {"type": "phone", "text": "+7 900 000-00-00"},
            {"type": "plain", "text": ", бот "}, {"type": "bot_command", "text": "/schedule"}]


def plain(t):
    return [{"type": "plain", "text": t}]


def text_field(ents):
    """Поле text — как пишет Telegram: строка, если разметки нет, иначе список строк и объектов"""
    if all(e["type"] == "plain" for e in ents):
        return "".join(e["text"] for e in ents)
    return [e["text"] if e["type"] == "plain" else {k: v for k, v in e.items()} for e in ents]


# ---- медиа ----

def picture(path, w, h, seed):
    r = random.Random(seed)
    top = tuple(r.randint(40, 200) for _ in range(3))
    bottom = tuple(r.randint(40, 200) for _ in range(3))
    img = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / h
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3)))
    for _ in range(7):
        x, y, s = r.randint(0, w), r.randint(0, h), r.randint(w // 12, w // 4)
        d.ellipse([x - s, y - s, x + s, y + s], fill=tuple(r.randint(60, 255) for _ in range(3)))
    img = img.filter(ImageFilter.GaussianBlur(2))
    path.parent.mkdir(parents=True, exist_ok=True)
    img.save(path, quality=72)
    thumb = img.copy()
    thumb.thumbnail((320, 320))
    thumb.save(path.with_name(path.stem + "_thumb.jpg"), quality=70)
    return path.stat().st_size


def sticker(path, seed):
    r = random.Random(seed)
    img = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = tuple(r.randint(80, 255) for _ in range(3)) + (255,)
    d.ellipse([56, 56, 456, 456], fill=c)
    d.ellipse([170, 180, 220, 240], fill=(30, 30, 30, 255))
    d.ellipse([292, 180, 342, 240], fill=(30, 30, 30, 255))
    d.arc([160, 230, 352, 380], 20, 160, fill=(30, 30, 30, 255), width=14)
    path.parent.mkdir(parents=True, exist_ok=True)
    img.save(path, "WEBP", quality=80)
    return path.stat().st_size


def ff(*args):
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", *args], check=True)


def video(path, seconds, size, round_=False):
    path.parent.mkdir(parents=True, exist_ok=True)
    src = f"testsrc2=size={size}:rate=24:duration={seconds}"
    ff("-f", "lavfi", "-i", src, "-f", "lavfi", "-i", f"sine=frequency=440:duration={seconds}",
       "-c:v", "libx264", "-preset", "veryfast", "-crf", "34", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "48k", "-shortest", str(path))
    thumb = path.with_name(path.name + "_thumb.jpg")
    ff("-i", str(path), "-frames:v", "1", "-vf", "scale=320:-1", str(thumb))
    return path.stat().st_size, thumb


def voice(path, seconds, freq):
    path.parent.mkdir(parents=True, exist_ok=True)
    ff("-f", "lavfi", "-i", f"sine=frequency={freq}:duration={seconds}", "-af", "volume=0.3,tremolo=f=4:d=0.6",
       "-c:a", "libopus", "-b:a", "16k", str(path))
    return path.stat().st_size


def audio(path, seconds):
    path.parent.mkdir(parents=True, exist_ok=True)
    ff("-f", "lavfi", "-i", f"sine=frequency=330:duration={seconds}", "-f", "lavfi", "-i", f"sine=frequency=495:duration={seconds}",
       "-filter_complex", "amix=inputs=2,volume=0.4", "-c:a", "libmp3lame", "-b:a", "64k",
       "-metadata", "artist=Учебный оркестр", "-metadata", "title=Гамма до мажор", str(path))
    return path.stat().st_size


# ---- групповой чат ----

def group(root: Path):
    if root.exists():
        shutil.rmtree(root)
    root.mkdir(parents=True)
    msgs = []
    start = dt.datetime(2026, 9, 1, 9, 30)
    t = start
    nid = 1

    def add(m):
        nonlocal nid
        m = {"id": nid, "type": m.pop("type", "message"), "date": t.strftime("%Y-%m-%dT%H:%M:%S"),
             "date_unixtime": str(int(t.replace(tzinfo=dt.timezone(dt.timedelta(hours=3))).timestamp())), **m}
        m.setdefault("text", "")
        m.setdefault("text_entities", [])
        msgs.append(m)
        nid += 1
        return m["id"]

    def who():
        return R.choices(PEOPLE, WEIGHTS)[0]

    def msg(person, ents, **extra):
        m = {"from": person[1], "from_id": person[0], "text": text_field(ents), "text_entities": ents, **extra}
        if R.random() < 0.08:
            m["edited"] = (t + dt.timedelta(minutes=R.randint(1, 30))).strftime("%Y-%m-%dT%H:%M:%S")
            m["edited_unixtime"] = str(int(t.timestamp()) + 600)
        if R.random() < 0.3:
            m["reactions"] = [{"type": "emoji", "count": R.randint(1, 5), "emoji": e} for e in R.sample(EMOJI, R.randint(1, 3))]
        return add(m)

    def service(person, action, **extra):
        return add({"type": "service", "actor": person[1], "actor_id": person[0], "action": action, **extra})

    owner = PEOPLE[0]
    service(owner, "create_group", title="Курсовой проект", members=[p[1] for p in PEOPLE[:4]])
    t += dt.timedelta(minutes=3)
    service(owner, "invite_members", members=[PEOPLE[4][1]])
    t += dt.timedelta(minutes=40)
    service(PEOPLE[5], "join_group_by_link", inviter=owner[1])

    def special(day):
        nonlocal t
        if day == 30:
            t += dt.timedelta(minutes=5)
            msg(PEOPLE[1], [], poll={"question": "Когда встречаемся готовить защиту?", "closed": True, "total_voters": 6,
                                      "answers": [{"text": "Вторник", "voters": 1, "chosen": False},
                                                  {"text": "Среда", "voters": 4, "chosen": True},
                                                  {"text": "Четверг", "voters": 1, "chosen": False}]})
        if day == 45:
            t += dt.timedelta(minutes=5)
            service(owner, "edit_group_title", title="Курсовой проект · защита")
            t += dt.timedelta(minutes=5)
            msg(PEOPLE[2], [], location_information={"latitude": 55.7816, "longitude": 37.7111}, place_name="Корпус на Большой Семёновской",
                address="Большая Семёновская ул., 38")
            t += dt.timedelta(minutes=5)
            msg(PEOPLE[3], [], contact_information={"first_name": "Староста", "last_name": "Группы", "phone_number": "+7 900 000-00-01"})
            t += dt.timedelta(minutes=5)
            secs = 30
            msg(PEOPLE[4], [], file="(File exceeds maximum size. Change data exporting settings to download.)", file_size=210_000_000,
                file_name="Запись консультации.mp4", thumbnail="(File exceeds maximum size. Change data exporting settings to download.)",
                media_type="video_file", mime_type="video/mp4", duration_seconds=4210, width=1280, height=720)
        if day == 60:
            t += dt.timedelta(minutes=5)
            rel = "files/Гамма.mp3"
            msg(PEOPLE[5], plain("Для заставки на защите"), file=rel, file_size=audio(root / rel, 6), media_type="audio_file",
                mime_type="audio/mpeg", performer="Учебный оркестр", title="Гамма до мажор", duration_seconds=6)
            t += dt.timedelta(minutes=5)
            rel = "animations/gif_1.mp4"
            size, thumb = video(root / rel, 2, "320x240")
            msg(PEOPLE[0], [], file=rel, file_size=size, thumbnail=str(thumb.relative_to(root)), thumbnail_file_size=thumb.stat().st_size,
                media_type="animation", mime_type="video/mp4", duration_seconds=2, width=320, height=240)
        if day == 70:
            t += dt.timedelta(minutes=5)
            service(PEOPLE[5], "remove_members", members=[PEOPLE[5][1]])
            t += dt.timedelta(hours=2)
            service(owner, "invite_members", members=[PEOPLE[5][1]])

    photo_n = video_n = voice_n = sticker_n = round_n = file_n = 0
    pinned = None
    last_ids = []
    for day in range(0, 92):
        # время только вперёд: номера сообщений в экспорте растут вместе со временем
        t = max(t + dt.timedelta(minutes=5), start + dt.timedelta(days=day, hours=R.randint(0, 2), minutes=R.randint(0, 59)))
        special(day)
        if R.random() < 0.35 and day not in (30, 45, 60, 70):
            continue   # дни без сообщений — для календаря
        for _ in range(R.randint(2, 9)):
            t += dt.timedelta(minutes=R.randint(1, 95))
            p = who()
            r = R.random()
            if r < 0.07 and photo_n < 14:
                photo_n += 1
                rel = f"photos/photo_{photo_n}@{t:%d-%m-%Y_%H-%M-%S}.jpg"
                size = picture(root / rel, 960, 720, photo_n)
                cap = plain(R.choice(["Доска после консультации", "Вот так выглядит экран", "Скрин ошибки", ""]))
                mid = msg(p, cap if cap[0]["text"] else [], photo=rel, photo_file_size=size, width=960, height=720,
                          **({"media_spoiler": True} if photo_n == 5 else {}))
            elif r < 0.11 and voice_n < 8:
                voice_n += 1
                secs = R.randint(2, 7)
                rel = f"voice_messages/audio_{voice_n}@{t:%d-%m-%Y_%H-%M-%S}.ogg"
                mid = msg(p, [], file=rel, file_size=voice(root / rel, secs, 200 + 40 * voice_n), media_type="voice_message",
                          mime_type="audio/ogg", duration_seconds=secs)
            elif r < 0.13 and video_n < 3:
                video_n += 1
                rel = f"video_files/video_{video_n}@{t:%d-%m-%Y_%H-%M-%S}.mp4"
                size, thumb = video(root / rel, 3, "640x360")
                mid = msg(p, plain("Запись показа приложения"), file=rel, file_size=size, file_name=f"demo-{video_n}.mp4",
                          thumbnail=str(thumb.relative_to(root)), thumbnail_file_size=thumb.stat().st_size, media_type="video_file",
                          mime_type="video/mp4", duration_seconds=3, width=640, height=360)
            elif r < 0.15 and round_n < 2:
                round_n += 1
                rel = f"round_video_messages/file_{round_n}@{t:%d-%m-%Y_%H-%M-%S}.mp4"
                size, thumb = video(root / rel, 2, "240x240")
                mid = msg(p, [], file=rel, file_size=size, thumbnail=str(thumb.relative_to(root)), thumbnail_file_size=thumb.stat().st_size,
                          media_type="video_message", mime_type="video/mp4", duration_seconds=2, width=240, height=240)
            elif r < 0.18 and sticker_n < 6:
                sticker_n += 1
                rel = f"stickers/sticker ({sticker_n}).webp"
                mid = msg(p, [], file=rel, file_size=sticker(root / rel, sticker_n), media_type="sticker",
                          sticker_emoji=R.choice(["😀", "👍", "😎", "🙈"]), width=512, height=512)
            elif r < 0.20 and file_n < 4:
                file_n += 1
                name = ["Требования к проекту.txt", "План записки.md", "Схема БД.pdf", "Таблица задач.csv"][file_n - 1]
                rel = f"files/{name}"
                (root / "files").mkdir(exist_ok=True)
                if name.endswith(".pdf"):
                    img = Image.new("RGB", (595, 842), "white")
                    ImageDraw.Draw(img).rectangle([60, 80, 535, 400], outline="black", width=3)
                    img.save(root / rel, "PDF")
                else:
                    (root / rel).write_text("Тестовый файл синтетического чата.\n" * 5, encoding="utf-8")
                mid = msg(p, plain("Держите"), file=rel, file_name=name, file_size=(root / rel).stat().st_size,
                          mime_type={"txt": "text/plain", "md": "text/markdown", "pdf": "application/pdf", "csv": "text/csv"}[name.rsplit(".", 1)[1]])
            elif r < 0.22:
                mid = msg(p, text_entities(R.randint(0, 4)))
            elif r < 0.24 and last_ids:
                mid = msg(p, plain(R.choice(TOPICS)), forwarded_from=R.choice(["Новости факультета", "Деканат ФИТ"]))
            elif r < 0.45 and last_ids:
                mid = msg(p, plain(R.choice(REPLIES)), reply_to_message_id=R.choice(last_ids[-6:]))
            else:
                mid = msg(p, plain(R.choice(TOPICS)))
            last_ids.append(mid)
            if pinned is None and day > 10:
                t += dt.timedelta(minutes=1)
                pinned = mid
                service(owner, "pin_message", message_id=mid)
    data = {"name": "Курсовой проект · защита", "type": "private_supergroup", "id": 1000000001, "messages": msgs}
    (root / "result.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    return len(msgs)


# ---- маленький канал (как у преподавателя: подписи, опрос, свои эмодзи, не выгруженный файл) ----

def channel(root: Path):
    if root.exists():
        shutil.rmtree(root)
    root.mkdir(parents=True)
    cid, name = "channel2000000002", "Заметки о C#"
    t = dt.datetime(2025, 1, 10, 10, 0)

    def base(i, extra):
        nonlocal t
        t += dt.timedelta(days=R.randint(1, 9), minutes=R.randint(0, 600))
        m = {"id": i, "type": "message", "date": t.strftime("%Y-%m-%dT%H:%M:%S"), "date_unixtime": str(int(t.timestamp())),
             "from": name, "from_id": cid}
        m.update(extra)
        m.setdefault("text", "")
        m.setdefault("text_entities", [])
        return m

    rel = "photos/photo_1@10-01-2025_10-00-00.jpg"
    size = picture(root / rel, 800, 600, 99)
    msgs = [
        {"id": 1, "type": "service", "date": "2025-01-10T09:00:00", "date_unixtime": "1736488800", "actor": name, "actor_id": cid,
         "action": "create_channel", "title": name, "text": "", "text_entities": []},
        base(2, {"text_entities": [{"type": "custom_emoji", "text": "🌟", "document_id": "stickers/sticker.webp"},
                                    {"type": "bold", "text": "Привет!"}, {"type": "plain", "text": " Здесь — короткие заметки о C#."}],
                 "author": "Редактор", "reactions": [{"type": "emoji", "count": 3, "emoji": "❤"},
                                                     {"type": "custom_emoji", "count": 2, "document_id": "stickers/sticker.webp"}]}),
        base(3, {"photo": rel, "photo_file_size": size, "width": 800, "height": 600,
                 "text_entities": plain("Схема работы сборщика мусора")}),
        base(4, {"poll": {"question": "Что разобрать дальше?", "closed": False, "total_voters": 10,
                          "answers": [{"text": "Span<T>", "voters": 6, "chosen": False}, {"text": "Async streams", "voters": 4, "chosen": True}]}}),
        base(5, {"file": "(File exceeds maximum size. Change data exporting settings to download.)", "file_name": "lecture.mov",
                 "file_size": 105_000_000, "thumbnail": "(File exceeds maximum size. Change data exporting settings to download.)",
                 "media_type": "video_file", "mime_type": "video/mp4", "duration_seconds": 127, "width": 848, "height": 464}),
        base(6, {"text_entities": [{"type": "plain", "text": "Пример: "}, {"type": "code", "text": "await foreach"},
                                    {"type": "plain", "text": " — подробнее "}, {"type": "text_link", "text": "в документации", "href": "https://learn.microsoft.com/dotnet/csharp/"}],
                 "forwarded_from": "Другой канал", "inline_bot_buttons": [[{"type": "url", "text": "Открыть", "data": "https://example.com/open"}]]}),
        base(7, {"text_entities": plain("Ответ на вопрос из опроса"), "reply_to_message_id": 4}),
    ]
    for m in msgs:
        if m["type"] == "message":
            m["text"] = text_field(m["text_entities"])
    data = {"name": name, "type": "public_channel", "id": 2000000002, "messages": msgs}
    (root / "result.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    (root / "stickers").mkdir(exist_ok=True)
    sticker(root / "stickers" / "sticker.webp", 7)
    return len(msgs)


if __name__ == "__main__":
    n1 = group(OUT / "group")
    n2 = channel(OUT / "channel")
    print(f"group: {n1} сообщений, channel: {n2} → {OUT}")
