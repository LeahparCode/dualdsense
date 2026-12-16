"""
Gera as máscaras da barra de luz de cada foto (Assets/Controllers/*Light.png e *Glow.png).

O app pinta essas máscaras com a cor atual da barra de luz, então o brilho segue exatamente as
faixas azuis da foto. Rode de novo se trocar as fotos:
    python3 tools/make_light_masks.py src/DualDsense.App/Assets/Controllers src/DualDsense.App/Assets/Controllers
"""
import sys
from PIL import Image, ImageFilter
SRC = sys.argv[1]
OUT = sys.argv[2]
# Região da barra de luz em cada foto (x1, y1, x2, y2), para não pegar símbolos azuis.
REGIONS = {
    # Duas faixas, sem o centro abaixo do touchpad (ali ficam os LEDs de jogador).
    "DualSenseFront": [(195, 20, 262, 175), (424, 20, 492, 175)],
    "DualShock4Front": [(240, 38, 450, 62)],
    "DualSenseTop": [(145, 45, 405, 100)],
    "DualShock4Top": [(150, 110, 360, 160)],
}
for name, regions in REGIONS.items():
    im = Image.open(f"{SRC}/{name}.png").convert("RGBA")
    w, h = im.size
    mask = Image.new("L", (w, h), 0)
    px = im.load(); mp = mask.load()
    for (x1, y1, x2, y2) in regions:
        for y in range(max(0, y1), min(h, y2)):
            for x in range(max(0, x1), min(w, x2)):
                r, g, b, a = px[x, y]
                if a < 60:
                    continue
                # Quanto mais azul em relação ao resto, mais forte a máscara (bordas suaves).
                strength = (b - max(r, g) - 15) * 5
                if strength > 0:
                    mp[x, y] = min(255, strength)
    mask = mask.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.6))
    white = Image.new("RGBA", (w, h), (255, 255, 255, 0)); white.putalpha(mask)
    white.save(f"{OUT}/{name}Light.png", optimize=True)
    glow = mask.filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(6))
    gw = Image.new("RGBA", (w, h), (255, 255, 255, 0)); gw.putalpha(glow)
    gw.save(f"{OUT}/{name}Glow.png", optimize=True)
    print(name, "luz", mask.getbbox(), "brilho", glow.getbbox())
