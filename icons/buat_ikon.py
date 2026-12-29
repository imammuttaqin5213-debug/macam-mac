"""Draws the macOS style dock icons as vectors and renders them to PNG (256 px) with Chrome.

Run: python buat_ikon.py   Output: <name>.png next to this file.
Original drawings; for this PC only.
"""
import math, os, subprocess, sys, tempfile
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"


def tile(r=118, c=128, n=5.0):
    pts = []
    for i in range(180):
        t = 2 * math.pi * i / 180
        x, y = math.cos(t), math.sin(t)
        pts.append(f"{c + r * math.copysign(abs(x) ** (2 / n), x):.2f},{c + r * math.copysign(abs(y) ** (2 / n), y):.2f}")
    return "M" + "L".join(pts) + "Z"


T = tile()
gid = 0


def grad(stops, x1=0, y1=0, x2=0, y2=1):
    """Returns (defs, url) of a linear gradient."""
    global gid
    gid += 1
    s = "".join(f'<stop offset="{i / (len(stops) - 1):.3f}" stop-color="{c}"/>' for i, c in enumerate(stops))
    return f'<linearGradient id="g{gid}" x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}">{s}</linearGradient>', f"url(#g{gid})"


def icon(bg, body, defs=""):
    d, u = grad(bg)
    e, rim = grad(["rgba(255,255,255,.75)", "rgba(255,255,255,.08)", "rgba(255,255,255,.35)"])
    return f"""<svg viewBox="0 0 256 256" width="256" height="256"><defs>{d}{e}{defs}
<clipPath id="c{gid}"><path d="{T}"/></clipPath>
<filter id="s{gid}" x="-30%" y="-30%" width="160%" height="160%"><feDropShadow dx="0" dy="3" stdDeviation="3.5" flood-opacity=".28"/></filter></defs>
<path d="{T}" fill="{u}"/><g clip-path="url(#c{gid})">{body.replace("SH", f"url(#s{gid})")}</g>
<path d="{tile(116.8)}" fill="none" stroke="{rim}" stroke-width="2.2"/></svg>"""


WHITE = ["#ffffff", "#ececf0"]
DARK = ["#3a3a3c", "#141416"]
I = {}


def star(cx, cy, R, r, k=5):
    p = []
    for i in range(2 * k):
        q = R if i % 2 == 0 else r
        a = -math.pi / 2 + i * math.pi / k
        p.append(f"{cx + q * math.cos(a):.1f},{cy + q * math.sin(a):.1f}")
    return " ".join(p)


d, u = grad(["#1fc8ff", "#0a84ff"])
I["finder"] = icon(WHITE, f"""<path d="M147 0 C127 48 118 98 117 142 H142 C142 182 147 222 156 256 H256 V0Z" fill="{u}"/>
<path d="M147 0 C127 48 118 98 117 142 H142 C142 182 147 222 156 256" fill="none" stroke="#1c1c1e" stroke-width="0"/>
<path d="M80 82v22M176 82v22" stroke="#1d1d1f" stroke-width="10" stroke-linecap="round"/>
<path d="M56 164c40 40 104 40 146 0" fill="none" stroke="#1d1d1f" stroke-width="9" stroke-linecap="round"/>""", d)

d, u = grad(["#39c2fb", "#1a6ff0"])
ticks = "".join(f'<path d="M128 40v{12 if i % 3 == 0 else 7}" transform="rotate({i * 10} 128 128)" stroke="#fff" stroke-width="2.4" opacity=".9"/>' for i in range(36))
I["safari"] = icon(WHITE, f"""<circle cx="128" cy="128" r="95" fill="{u}" filter="SH"/>{ticks}
<g transform="rotate(45 128 128)" filter="SH"><path d="M128 44L143 128H113Z" fill="#ff3b30"/><path d="M128 212L143 128H113Z" fill="#fff"/><path d="M128 44L143 128H128Z" fill="#000" opacity=".12"/><path d="M128 212L143 128H128Z" fill="#000" opacity=".08"/></g>""", d)

d, u = grad(["#ffffff", "#dff8e0"])
I["messages"] = icon(["#6bf07a", "#1fc13c"], f"""<path d="M128 56c-50 0-88 30-88 68 0 24 14 43 36 55 0 12-8 22-18 28 20 0 36-7 47-17 8 1 15 2 23 2 50 0 88-30 88-68s-38-68-88-68z" fill="{u}" filter="SH"/>""", d)

d, u = grad(["#ffffff", "#e5defc"])
I["facetime"] = icon(["#6bf07a", "#1fc13c"], f"""<g filter="SH" fill="{u}"><rect x="42" y="78" width="122" height="100" rx="26"/><path d="M174 116l36-26c5-3 10-1 10 5v66c0 6-5 8-10 5l-36-26z"/></g>""", d)

d, u = grad(["#ffffff", "#d9cdfb"])
I["imovie"] = icon(["#8a4bf5", "#4a17c2"], f"""<polygon points="{star(128, 136, 98, 44)}" fill="{u}" stroke="{u}" stroke-width="8" stroke-linejoin="round" filter="SH"/>
<rect x="98" y="118" width="42" height="34" rx="8" fill="#5b23d6"/><path d="M144 132l16-11v28l-16-11z" fill="#5b23d6"/>""", d)

I["freeform"] = icon(["#2c6f8c", "#123848"], """<circle cx="102" cy="148" r="58" fill="#57c4d6" opacity=".62"/><rect x="104" y="46" width="110" height="110" rx="26" fill="#8be0ea" opacity=".5"/>
<path d="M62 152c20-50 40-72 48-66 10 8-22 60-8 64 14 3 34-66 50-62 14 4-14 50 0 54 12 3 22-26 50-34" fill="none" stroke="#d8fbff" stroke-width="13" stroke-linecap="round" filter="SH"/>""")

grid = "".join(f'<path d="M{x} 0V256M0 {x}H256" stroke="#4d5450" stroke-width="1.6" opacity=".7"/>' for x in range(28, 256, 40))
I["activity"] = icon(["#30332f", "#101211"], f"""{grid}<path d="M0 142h34c10 0 12-10 16-46 3-30 8-34 12 0 5 44 8 92 14 92 7 0 10-52 24-52 14 0 18-40 34-40s18 46 34 46 16-18 28-18 14 12 24 12" fill="none" stroke="#41e08d" stroke-width="7" stroke-linecap="round" stroke-linejoin="round" filter="SH"/><circle cx="220" cy="136" r="7" fill="#fff"/>""")

d, u = grad(["#fafafa", "#c9c9ce"])
I["diskutil"] = icon(["#d6d6da", "#9b9ba1"], f"""<path d="M62 60c-34 44-26 104 24 128v68h84v-68c50-24 58-84 24-128l-20 40 4 34-50 28-50-28 4-34z" fill="#6e6e73"/>
<path d="M128 62l48 28v56l-48 28-48-28V90z" fill="{u}" stroke="{u}" stroke-width="8" stroke-linejoin="round" filter="SH"/><circle cx="128" cy="118" r="21" fill="#7c7c82"/><circle cx="128" cy="118" r="9" fill="#e7e7ea"/>""", d)

d, u = grad(["#ffffff", "#b4b4ba"], 0, 0, 1, 1)
I["scripteditor"] = icon(WHITE, f"""<g stroke="#c7c7cc" stroke-width="2"><path d="M40 90L216 178M40 178L216 90M80 30V226M176 30V226" opacity=".55"/></g>
<g filter="SH"><path d="M118 56c18-18 56-16 60 6 3 16-12 26-22 36l-26 26c14 14 34 26 28 46-6 22-42 34-66 20-14-8-12-26 0-28 14-2 14-12 4-22-14-14-26-24-20-42 4-14 26-26 42-42z" fill="{u}" stroke="#a2a2a8" stroke-width="2"/></g>""", d)

d, u = grad(["#ff7a6b", "#f0478f"])
e, v = grad(["#3d9bff", "#d36bf0"], 0, 0, 1, 0)
sq = 'x="-46" y="-46" width="92" height="92" rx="20"'
I["shortcuts"] = icon(["#5a2ca8", "#24104f"], f"""<g transform="translate(128 156) scale(1.18 .8) rotate(45)"><rect {sq} fill="{v}"/></g><g transform="translate(128 102) scale(1.18 .8) rotate(45)" filter="SH"><rect {sq} fill="{u}" opacity=".93"/></g>""", d + e)

d, u = grad(["#ffffff", "#ffd9d2"])
I["games"] = icon(["#ff7a5c", "#e8303a"], f"""<g transform="rotate(45 128 128)" filter="SH"><path d="M128 26c30 24 42 66 36 118H92c-6-52 6-94 36-118z" fill="{u}"/><path d="M92 112c-22 12-30 32-28 62l30-20zM164 112c22 12 30 32 28 62l-30-20z" fill="{u}" opacity=".85"/><circle cx="128" cy="92" r="15" fill="#e8303a"/><path d="M106 160h44c4 26-10 44-22 60-12-16-26-34-22-60z" fill="#ffd0c4" opacity=".8"/></g>""", d)

I["terminal"] = icon(DARK, """<path d="M52 66l38 26-38 26" fill="none" stroke="#fff" stroke-width="13" stroke-linecap="round" stroke-linejoin="round"/><path d="M104 128h52" stroke="#d1d1d6" stroke-width="11" stroke-linecap="round"/>""")

I["appstore"] = icon(["#27c0fb", "#1b5df5"], """<g stroke="#fff" stroke-width="20" stroke-linecap="round" filter="SH"><path d="M118 62L176 178" opacity=".95"/><path d="M140 62L82 178" opacity=".85"/><path d="M50 150H206" opacity=".9"/></g>""")

d, u = grad(["#ff5a6e", "#ee1f3c"])
I["news"] = icon(WHITE, f"""<clipPath id="nw"><rect x="56" y="56" width="144" height="144" rx="12"/></clipPath><g clip-path="url(#nw)" fill="{u}"><path d="M56 56h50l94 94v50h-50L56 106z"/><path d="M134 56h66v66z"/><path d="M56 134v66h66z"/></g>""", d)

I["siri"] = icon(["#2b2b30", "#0a0a0d"], """<radialGradient id="sr"><stop offset="0" stop-color="#fff"/><stop offset=".25" stop-color="#8fe6ff"/><stop offset=".55" stop-color="#5b62ff"/><stop offset=".82" stop-color="#e145b8"/><stop offset="1" stop-color="#2a1240"/></radialGradient>
<circle cx="128" cy="128" r="84" fill="url(#sr)"/><path d="M46 134c34-46 58 28 88-6s48-24 76 4c-20 40-50 6-80 26s-62 24-84-24z" fill="#fff" opacity=".5"/><path d="M50 116c30 30 56-34 86-6s46 30 72 10" fill="none" stroke="#aef4ff" stroke-width="7" opacity=".8"/>""")

d, u = grad(["#ffffff", "#e3e3ea"])
I["automator"] = icon(["#cfcfe6", "#a4a4c4"], f"""<rect x="110" y="156" width="36" height="28" fill="#77778a"/><path d="M34 256c4-54 40-76 94-76s90 22 94 76z" fill="{u}"/><g filter="SH"><rect x="54" y="42" width="148" height="122" rx="54" fill="{u}"/></g><rect x="78" y="78" width="100" height="52" rx="26" fill="#23233a"/><rect x="92" y="90" width="72" height="28" rx="14" fill="#5cd0ff"/>""", d)

hammer = """<g transform="rotate(42 128 128)" filter="SH"><rect x="114" y="92" width="28" height="132" rx="12" fill="#1f2024"/><rect x="118" y="78" width="20" height="36" fill="#6f7178"/><path d="M76 54c26-16 62-16 84-8h24v40h-24c-8 0-10-6-18-6h-28c-14 0-26-10-46-6 0-8 2-14 8-20z" fill="#33353b"/><rect x="184" y="42" width="14" height="48" rx="5" fill="#1f2024"/></g>"""
lines = "".join(f'<path d="M{x} 0V256M0 {x}H256" stroke="#fff" stroke-width="1.6" opacity=".32"/>' for x in (56, 104, 152, 200))
I["xcode"] = icon(["#33b7ff", "#1a5cf5"], lines + hammer)

d, u = grad(["#ffffff", "#8e8e96"], 0, 0, 1, 1)
I["chess"] = icon(DARK, f"""<path d="M128 0H256V128H128zM0 128H128V256H0z" fill="#fff" opacity=".07"/><g filter="SH" fill="{u}"><path d="M94 180c-2-34 26-46 28-66-14 8-26 12-38 8-10-4-12-16-4-24 14-14 16-38 34-46l4-14 14 12c44 8 58 48 52 90-2 16-6 28-6 40z"/><rect x="82" y="184" width="104" height="14" rx="7"/><rect x="70" y="202" width="128" height="20" rx="8"/></g><circle cx="118" cy="82" r="5" fill="#3a3a3c"/>""", d)

dots = "".join(f'<circle cx="{x}" cy="84" r="2.6" fill="#b9b9be"/>' for x in range(20, 240, 12))
I["notes"] = icon(["#ffffff", "#f1f1ee"], f"""<rect width="256" height="70" fill="#ffd426"/><rect y="66" width="256" height="4" fill="#e6b800" opacity=".5"/>{dots}<path d="M42 126H214M42 170H214" stroke="#c4c4c8" stroke-width="5" stroke-linecap="round"/>""")

d, u = grad(["#ffffff", "#d6ebff"])
I["mail"] = icon(["#35bcfb", "#1a62f2"], f"""<g filter="SH"><rect x="38" y="70" width="180" height="120" rx="18" fill="{u}"/></g><path d="M42 184l62-56M214 184l-62-56" stroke="#8fc4f7" stroke-width="4"/><path d="M42 78l74 66c7 6 17 6 24 0l74-66" fill="none" stroke="#6fb2f5" stroke-width="6" stroke-linejoin="round"/>""", d)

pc = ["#ff9500", "#ffcc00", "#8fd400", "#34c759", "#32ade6", "#5e5ce6", "#bf5af2", "#ff375f"]
I["photos"] = icon(WHITE, '<g style="isolation:isolate">' + "".join(f'<rect x="103" y="34" width="50" height="84" rx="25" fill="{c}" opacity=".86" style="mix-blend-mode:multiply" transform="rotate({i * 45} 128 128)"/>' for i, c in enumerate(pc)) + "</g>")

d, u = grad(["#ffffff", "#ffd9e0"])
I["music"] = icon(["#ff6079", "#fa1f3f"], f"""<g fill="{u}" filter="SH"><path d="M96 74l92-22c5-1 8 2 8 6v98c0 18-14 28-28 28s-22-9-22-19c0-14 12-22 24-24 8-1 10-4 10-10V94l-68 16v66c0 18-14 28-28 28s-22-9-22-19c0-14 12-22 24-24 8-1 10-4 10-10z"/></g>""", d)

keys = "".join(f'<circle cx="{88 + 40 * c}" cy="{128 + 34 * r}" r="13" fill="{"#ff9f0a" if c == 2 else "#d1d1d6"}"/>' for r in range(3) for c in range(3))
I["calculator"] = icon(["#e2e2e4", "#a9a9ae"], f"""<rect x="60" y="34" width="136" height="188" rx="24" fill="#1f1f22" filter="SH"/><rect x="76" y="52" width="104" height="46" rx="9" fill="#77777d"/>{keys}""")

I["textedit"] = icon(["#ffffff", "#f3f3f5"], """<path d="M0 66H256M0 108H256M0 150H256M0 192H256" stroke="#c5c5cc" stroke-width="4"/><path d="M66 0V256" stroke="#ff6b61" stroke-width="4"/><g transform="rotate(38 160 120)" filter="SH"><rect x="150" y="30" width="22" height="130" rx="6" fill="#2c2c2e"/><path d="M150 160h22l-11 30z" fill="#d1d1d6"/><rect x="150" y="146" width="22" height="10" fill="#ffd426"/></g>""")

d, u = grad(["#ff9bd0", "#7bb8ff", "#5be0ff"], 0, 1, 1, 0)
I["preview"] = icon(WHITE, f"""<rect x="38" y="38" width="160" height="150" rx="26" fill="{u}"/><circle cx="96" cy="86" r="16" fill="#fff" opacity=".85"/><path d="M38 168l50-46 34 28 34-36 42 42v6c0 14-12 26-26 26H64c-14 0-26-10-26-20z" fill="#fff" opacity=".45"/><g filter="SH"><circle cx="172" cy="172" r="48" fill="#26262a"/><circle cx="172" cy="172" r="48" fill="none" stroke="#e9e9ee" stroke-width="7"/><circle cx="172" cy="172" r="26" fill="#6b7bff"/><circle cx="163" cy="162" r="8" fill="#fff" opacity=".75"/></g>""", d)

I["maps"] = icon(["#f4f4f1", "#e4e4e0"], """<path d="M0 0H74L0 74z" fill="#53d86a"/><path d="M150 0H256V136L150 60z" fill="#53d86a"/><path d="M256 0a80 80 0 0 1-80-80" fill="none"/><circle cx="256" cy="0" r="76" fill="none" stroke="#a5efae" stroke-width="12"/><path d="M0 112L78 176V256H0z" fill="#ff9ad5"/><path d="M130 196l126 60H130z" fill="#ffd426"/><path d="M80 0h56v256H80z" fill="#2c8cff"/><path d="M0 96L256 230" stroke="#fff" stroke-width="16"/><g filter="SH"><circle cx="100" cy="156" r="62" fill="#fff"/><circle cx="100" cy="156" r="51" fill="#1a7cff"/></g><path d="M100 118l28 70-28-15-28 15z" fill="#fff"/>""")

I["reminders"] = icon(WHITE, "".join(f'<circle cx="60" cy="{y}" r="19" fill="{c}" opacity=".3"/><circle cx="60" cy="{y}" r="12" fill="{c}"/><path d="M98 {y}H214" stroke="#c7c7cc" stroke-width="5" stroke-linecap="round"/>' for y, c in ((74, "#1a7cff"), (128, "#ff3b30"), (182, "#ff9500"))))

I["calendar"] = icon(["#ffffff", "#f2f2f4"], """<rect width="256" height="78" fill="#ff3b30"/>""" + "".join(f'<circle cx="{54 + 24.6 * c}" cy="{108 + 29 * r}" r="{11 if (r, c) == (2, 4) else 5}" fill="{"#ff3b30" if (r, c) == (2, 4) else "#1d1d1f"}"/>' for r in range(4) for c in range(7) if not (r == 0 and c < 2) and not (r == 3 and c > 4)))

lc = ["#1a7cff", "#34c759", "#ff2d55", "#ff9500", "#af52de", "#8e8e93"]
I["launchpad"] = icon(WHITE, '<rect x="42" y="50" width="172" height="40" rx="20" fill="#c7c7cc"/><circle cx="66" cy="69" r="8" fill="none" stroke="#fff" stroke-width="4"/><path d="M72 75l7 7" stroke="#fff" stroke-width="4" stroke-linecap="round"/>' + "".join(f'<rect x="{50 + 58 * (i % 3)}" y="{112 + 52 * (i // 3)}" width="40" height="40" rx="11" fill="{c}"/>' for i, c in enumerate(lc)))

I["stickies"] = icon(WHITE, """<rect x="116" y="42" width="96" height="92" rx="16" fill="#ff8fcf"/><rect x="38" y="56" width="110" height="108" rx="18" fill="#97e06a" opacity=".92"/><g filter="SH"><rect x="78" y="92" width="122" height="122" rx="18" fill="#ffd93d"/></g><path d="M98 134c10-22 18-18 16-4s10-14 18-10 2 12 14 6 14-6 22-6" fill="none" stroke="#a37b00" stroke-width="5" stroke-linecap="round"/><path d="M98 164H180M98 188H180" stroke="#c9a10f" stroke-width="5" stroke-linecap="round"/>""")

I["home"] = icon(WHITE, """<g filter="SH"><path d="M128 34L32 118h20v82c0 8 6 14 14 14h124c8 0 14-6 14-14v-82h20l-34-30V52h-22v18z" fill="#ff9500" stroke="#ff9500" stroke-width="8" stroke-linejoin="round"/></g><path d="M128 78l-50 44v68h100v-68z" fill="#ffb340" stroke="#ffb340" stroke-width="8" stroke-linejoin="round"/><path d="M128 112l-28 24v40h56v-40z" fill="#ffd27a" stroke="#ffd27a" stroke-width="6" stroke-linejoin="round"/><rect x="116" y="142" width="24" height="28" rx="5" fill="#fff8e6"/>""")

I["imageplayground"] = icon(DARK, """<radialGradient id="ip" cx=".5" cy=".9" r="1"><stop offset="0" stop-color="#ff9e6b"/><stop offset=".45" stop-color="#8d5bff"/><stop offset="1" stop-color="#131a4a"/></radialGradient><clipPath id="ipc"><ellipse cx="134" cy="118" rx="88" ry="80"/></clipPath><ellipse cx="134" cy="118" rx="88" ry="80" fill="url(#ip)"/><g clip-path="url(#ipc)"><circle cx="118" cy="82" r="15" fill="#fff"/><path d="M30 198l60-76 34 34 34-50 80 92z" fill="#b9b4e8" opacity=".8"/><path d="M60 208l70-50 100 50z" fill="#6f66c9" opacity=".7"/></g><ellipse cx="134" cy="118" rx="88" ry="80" fill="none" stroke="#dfe6ff" stroke-width="4" opacity=".85"/><circle cx="66" cy="194" r="27" fill="#a9c4ff" opacity=".45"/><circle cx="66" cy="194" r="27" fill="none" stroke="#fff" stroke-width="3" opacity=".8"/>""")

key = lambda x, c: f'<g filter="SH"><circle cx="{x}" cy="86" r="40" fill="{c}"/><path d="M{x - 11} 118h22v88l-11 12-11-12z" fill="{c}"/><path d="M{x + 8} 150h16v14h-16zM{x + 8} 176h12v14h-12z" fill="{c}"/><circle cx="{x}" cy="74" r="11" fill="#1a1a1c"/></g>'
I["passwords"] = icon(DARK, key(80, "#ffcc33") + key(128, "#3ecf5b") + key(176, "#2f86ff"))


def gear(R, r, k, w):
    p = []
    for i in range(k):
        a = 2 * math.pi * i / k
        for q, o in ((r, -w * 1.25), (R, -w * .8), (R, w * .8), (r, w * 1.25)):
            p.append(f"{128 + q * math.cos(a + o):.1f},{128 + q * math.sin(a + o):.1f}")
    return " ".join(p)


d, u = grad(["#8b8b90", "#4b4b50"])
I["settings"] = icon(["#e9e9ed", "#a7a7ad"], f"""<g filter="SH"><polygon points="{gear(98, 86, 36, .05)}" fill="{u}"/></g><circle cx="128" cy="128" r="70" fill="#dadade"/>
<g stroke="{u}" stroke-width="15" stroke-linecap="round"><path d="M128 128V56M128 128L190 164M128 128L66 164"/></g><circle cx="128" cy="128" r="70" fill="none" stroke="#5e5e63" stroke-width="7"/><circle cx="128" cy="128" r="22" fill="{u}"/><circle cx="128" cy="128" r="9" fill="#dcdce0"/>""", d)

I["weather"] = icon(["#1f6fe8", "#6cc3ff"], """<circle cx="100" cy="100" r="42" fill="#ffd60a"/><g filter="SH" fill="#fff"><circle cx="112" cy="156" r="34"/><circle cx="154" cy="138" r="44"/><circle cx="190" cy="162" r="28"/><rect x="104" y="150" width="92" height="40" rx="20"/></g>""")

I["clock"] = icon(DARK, '<circle cx="128" cy="128" r="92" fill="#fff"/>' + "".join(f'<path d="M128 44v{14 if i % 3 == 0 else 8}" transform="rotate({i * 30} 128 128)" stroke="#1d1d1f" stroke-width="{6 if i % 3 == 0 else 4}" stroke-linecap="round"/>' for i in range(12)) + '<g stroke-linecap="round"><path d="M128 128L92 92" stroke="#1d1d1f" stroke-width="9"/><path d="M128 128L176 84" stroke="#1d1d1f" stroke-width="7"/><path d="M128 146V200" transform="rotate(20 128 128)" stroke="#ff9500" stroke-width="4"/></g><circle cx="128" cy="128" r="7" fill="#ff9500"/>')

I["faceid"] = icon(["#ffffff", "#e9e9ee"], """<g fill="none" stroke="#0a84ff" stroke-width="11" stroke-linecap="round" stroke-linejoin="round"><path d="M62 96V82a20 20 0 0 1 20-20H96M160 62h14a20 20 0 0 1 20 20V96M194 160v14a20 20 0 0 1-20 20H160M96 194H82a20 20 0 0 1-20-20V160M100 98v14M156 98v14M130 98v34a8 8 0 0 1-8 8h-4M102 162a38 38 0 0 0 52 0"/></g>""")
I["photobooth"] = icon(["#ff6961", "#c4202b"], """<g filter="SH"><circle cx="128" cy="128" r="74" fill="#2a2a2e"/></g><circle cx="128" cy="128" r="74" fill="none" stroke="#f2f2f5" stroke-width="10"/><circle cx="128" cy="128" r="46" fill="#2f4fb5"/><circle cx="128" cy="128" r="24" fill="#0d1540"/><circle cx="108" cy="108" r="11" fill="#fff" opacity=".85"/>""")

bars = [14, 30, 58, 88, 122, 76, 104, 48, 70, 34, 18]
I["voicememos"] = icon(DARK, "".join(f'<path d="M{38 + 18 * i} {128 - h / 2}V{128 + h / 2}" stroke="{"#ff453a" if i < 6 else "#8e8e93"}" stroke-width="8" stroke-linecap="round"/>' for i, h in enumerate(bars)) + '<path d="M137 40V216" stroke="#3aa0ff" stroke-width="4"/>')

I["contacts"] = icon(["#d9b48a", "#a97a4a"], """<rect x="46" y="28" width="164" height="200" rx="20" fill="#f7f1e8" filter="SH"/><circle cx="128" cy="104" r="33" fill="#9b9ba1"/><path d="M68 196c2-36 28-50 60-50s58 14 60 50z" fill="#9b9ba1"/><path d="M210 56h16v36h-16z" fill="#ff5a52"/><path d="M210 100h16v36h-16z" fill="#34c759"/><path d="M210 144h16v36h-16z" fill="#2f86ff"/>""")

I["pages"] = icon(["#ffb340", "#ff8000"], """<g transform="rotate(45 128 128)" filter="SH"><rect x="112" y="24" width="32" height="150" rx="10" fill="#fff"/><path d="M112 174h32l-16 42z" fill="#ffe3bd"/><path d="M122 200h12l-6 16z" fill="#6b3d00"/><rect x="112" y="46" width="32" height="10" fill="#ffc880"/></g><path d="M44 214H146" stroke="#fff" stroke-width="8" stroke-linecap="round" opacity=".85"/>""")
I["numbers"] = icon(["#55e06f", "#12a83a"], "".join(f'<rect x="{48 + 42 * i}" y="{200 - h}" width="30" height="{h}" rx="8" fill="#fff" opacity="{.8 + .05 * i}" filter="SH"/>' for i, h in enumerate((66, 112, 86, 146))))
I["keynote"] = icon(["#38b6ff", "#0a62e8"], """<g filter="SH"><rect x="60" y="60" width="136" height="74" rx="10" fill="#fff"/><rect x="122" y="134" width="12" height="62" fill="#e4eefc"/><rect x="84" y="194" width="88" height="14" rx="7" fill="#fff"/></g><path d="M78 116l28-26 22 16 34-28" fill="none" stroke="#0a7cff" stroke-width="8" stroke-linecap="round" stroke-linejoin="round"/>""")

I["findmy"] = icon(["#5be36f", "#17b53a"], """<circle cx="128" cy="128" r="90" fill="#fff" opacity=".28"/><circle cx="128" cy="128" r="62" fill="#fff" opacity=".45"/><path d="M128 128L86 34a103 103 0 0 1 84 0z" fill="#fff" opacity=".55"/><g filter="SH"><circle cx="128" cy="128" r="32" fill="#fff"/><circle cx="128" cy="128" r="23" fill="#1a7cff"/></g>""")

I["books"] = icon(["#ffa63d", "#ff7a00"], """<g fill="#fff" filter="SH"><path d="M122 78c-22-16-48-18-76-14v112c28-4 54-2 76 14z"/><path d="M134 78c22-16 48-18 76-14v112c-28-4-54-2-76 14z"/></g>""")


# ---- Stage 1 apps (Dec 2026) ----
d, u = grad(["#ffffff", "#c8c8ce"])
I["colormeter"] = icon(DARK, f"""<circle cx="112" cy="112" r="64" fill="none" stroke="{u}" stroke-width="16" filter="SH"/>
<g clip-path="url(#cm)"><clipPath id="cm"><circle cx="112" cy="112" r="56"/></clipPath><rect x="56" y="56" width="38" height="112" fill="#ff453a"/><rect x="94" y="56" width="37" height="112" fill="#30d158"/><rect x="131" y="56" width="38" height="112" fill="#0a84ff"/></g>
<path d="M158 158l52 52" stroke="{u}" stroke-width="22" stroke-linecap="round" filter="SH"/>""", d)

I["sysinfo"] = icon(["#5c6470", "#2a2f37"], """<rect x="58" y="58" width="140" height="140" rx="16" fill="#16181c" filter="SH"/>
<g stroke="#b9c0c9" stroke-width="7" stroke-linecap="round"><path d="M88 58V36M128 58V36M168 58V36M88 220V198M128 220V198M168 220V198M58 88H36M58 128H36M58 168H36M220 88H198M220 128H198M220 168H198"/></g>
<rect x="86" y="86" width="84" height="84" rx="10" fill="#2f86ff"/><text x="128" y="142" font-family="Segoe UI" font-weight="700" font-size="46" fill="#fff" text-anchor="middle">i</text>""")

I["console"] = icon(["#3a3a3c", "#151517"], """<rect x="36" y="44" width="184" height="168" rx="14" fill="#f2f2f4" filter="SH"/><rect x="36" y="44" width="184" height="30" rx="14" fill="#d1d1d6"/><rect x="36" y="60" width="184" height="14" fill="#d1d1d6"/>
<g stroke-width="8" stroke-linecap="round"><path d="M60 98H120" stroke="#ff9f0a"/><path d="M60 122H190" stroke="#8e8e93"/><path d="M60 146H160" stroke="#8e8e93"/><path d="M60 170H196" stroke="#ff453a"/><path d="M60 194H140" stroke="#8e8e93"/></g>""")

d, u = grad(["#ffffff", "#e9e9ee"])
I["fontbook"] = icon(["#8e8e93", "#4a4a4f"], f"""<rect x="50" y="34" width="156" height="190" rx="14" fill="{u}" filter="SH"/><rect x="50" y="34" width="20" height="190" rx="8" fill="#c7c7cc"/>
<text x="140" y="164" font-family="Georgia, serif" font-size="120" fill="#1d1d1f" text-anchor="middle">F</text><path d="M96 190H186" stroke="#ff375f" stroke-width="6" stroke-linecap="round"/>""", d)

grid2 = "".join(f'<path d="M{x} 0V256M0 {x}H256" stroke="#fff" stroke-width="1.5" opacity=".18"/>' for x in range(32, 256, 32))
I["grapher"] = icon(["#1c3d6e", "#0b1a33"], f"""{grid2}<path d="M128 20V236M20 128H236" stroke="#fff" stroke-width="3" opacity=".6"/>
<path d="M24 196C64 196 84 60 128 60S192 196 232 196" fill="none" stroke="#ffd60a" stroke-width="9" stroke-linecap="round" filter="SH"/>
<path d="M24 92C70 92 90 170 128 170S190 92 232 92" fill="none" stroke="#30d158" stroke-width="9" stroke-linecap="round" filter="SH"/>""")

d, u = grad(["#ffb35c", "#ff6a3d"])
I["journal"] = icon(["#ffffff", "#f1ece6"], f"""<rect x="54" y="34" width="148" height="188" rx="22" fill="{u}" filter="SH"/><rect x="54" y="34" width="30" height="188" rx="14" fill="#000" opacity=".12"/>
<path d="M150 70c22 0 34 16 34 34 0 24-34 44-34 44s-34-20-34-44c0-18 12-34 34-34z" fill="#fff" opacity=".9"/><path d="M110 180H180M110 198H160" stroke="#fff" stroke-width="7" stroke-linecap="round" opacity=".85"/>""", d)

I["screenshot"] = icon(["#d1d1d6", "#8e8e93"], """<rect x="40" y="58" width="176" height="128" rx="14" fill="#1c1c1e" filter="SH"/><rect x="52" y="70" width="152" height="104" rx="6" fill="#3a8bff"/>
<g fill="none" stroke="#fff" stroke-width="8" stroke-linecap="round" stroke-dasharray="14 12"><rect x="78" y="92" width="100" height="62" rx="4"/></g>
<rect x="104" y="196" width="48" height="12" rx="6" fill="#48484a"/><circle cx="192" cy="72" r="26" fill="#fff" filter="SH"/><circle cx="192" cy="72" r="13" fill="#1c1c1e"/>""")

# ---- Stage 2 and 3 apps ----
d, u = grad(["#5ac8fa", "#0a6cff"])
I["quicktime"] = icon(DARK, f"""<circle cx="128" cy="124" r="78" fill="none" stroke="{u}" stroke-width="22" filter="SH"/><path d="M174 170l38 38" stroke="{u}" stroke-width="24" stroke-linecap="round"/><path d="M112 94l44 30-44 30z" fill="#fff"/>""", d)

I["imagecapture"] = icon(["#e5e5ea", "#a1a1a8"], """<rect x="40" y="96" width="176" height="100" rx="16" fill="#3a3a3c" filter="SH"/><rect x="88" y="76" width="56" height="28" rx="8" fill="#3a3a3c"/>
<circle cx="128" cy="146" r="36" fill="#1c1c1e" stroke="#8e8e93" stroke-width="8"/><circle cx="128" cy="146" r="16" fill="#0a84ff"/><path d="M150 52l40 0-20 26z" fill="#34c759" filter="SH"/>""")

I["printcenter"] = icon(WHITE, """<rect x="78" y="36" width="100" height="70" rx="6" fill="#ffffff" stroke="#c7c7cc" stroke-width="4"/><rect x="36" y="96" width="184" height="88" rx="18" fill="#636366" filter="SH"/>
<rect x="78" y="156" width="100" height="70" rx="6" fill="#fff" stroke="#c7c7cc" stroke-width="4"/><path d="M96 180H160M96 200H146" stroke="#0a84ff" stroke-width="7" stroke-linecap="round"/><circle cx="192" cy="122" r="7" fill="#34c759"/>""")

I["audiomidi"] = icon(["#4a4a4f", "#1c1c1e"], """<rect x="40" y="70" width="176" height="116" rx="14" fill="#f2f2f4" filter="SH"/>
<g fill="#1c1c1e"><rect x="64" y="70" width="16" height="70" rx="3"/><rect x="96" y="70" width="16" height="70" rx="3"/><rect x="144" y="70" width="16" height="70" rx="3"/><rect x="176" y="70" width="16" height="70" rx="3"/></g>
<g stroke="#c7c7cc" stroke-width="3"><path d="M88 140V186M120 140V186M152 140V186M184 140V186"/></g><path d="M64 44h32M128 36v28M160 44h32" stroke="#ff9f0a" stroke-width="8" stroke-linecap="round"/>""")

I["colorsync"] = icon(["#ffffff", "#e9e9ee"], """<g filter="SH"><circle cx="104" cy="108" r="54" fill="#ff453a" opacity=".85"/><circle cx="152" cy="108" r="54" fill="#30d158" opacity=".85"/><circle cx="128" cy="150" r="54" fill="#0a84ff" opacity=".85"/></g>
<path d="M60 214A84 84 0 0 0 196 214" fill="none" stroke="#8e8e93" stroke-width="8" stroke-linecap="round"/>""")


def styles(n):
    """The Dark, Clear and Tinted looks, made from the normal icon."""
    im = Image.open(HERE / f"{n}.png").convert("RGBA")
    r, g, b, a = im.split()
    rgb = Image.merge("RGB", (r, g, b))
    h, sat, v = rgb.convert("HSV").split()
    lum = rgb.convert("L")
    # Dark: the background goes dark and the symbol takes its color. Pale tiles are inverted instead.
    edge = [im.getpixel((x, y)) for x, y in ((128, 16), (16, 128), (240, 128), (128, 240))]
    bg = tuple(sum(p[i] for p in edge) // 4 for i in range(3))
    dark = Image.new("RGBA", im.size)
    clear = Image.new("RGBA", im.size)
    tint = Image.new("RGBA", im.size)
    pale = min(bg) > 190 or n == "finder"
    src, d, c, t = im.load(), dark.load(), clear.load(), tint.load()
    vivid = max(bg) - min(bg) > 60
    top, low = ((p[0] * 299 + p[1] * 587 + p[2] * 114) // 1000 for p in (edge[0], edge[3]))
    for y in range(256):
        for x in range(256):
            R, G, B, A = src[x, y]
            if not A:
                continue
            L = (R * 299 + G * 587 + B * 114) // 1000
            sp = max(R, G, B) - min(R, G, B)
            base = 44 - y // 11
            if pale:
                k = 1 - sp / 255
                inv = (255 - L) * .82 + base * .9
                d[x, y] = tuple(int(min(255, inv * k + q * (1 - k) if sp < 60 else q)) for q in (R, G, B)) + (A,)
            elif n == "weather" and R > 200 and G > 150 and (B < 120 or B > 235):
                d[x, y] = (R, G, B, A)
            elif n == "xcode":
                w = max(0, 1 - sp / 90)
                d[x, y] = tuple(int(q * .3 * (1 - w) + 205 * w) for q in (R, G, B)) + (A,)
            elif vivid:
                w = min(1, max(0, (min(R, G, B) - min(bg) * .5 - 70) / 130))  # How white the symbol is here.
                col = tuple(min(255, int(q * 1.05 + 20)) for q in bg)
                d[x, y] = tuple(int(base + (q - base) * w) for q in col) + (A,)
            else:
                d[x, y] = (int(R * .8), int(G * .8), int(B * .8), A)
            # How far this spot stands out from the tile behind it (which runs from top to bottom).
            back = 250 if pale else top + (low - top) * y / 255
            m = min(1, max(0, abs(L - back) - 10) / (150 if pale else 100)) ** .8
            c[x, y] = (255, 255, 255, int(A * (.20 + .80 * m)))
            # The dock turns these blues into the accent color; its steps are 89 (tile) to 255 (symbol).
            t[x, y] = (int(13 + 132 * m), int(47 + 153 * m), int(89 + 166 * m), A)
    for name, out in (("dark", dark), ("clear", clear), ("tinted", tint)):
        (HERE / name).mkdir(exist_ok=True)
        out.save(HERE / name / f"{n}.png")


def main():
    names = sorted(I)
    cols = 8
    rows = -(-len(names) // cols)
    html = "<style>*{margin:0}body{width:2048px;display:grid;grid-template-columns:repeat(8,256px);line-height:0;grid-auto-rows:256px;align-content:start}</style>" + "".join(I[n] for n in names)
    with tempfile.TemporaryDirectory() as t:
        page, shot = Path(t, "p.html"), Path(t, "p.png")
        page.write_text(html, encoding="utf-8")
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={t}\\u",
                        "--default-background-color=00000000", "--force-device-scale-factor=2",
                        f"--window-size={256 * cols},{256 * rows + 200}", f"--screenshot={shot}", page.as_uri()],
                       check=True, timeout=50, stderr=subprocess.DEVNULL)
        im = Image.open(shot).convert("RGBA")
        im.load()
    for i, n in enumerate(names):
        x, y = i % cols * 512, i // cols * 512
        a = im.crop((x, y, x + 512, y + 512)).resize((256, 256), Image.LANCZOS)
        bad = a.getpixel((128, 128))[3] < 250 or a.getpixel((0, 0))[3] != 0
        print("BAD " + n if bad else "", end=" ")
        a.save(HERE / f"{n}.png")
    for n in names:
        styles(n)
    print(len(names), "icons")
    if len(sys.argv) > 1:
        s = Image.new("RGBA", (cols * 180, rows * 180), (90, 110, 140, 255))
        for i, n in enumerate(names):
            a = Image.open(HERE / f"{n}.png").resize((170, 170), Image.LANCZOS)
            s.alpha_composite(a, (i % cols * 180 + 5, i // cols * 180 + 5))
        s.convert("RGB").save(sys.argv[1])


if __name__ == "__main__":
    main()
