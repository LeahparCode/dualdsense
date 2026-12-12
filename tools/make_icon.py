"""Gera src/DualDsense.App/Assets/DualDsense.ico. Uso: python3 tools/make_icon.py"""
from pathlib import Path
from PIL import Image, ImageDraw

S = 1024
BG = (18, 21, 28, 255)
ACCENT = (47, 107, 255, 255)
LIGHT = (234, 238, 247, 255)


def draw() -> Image.Image:
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((32, 32, S - 32, S - 32), radius=220, fill=BG)

    # Corpo do controle e as duas empunhaduras.
    d.rounded_rectangle((170, 330, 854, 640), radius=150, fill=ACCENT)
    d.ellipse((150, 470, 420, 820), fill=ACCENT)
    d.ellipse((604, 470, 874, 820), fill=ACCENT)
    # Barra de luz / touchpad.
    d.rounded_rectangle((392, 360, 632, 470), radius=40, fill=BG)
    d.rounded_rectangle((420, 386, 604, 398), radius=6, fill=LIGHT)
    # Analógicos.
    d.ellipse((310, 520, 410, 620), fill=BG)
    d.ellipse((614, 520, 714, 620), fill=BG)
    # Direcional e botões.
    d.rounded_rectangle((246, 400, 282, 500), radius=10, fill=LIGHT)
    d.rounded_rectangle((214, 432, 314, 468), radius=10, fill=LIGHT)
    for cx, cy in ((780, 410), (780, 490), (740, 450), (820, 450)):
        d.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), fill=LIGHT)
    return img


def main() -> None:
    out = Path(__file__).resolve().parent.parent / "src" / "DualDsense.App" / "Assets" / "DualDsense.ico"
    out.parent.mkdir(parents=True, exist_ok=True)
    big = draw()
    sizes = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]
    big.resize((256, 256), Image.LANCZOS).save(out, format="ICO", sizes=sizes)
    print(out)


if __name__ == "__main__":
    main()
