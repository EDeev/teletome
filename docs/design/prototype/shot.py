#!/usr/bin/env python3
"""Снимки интерактивного макета без участия человека: открыть, нажать, снять окно.
    uv run --with playwright==1.65.2 python shot.py <папка> <имя> "<параметры url>" [шаги...]
Шаги: click:<css> · rclick:<css> · type:<текст> · key:<клавиша> · scroll:<доля 0..1> · wait:<мс> · eval:<js>
Снимается рамка окна (.win или .phone); ошибки консоли печатаются. Сервер: python3 -m http.server 8765 в docs/design."""
import sys
from playwright.sync_api import sync_playwright

out_dir, name, query, *steps = sys.argv[1:]
errors = []
with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_page(viewport={"width": 1400, "height": 1200}, device_scale_factor=1)
    pg.on("console", lambda m: errors.append(m.text) if m.type == "error" else None)
    pg.on("pageerror", lambda e: errors.append(str(e)))
    pg.goto(f"http://127.0.0.1:8765/prototype/?{query}")
    pg.wait_for_function("window.__ready === true", timeout=15000)
    pg.wait_for_timeout(1200)
    for s in steps:
        kind, _, arg = s.partition(":")
        if kind == "click": pg.click(arg, timeout=5000)
        elif kind == "rclick": pg.click(arg, button="right", timeout=5000)
        elif kind == "type": pg.keyboard.type(arg)
        elif kind == "key": pg.keyboard.press(arg)
        elif kind == "scroll": pg.eval_on_selector(".feed", f"f => {{ f.scrollTop = (f.scrollHeight - f.clientHeight) * {arg}; f.dispatchEvent(new Event('scroll')); }}")
        elif kind == "wait": pg.wait_for_timeout(int(arg))
        elif kind == "eval": pg.evaluate(arg)
        pg.wait_for_timeout(350)
    pg.wait_for_timeout(500)
    pg.evaluate("document.querySelector('.mk').style.position='static'")
    frames = pg.query_selector_all(".win, .phone")
    for i, f in enumerate(frames):
        f.screenshot(path=f"{out_dir}/{name}{'' if len(frames) == 1 else '-' + str(i)}.png")
    b.close()
for e in errors:
    print("ОШИБКА:", e)
