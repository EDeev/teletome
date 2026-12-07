#!/usr/bin/env python3
"""Синтетический канал для интерактивного макета: ~140 постов за два года — советы с кодом, ссылки, рубрики, фото, опросы,
файлы (часть не выгружена), пересылки и реакции. Картинки — из генератора тестов (tools/make-sample). Запуск:
    python3 make_channel.py data/channel
Результат одинаковый при каждом запуске (seed)."""
import datetime as dt
import json
import random
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "tools" / "make-sample"))
from make_sample import picture, sticker, text_field, plain  # noqa: E402

R = random.Random(20261204)
OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "data/channel")
CID, NAME = "channel2000000002", "Заметки о C#"

TIPS = [
    ("Span<T> без лишних копий", "Срез массива через {code} не копирует данные — это окно в ту же память.", "AsSpan(2, 5)", "span"),
    ("Сопоставление с образцом", "Свойства можно проверять прямо в условии: {code}.", "if (user is { Age: >= 18, IsActive: true })", "patterns"),
    ("Асинхронные потоки", "Читаем данные по мере поступления: {code}.", "await foreach (var row in ReadAsync())", "async"),
    ("Записи вместо классов", "Для неизменяемых данных — {code}: сравнение по значению и with-выражения.", "record Point(int X, int Y);", "records"),
    ("LINQ: не считайте дважды", "{code} перебирает коллекцию заново на каждый вызов — сохраните результат в список.", "query.Count()", "linq"),
    ("Строки без аллокаций", "Интерполяция в {code} пишет прямо в буфер.", "string.Create(...)", "perf"),
    ("Первичные конструкторы", "Параметры доступны во всём классе: {code}.", "class Repo(IDb db) { ... }", "csharp12"),
    ("Коллекции одним выражением", "Массив, список и Span создаются одинаково: {code}.", "int[] a = [1, 2, 3];", "csharp12"),
    ("Отмена операций", "Передавайте {code} до самого нижнего вызова — иначе отмена не сработает.", "CancellationToken", "async"),
    ("Пул массивов", "Большие временные буферы берите из {code}.", "ArrayPool<byte>.Shared.Rent(4096)", "perf"),
    ("Ленивые значения", "{code} создаёт объект при первом обращении и потокобезопасен по умолчанию.", "Lazy<T>", "patterns"),
    ("Глобальные using", "Общие пространства имён — один раз на проект: {code}.", "global using System.Text;", "csharp10"),
    ("Обязательные свойства", "{code} заставит заполнить свойство при создании объекта.", "required string Name { get; init; }", "csharp11"),
    ("Сырые строки", "JSON и SQL без экранирования — тройные кавычки {code}.", '"""{ "a": 1 }"""', "csharp11"),
    ("Частичные свойства", "Генераторы кода теперь умеют и свойства: {code}.", "partial string Title { get; set; }", "dotnet10"),
    ("Поле field", "Доступ к скрытому полю автосвойства без объявления: {code}.", "set => field = value.Trim();", "dotnet10"),
]
NEWS = [
    ("Вышел .NET 10", "Долгосрочная поддержка на три года. Главное — в обзоре:", "https://devblogs.microsoft.com/dotnet/announcing-dotnet-10/", "новости"),
    ("Обновление Avalonia", "Новая версия кроссплатформенного интерфейса для .NET:", "https://avaloniaui.net/blog", "новости"),
    ("Разбор сборщика мусора", "Отличная статья о поколениях и паузах:", "https://habr.com/ru/articles/gc-dotnet/", "статьи"),
    ("Доклад про производительность", "Запись выступления — 40 минут, очень плотно:", "https://www.youtube.com/watch?v=dotnet-perf", "видео"),
    ("Исходники примеров", "Все примеры из постов — в одном репозитории:", "https://github.com/example/csharp-notes", "код"),
    ("Документация по Span", "Официальное руководство с примерами:", "https://learn.microsoft.com/dotnet/standard/memory-and-spans/", "статьи"),
    ("Бенчмарки — правильно", "Как мерить скорость и не обмануть себя:", "https://benchmarkdotnet.org/articles/overview.html", "статьи"),
]
POLLS = [
    ("Что разобрать дальше?", ["Span<T>", "Async streams", "Source generators", "Minimal API"]),
    ("Где вы пишете код?", ["Visual Studio", "Rider", "VS Code"]),
    ("На какой версии .NET ваш проект?", [".NET 8", ".NET 9", ".NET 10", "старше"]),
    ("Формат постов", ["короче", "так же", "длиннее, с разбором"]),
    ("Нужны ли видео?", ["да", "нет", "иногда"]),
    ("Тема следующего месяца", ["производительность", "тестирование", "архитектура"]),
]
EMOJI = ["👍", "❤", "🔥", "👏", "🤔", "😁", "🎉"]
MISSING = "(File exceeds maximum size. Change data exporting settings to download.)"


def reactions(scale):
    k = R.randint(0, 3)
    picks = R.sample(EMOJI, k)
    return [{"type": "emoji", "count": max(1, int(R.expovariate(1 / scale))), "emoji": e} for e in picks]


def main(root: Path):
    if root.exists():
        shutil.rmtree(root)
    (root / "photos").mkdir(parents=True)
    (root / "files").mkdir()
    t = dt.datetime(2024, 12, 2, 10, 0)
    msgs = [{"id": 1, "type": "service", "date": t.strftime("%Y-%m-%dT%H:%M:%S"), "date_unixtime": str(int(t.timestamp())),
             "actor": NAME, "actor_id": CID, "action": "create_channel", "title": NAME, "text": "", "text_entities": []}]
    nid, photo_n = 2, 0
    end = dt.datetime(2026, 11, 28, 20, 0)
    tips, news, polls = list(TIPS), list(NEWS), list(POLLS)
    while t < end:
        # публикуют чаще по будням, утром и вечером
        t += dt.timedelta(days=R.choice([1, 2, 3, 3, 4, 5, 7]))
        t = t.replace(hour=R.choice([9, 10, 10, 11, 13, 18, 19, 20, 21]), minute=R.randint(0, 59))
        if t >= end:
            break
        m = {"id": nid, "type": "message", "date": t.strftime("%Y-%m-%dT%H:%M:%S"), "date_unixtime": str(int(t.timestamp())),
             "from": NAME, "from_id": CID}
        roll = R.random()
        if roll < 0.42:
            title, body, code, tag = tips[(nid * 7) % len(tips)]
            before, after = body.split("{code}")
            ents = [{"type": "bold", "text": title}, {"type": "plain", "text": "\n\n" + before}, {"type": "code", "text": code},
                    {"type": "plain", "text": after + "\n\n"}, {"type": "hashtag", "text": "#" + tag}]
            if R.random() < 0.3:
                ents[-1:-1] = [{"type": "pre", "text": code + "\n// подробнее — в следующем посте", "language": "csharp"}, {"type": "plain", "text": "\n"}]
            m["text_entities"] = ents
        elif roll < 0.62:
            title, body, url, tag = news[(nid * 3) % len(news)]
            m["text_entities"] = [{"type": "bold", "text": title}, {"type": "plain", "text": "\n" + body + " "},
                                  {"type": "link", "text": url}, {"type": "plain", "text": "\n\n"}, {"type": "hashtag", "text": "#" + tag}]
        elif roll < 0.80:
            photo_n += 1
            rel = f"photos/photo_{photo_n}@{t:%d-%m-%Y_%H-%M-%S}.jpg"
            w, h = R.choice([(1280, 720), (1080, 1080), (960, 1280), (1280, 960)])
            size = picture(root / rel, w // 2, h // 2, 500 + photo_n)
            m.update({"photo": rel, "photo_file_size": size, "width": w // 2, "height": h // 2})
            title, _, _, tag = tips[(nid * 5) % len(tips)]
            m["text_entities"] = [{"type": "plain", "text": f"Шпаргалка: {title.lower()} "}, {"type": "hashtag", "text": "#" + tag}]
        elif roll < 0.86 and polls:
            q, answers = polls.pop(0)
            votes = [R.randint(3, 60) for _ in answers]
            m["poll"] = {"question": q, "closed": True, "total_voters": sum(votes),
                         "answers": [{"text": a, "voters": v, "chosen": False} for a, v in zip(answers, votes)]}
            m["text_entities"] = []
        elif roll < 0.93:
            big = R.random() < 0.35
            name = R.choice(["Шпаргалка по LINQ.pdf", "Примеры к докладу.zip", "Слайды — async.pdf", "Задачи для практики.pdf"])
            if big:
                m.update({"file": MISSING, "file_name": name, "file_size": R.randint(60, 300) * 1_000_000, "mime_type": "application/pdf"})
            else:
                rel = f"files/{name}"
                (root / rel).write_bytes(b"%PDF-1.4 demo\n" * R.randint(200, 2000))
                m.update({"file": rel, "file_name": name, "file_size": (root / rel).stat().st_size, "mime_type": "application/pdf"})
            m["text_entities"] = plain("Материалы к посту выше — сохраняйте")
        else:
            m["forwarded_from"] = R.choice([".NET Digest", "Пишем на C#", "Avalonia по-русски"])
            m["text_entities"] = [{"type": "plain", "text": "Полезное у коллег: "}, {"type": "text_link", "text": "разбор нового релиза",
                                                                                     "href": "https://example.com/release-notes"}]
        m["text"] = text_field(m["text_entities"]) if m["text_entities"] else ""
        if R.random() < 0.08:
            m["edited"] = (t + dt.timedelta(minutes=R.randint(2, 90))).strftime("%Y-%m-%dT%H:%M:%S")
        reacts = reactions(18 + (t.year - 2024) * 10)
        if reacts:
            m["reactions"] = reacts
        msgs.append(m)
        nid += 1
    data = {"name": NAME, "type": "public_channel", "id": 2000000002, "messages": msgs}
    (root / "result.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    sticker(root / "photos" / "avatar.webp", 7)
    return len(msgs)


if __name__ == "__main__":
    print(f"channel: {main(OUT)} постов → {OUT}")
