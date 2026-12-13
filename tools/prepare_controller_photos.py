"""
Prepara as fotos dos controles para o app (registro do processo, para refazer com fotos novas).

Entrada: fotos de frente com fundo transparente (PNG/WebP) e fotos de cima com fundo branco.
Saída: src/DualDsense.App/Assets/Controllers/{DualSense,DualShock4}{Front,Top}.png

Dependências só para este script: pip install pillow "rembg[cpu]"
Uso: python3 tools/prepare_controller_photos.py ds-frente ds4-frente ds-topo ds4-topo

- DualSense de frente: já vem recortado; só corta as margens.
- DualShock 4 de frente: a foto traz uma sombra cinza quase opaca embaixo. Em cima vale a
  transparência original; abaixo da linha y=430, vale a máscara do modelo u2net (rembg), que
  separa a ponta das empunhaduras da sombra (as duas têm o mesmo tom de cinza).
- Fotos de cima: fundo branco removido com o modelo isnet-general-use (rembg).
Depois de trocar as fotos, ajuste as posições dos botões em tools/controller_photos.py.
"""
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw
from rembg import new_session, remove

OUT = Path(__file__).resolve().parent.parent / "src" / "DualDsense.App" / "Assets" / "Controllers"
MAX_FRONT = 760
MAX_TOP = 560


def crop(im: Image.Image, max_w: int, pad: int = 4) -> Image.Image:
    box = im.getchannel("A").point(lambda v: 255 if v > 30 else 0).getbbox()
    im = im.crop((box[0] - pad, box[1] - pad, box[2] + pad, box[3] + pad))
    if im.width > max_w:
        im = im.resize((max_w, round(im.height * max_w / im.width)), Image.LANCZOS)
    return im


def on_white(im: Image.Image) -> Image.Image:
    bg = Image.new("RGBA", im.size, (255, 255, 255, 255))
    bg.alpha_composite(im)
    return bg


def main(ds_front: str, ds4_front: str, ds_top: str, ds4_top: str) -> None:
    OUT.mkdir(parents=True, exist_ok=True)

    crop(Image.open(ds_front).convert("RGBA"), MAX_FRONT).save(OUT / "DualSenseFront.png", optimize=True)

    im = Image.open(ds4_front).convert("RGBA")
    w, h = im.size
    alpha = im.getchannel("A")
    mask = remove(on_white(im), session=new_session("u2net"), only_mask=True, post_process_mask=True).convert("L")
    zone = Image.new("L", (w, h), 0)
    ImageDraw.Draw(zone).rectangle((0, 430, w, h), fill=255)
    alpha = ImageChops.lighter(ImageChops.multiply(alpha, ImageChops.invert(zone)),
                               ImageChops.multiply(ImageChops.multiply(alpha, mask), zone))
    im.putalpha(alpha)
    crop(im, MAX_FRONT).save(OUT / "DualShock4Front.png", optimize=True)

    session = new_session("isnet-general-use")
    for src, name in ((ds_top, "DualSenseTop"), (ds4_top, "DualShock4Top")):
        cut = remove(Image.open(src).convert("RGBA"), session=session, post_process_mask=True)
        crop(cut, MAX_TOP, pad=3).save(OUT / f"{name}.png", optimize=True)

    print("Fotos salvas em", OUT)


if __name__ == "__main__":
    main(*sys.argv[1:5])
