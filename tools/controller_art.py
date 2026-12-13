"""
Desenho vetorial (original) do DualSense e do DualShock 4, vistos de frente.

Gera src/DualDsense.App/UI/Controls/ControllerShapes.g.cs com os contornos em formato de
caminho SVG (M/L/C/Q/Z), que o app converte em GraphicsPath, e uma prévia em SVG para conferir.

Uso: python3 tools/controller_art.py [prévia.svg]
Quadro de 600 x 340. Os contornos são desenhados pela metade direita e espelhados.
"""
import sys
from pathlib import Path

W = 600


def mirror_x(p):
    return (W - p[0], p[1])


def fmt(p):
    return f"{p[0]:g} {p[1]:g}"


def symmetric(start, segments):
    """start = ponto no eixo central; segments = ('C', c1, c2, fim) ou ('L', fim) da metade direita
    até voltar ao eixo; a metade esquerda é o espelho, percorrida ao contrário."""
    out = [f"M {fmt(start)}"]
    pts = [start]
    for seg in segments:
        if seg[0] == "C":
            out.append(f"C {fmt(seg[1])} {fmt(seg[2])} {fmt(seg[3])}")
        else:
            out.append(f"L {fmt(seg[1])}")
        pts.append(seg[-1])
    for i in range(len(segments) - 1, -1, -1):
        seg = segments[i]
        prev = pts[i]
        if seg[0] == "C":
            out.append(f"C {fmt(mirror_x(seg[2]))} {fmt(mirror_x(seg[1]))} {fmt(mirror_x(prev))}")
        else:
            out.append(f"L {fmt(mirror_x(prev))}")
    out.append("Z")
    return " ".join(out)


def rounded_trapezoid(x1, x2, top, bottom, inset, r):
    """Touchpad: mais largo em cima, cantos arredondados."""
    return (
        f"M {x1 + r} {top} L {x2 - r} {top} Q {x2} {top} {x2 - 0.5} {top + r} "
        f"L {x2 - inset} {bottom - r} Q {x2 - inset - 0.5} {bottom} {x2 - inset - r} {bottom} "
        f"L {x1 + inset + r} {bottom} Q {x1 + inset + 0.5} {bottom} {x1 + inset} {bottom - r} "
        f"L {x1 + 0.5} {top + r} Q {x1} {top} {x1 + r} {top} Z"
    )


def bumper(x1, x2, y, h):
    """L1/R1: aba arredondada sobre o ombro."""
    r = h / 2
    return (
        f"M {x1 + r} {y} L {x2 - r} {y} Q {x2} {y} {x2} {y + r} Q {x2} {y + h} {x2 - r} {y + h} "
        f"L {x1 + r} {y + h} Q {x1} {y + h} {x1} {y + r} Q {x1} {y} {x1 + r} {y} Z"
    )


# ---------------------------------------------------------------- DualSense
# Corpo branco com ombros altos, empunhaduras longas; touchpad branco grande encostado no topo;
# parte preta embaixo do touchpad que desce pelo lado de dentro das empunhaduras.
DUALSENSE = {
    "Body": symmetric((300, 50), [
        ("C", (350, 50), (398, 47), (430, 40)),
        ("C", (468, 30), (528, 27), (555, 50)),
        ("C", (580, 72), (593, 136), (597, 198)),
        ("C", (601, 260), (592, 314), (558, 328)),
        ("C", (532, 337), (506, 322), (494, 297)),
        ("C", (479, 264), (462, 237), (438, 229)),
        ("C", (408, 220), (340, 223), (300, 223)),
    ]),
    # Preenchida recortada pelo corpo: o que passa da borda não aparece.
    "Plate": symmetric((300, 151), [
        ("L", (380, 151)),
        ("C", (397, 176), (424, 197), (450, 212)),
        ("C", (480, 232), (503, 266), (520, 302)),
        ("C", (532, 326), (546, 340), (566, 350)),
        ("L", (300, 350)),
    ]),
    "Touchpad": rounded_trapezoid(214, 386, 52, 151, 7, 12),
    "LightLeft": "M 210 56 C 204 92 205 126 219 156",
    "LightRight": "M 390 56 C 396 92 395 126 381 156",
    "L1": bumper(56, 160, 25, 16),
    "R1": bumper(440, 544, 25, 16),
}

# ---------------------------------------------------------------- DualShock 4
# Corpo preto mais compacto, empunhaduras curtas e arredondadas; touchpad escuro com a barra
# de luz na borda de cima; direcional e botões de ação em rebaixos redondos.
DUALSHOCK4 = {
    "Body": symmetric((300, 60), [
        ("C", (350, 60), (398, 57), (420, 50)),
        ("C", (452, 40), (518, 34), (548, 52)),
        ("C", (573, 68), (587, 120), (589, 168)),
        ("C", (592, 230), (578, 292), (545, 305)),
        ("C", (519, 315), (498, 300), (488, 278)),
        ("C", (474, 250), (458, 232), (429, 227)),
        ("C", (399, 222), (340, 226), (300, 226)),
    ]),
    "Plate": "",
    "Touchpad": rounded_trapezoid(232, 368, 62, 130, 5, 9),
    "LightLeft": "M 240 57 L 360 57",
    "LightRight": "",
    "L1": bumper(58, 158, 36, 15),
    "R1": bumper(442, 542, 36, 15),
}

# Centro de cada peça. dpadSize = distância do centro até a ponta de cada seta.
LAYOUT = {
    "DualSense": dict(dpad=(146, 120), face=(454, 120), lstick=(236, 192), rstick=(364, 192),
                      ps=(300, 200), mute=(300, 219), create=(196, 76), options=(404, 76),
                      leds=(300, 161), speaker=None, recessLeft=None, recessRight=None),
    "DualShock4": dict(dpad=(150, 118), face=(450, 118), lstick=(240, 190), rstick=(360, 190),
                       ps=(300, 198), mute=None, create=(214, 72), options=(386, 72),
                       leds=None, speaker=(300, 150), recessLeft=(150, 118), recessRight=(450, 118)),
}


def dpad_polygons(cx, cy):
    """Quatro setas separadas: retângulo com a ponta virada para o centro."""
    def up(x, y):
        return [(x - 11, y - 38), (x + 11, y - 38), (x + 11, y - 17), (x, y - 7), (x - 11, y - 17)]

    def rot(points, quarter):
        out = []
        for (x, y) in points:
            dx, dy = x - cx, y - cy
            for _ in range(quarter):
                dx, dy = -dy, dx
            out.append((cx + dx, cy + dy))
        return out

    base = up(cx, cy)
    return {"up": base, "right": rot(base, 1), "down": rot(base, 2), "left": rot(base, 3)}


def csharp():
    lines = [
        "// <auto-generated>Gerado por tools/controller_art.py. Não edite à mão.</auto-generated>",
        "namespace DualDsense.App.UI.Controls;",
        "",
        "internal static class ControllerShapes",
        "{",
        "    public const float Width = 600f;",
        "    public const float Height = 340f;",
        "",
    ]
    for model, shapes in (("DualSense", DUALSENSE), ("DualShock4", DUALSHOCK4)):
        for name, d in shapes.items():
            lines.append(f'    public const string {model}{name} = "{d}";')
        for key, value in LAYOUT[model].items():
            name = key[0].upper() + key[1:]
            if value is None:
                lines.append(f"    public static readonly PointF? {model}{name}Center = null;")
            else:
                lines.append(f"    public static readonly PointF? {model}{name}Center = new PointF({value[0]}f, {value[1]}f);")
        lines.append("")

    lines.append("    public static readonly IReadOnlyDictionary<string, string> Paths = new Dictionary<string, string>")
    lines.append("    {")
    for model, shapes in (("DualSense", DUALSENSE), ("DualShock4", DUALSHOCK4)):
        for name in shapes:
            lines.append(f'        ["{model}{name}"] = {model}{name},')
    lines.append("    };")
    lines.append("")
    lines.append("    public static readonly IReadOnlyDictionary<string, PointF?> Points = new Dictionary<string, PointF?>")
    lines.append("    {")
    for model in ("DualSense", "DualShock4"):
        for key in LAYOUT[model]:
            name = key[0].upper() + key[1:]
            lines.append(f'        ["{model}{name}"] = {model}{name}Center,')
    lines.append("    };")
    lines.append("}")
    return "\n".join(lines) + "\n"


def preview(path, light=True):
    body_ds, plate, line = ("#f4f5f8", "#1b1e26", "#c9ced8") if light else ("#3e4658", "#14171e", "#4a5266")
    parts = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1240 380" width="1240" height="380" style="background:%s">' % ("#ffffff" if light else "#191d26")]
    for i, (model, shapes) in enumerate((("DualSense", DUALSENSE), ("DualShock4", DUALSHOCK4))):
        lay = LAYOUT[model]
        ds = model == "DualSense"
        body = body_ds if ds else "#2a2e38"
        btn = "#e6e8ee" if ds else "#353a46"
        parts.append(f'<g transform="translate({i * 620 + 10} 18)">')
        parts.append(f'<clipPath id="c{i}"><path d="{shapes["Body"]}"/></clipPath>')
        for key in ("L1", "R1"):
            parts.append(f'<path d="{shapes[key]}" fill="{body}" stroke="{line}" stroke-width="1.5"/>')
        parts.append(f'<path d="{shapes["Body"]}" fill="{body}" stroke="{line}" stroke-width="2"/>')
        if shapes["Plate"]:
            parts.append(f'<path d="{shapes["Plate"]}" fill="{plate}" clip-path="url(#c{i})"/>')
        tp = "#eceef3" if ds else "#1f222a"
        parts.append(f'<path d="{shapes["Touchpad"]}" fill="{tp}" stroke="{line}" stroke-width="1.5"/>')
        for key in ("LightLeft", "LightRight"):
            if shapes[key]:
                parts.append(f'<path d="{shapes[key]}" fill="none" stroke="#2f6bff" stroke-width="4" stroke-linecap="round"/>')
        for key in ("recessLeft", "recessRight"):
            if lay[key]:
                x, y = lay[key]
                parts.append(f'<circle cx="{x}" cy="{y}" r="50" fill="#1f222a"/>')
        for name, poly in dpad_polygons(*lay["dpad"]).items():
            pts = " ".join(f"{x:g},{y:g}" for x, y in poly)
            parts.append(f'<polygon points="{pts}" fill="{btn}" stroke="{line}" stroke-linejoin="round"/>')
        x, y = lay["face"]
        for dx, dy in ((0, -30), (0, 30), (-30, 0), (30, 0)):
            parts.append(f'<circle cx="{x + dx}" cy="{y + dy}" r="13.5" fill="{btn}" stroke="{line}"/>')
        for key in ("lstick", "rstick"):
            x, y = lay[key]
            parts.append(f'<circle cx="{x}" cy="{y}" r="31" fill="#11131a"/><circle cx="{x}" cy="{y}" r="20" fill="#2a2e38" stroke="#555c6c"/>')
        x, y = lay["ps"]
        parts.append(f'<circle cx="{x}" cy="{y}" r="10" fill="#2a2e38" stroke="#555c6c"/>')
        for key in ("create", "options"):
            x, y = lay[key]
            parts.append(f'<rect x="{x - 4}" y="{y - 9}" width="8" height="18" rx="4" fill="{btn}" stroke="{line}"/>')
        if lay["mute"]:
            x, y = lay["mute"]
            parts.append(f'<rect x="{x - 10}" y="{y - 3}" width="20" height="6" rx="3" fill="#2a2e38"/>')
        if lay["leds"]:
            x, y = lay["leds"]
            for k in range(-2, 3):
                parts.append(f'<circle cx="{x + k * 9}" cy="{y}" r="2.4" fill="#ffffff"/>')
        if lay["speaker"]:
            x, y = lay["speaker"]
            for k in range(-1, 2):
                parts.append(f'<rect x="{x - 12}" y="{y + k * 6 - 1}" width="24" height="2" rx="1" fill="#11131a"/>')
        parts.append(f'<text x="300" y="356" fill="#969eb2" font-family="sans-serif" font-size="16" text-anchor="middle">{model}</text>')
        parts.append("</g>")
    parts.append("</svg>")
    Path(path).write_text("\n".join(parts))


def main():
    root = Path(__file__).resolve().parent.parent
    out = root / "src" / "DualDsense.App" / "UI" / "Controls" / "ControllerShapes.g.cs"
    out.write_text(csharp())
    print(out)
    if len(sys.argv) > 1:
        preview(sys.argv[1], light="--escuro" not in sys.argv)
        print(sys.argv[1])


if __name__ == "__main__":
    main()
