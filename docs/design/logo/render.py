#!/usr/bin/env python3
"""Иконки Teletome из одного исходника teletome.svg: PNG всех размеров, .ico для Windows, значки приложения и Android,
картинки для записки и документации. Рисует браузер (Playwright) — векторного конвертера в системе нет.
    uv run --with playwright==1.65.2 --with pillow python docs/design/logo/render.py"""
from pathlib import Path
from PIL import Image
from playwright.sync_api import sync_playwright

here = Path(__file__).resolve().parent
root = here.parents[2]
svg = (here / "teletome.svg").read_text(encoding="utf-8")
out = here / "png"
out.mkdir(exist_ok=True)
sizes = [16, 24, 32, 48, 64, 128, 150, 192, 256, 512, 1024]
with sync_playwright() as p:
    b = p.chromium.launch()
    for s in sizes:
        pg = b.new_page(viewport={"width": s, "height": s})
        pg.set_content(f'<html><body style="margin:0;background:transparent">{svg.replace("<svg ", f"<svg width=\"{s}\" height=\"{s}\" ", 1)}</body></html>')
        pg.screenshot(path=str(out / f"teletome-{s}.png"), omit_background=True, clip={"x": 0, "y": 0, "width": s, "height": s})
        pg.close()
    b.close()
png = lambda s: Image.open(out / f"teletome-{s}.png")
png(256).save(root / "src/Teletome.App/Assets/Icon.png")
png(192).save(root / "src/Teletome.App.Android/Icon.png")
png(512).save(root / "docs/design/logo-512.png")
# .ico: каждый размер — свой отрисованный кадр, а не уменьшенный 256
ico = [png(s) for s in (16, 24, 32, 48, 64, 128, 256)]
ico[-1].save(root / "src/Teletome.App/Assets/teletome.ico", sizes=[i.size for i in ico], append_images=ico[:-1])
print("готово:", ", ".join(str(s) for s in sizes))
