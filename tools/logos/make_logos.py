"""Writes the airline logo set to data/logos/*.svg.

Every logo is a single-colour (white) shape on a 100x100 canvas; the game tints it with the airline's colour.
Mods can add more SVG files to mods/logos/. Run: python tools/logos/make_logos.py
"""
import math, os

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'data', 'logos')
os.makedirs(OUT, exist_ok=True)
W = 'fill="#fff"'
S = 'fill="none" stroke="#fff" stroke-linecap="round" stroke-linejoin="round"'


def pts(ps):
    return ' '.join(f'{x:.2f},{y:.2f}' for x, y in ps)


def poly(ps, extra=W):
    return f'<polygon points="{pts(ps)}" {extra}/>'


def star(n, r1, r2, cx=50, cy=50, rot=-90):
    ps = []
    for i in range(n * 2):
        r = r1 if i % 2 == 0 else r2
        a = math.radians(rot + i * 180 / n)
        ps.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return ps


def circle(cx, cy, r, extra=W):
    return f'<circle cx="{cx}" cy="{cy}" r="{r}" {extra}/>'


def path(d, extra=W):
    return f'<path d="{d}" {extra}/>'


L = {}
L['star'] = poly(star(5, 46, 19))
L['star-4'] = poly(star(4, 47, 13))
L['star-8'] = poly(star(8, 46, 22, rot=-90))
L['star-ring'] = circle(50, 50, 44, S + ' stroke-width="7"') + poly(star(5, 30, 12))
L['compass'] = poly(star(4, 47, 9)) + poly(star(4, 30, 8, rot=-45))
L['sun'] = circle(50, 50, 22) + ''.join(
    poly([(50 + 30 * math.cos(math.radians(a - 7)), 50 + 30 * math.sin(math.radians(a - 7))),
          (50 + 47 * math.cos(math.radians(a)), 50 + 47 * math.sin(math.radians(a))),
          (50 + 30 * math.cos(math.radians(a + 7)), 50 + 30 * math.sin(math.radians(a + 7)))]) for a in range(0, 360, 30))
L['rising-sun'] = path('M8 70 A42 42 0 0 1 92 70 Z') + ''.join(
    f'<rect x="8" y="{y}" width="84" height="5" {W}/>' for y in (76, 85)) + ''.join(
    poly([(50 + 46 * math.cos(math.radians(a - 4)), 70 + 46 * math.sin(math.radians(a - 4))),
          (50 + 52 * math.cos(math.radians(a)), 70 + 52 * math.sin(math.radians(a))),
          (50 + 46 * math.cos(math.radians(a + 4)), 70 + 46 * math.sin(math.radians(a + 4)))]) for a in range(-160, -10, 25))
L['crescent'] = path('M62 8 A42 42 0 1 0 62 92 A34 34 0 1 1 62 8 Z')
L['crescent-star'] = path('M56 10 A40 40 0 1 0 56 90 A32 32 0 1 1 56 10 Z') + poly(star(5, 15, 6, 70, 50))
L['globe'] = circle(50, 50, 42, S + ' stroke-width="6"') + path('M8 50 H92 M50 8 V92', S + ' stroke-width="5"') + \
    '<ellipse cx="50" cy="50" rx="19" ry="42" ' + S + ' stroke-width="5"/>' + path('M15 28 H85 M15 72 H85', S + ' stroke-width="4"')
L['orbit'] = circle(50, 50, 20) + '<ellipse cx="50" cy="50" rx="46" ry="17" transform="rotate(-25 50 50)" ' + S + ' stroke-width="6"/>'
L['ring'] = circle(50, 50, 40, S + ' stroke-width="14"')
L['target'] = circle(50, 50, 42, S + ' stroke-width="9"') + circle(50, 50, 16)
L['split-circle'] = path('M50 6 A44 44 0 0 1 50 94 A22 22 0 0 1 50 50 A22 22 0 0 0 50 6 Z') + circle(50, 50, 44, S + ' stroke-width="5"')
L['diamond'] = poly([(50, 4), (94, 50), (50, 96), (6, 50)])
L['diamond-line'] = poly([(50, 4), (94, 50), (50, 96), (6, 50)], S + ' stroke-width="7"') + poly([(50, 28), (72, 50), (50, 72), (28, 50)])
L['hexagon'] = poly([(50 + 45 * math.cos(math.radians(a)), 50 + 45 * math.sin(math.radians(a))) for a in range(30, 390, 60)])
L['triangle'] = poly([(50, 6), (95, 88), (5, 88)])
L['delta'] = poly([(50, 6), (95, 88), (50, 70), (5, 88)])
L['shield'] = path('M50 4 L90 16 V46 C90 72 72 88 50 96 C28 88 10 72 10 46 V16 Z')
L['crown'] = path('M8 78 L14 30 L34 52 L50 18 L66 52 L86 30 L92 78 Z') + '<rect x="8" y="83" width="84" height="9" ' + W + '/>'
L['chevron'] = poly([(10, 20), (50, 52), (90, 20), (90, 44), (50, 80), (10, 44)])
L['double-chevron'] = poly([(10, 10), (50, 36), (90, 10), (90, 28), (50, 56), (10, 28)]) + poly([(10, 44), (50, 70), (90, 44), (90, 62), (50, 90), (10, 62)])
L['arrow'] = poly([(6, 58), (62, 58), (62, 80), (96, 46), (62, 12), (62, 34), (6, 34)])
L['swoosh'] = path('M4 70 C30 86 70 76 96 22 C76 54 44 70 4 70 Z') + path('M10 56 C34 64 60 56 80 30 C62 48 38 56 10 56 Z')
L['speed-lines'] = ''.join(f'<rect x="{x}" y="{y}" width="{w}" height="9" rx="4.5" {W}/>' for x, y, w in ((30, 22, 64), (16, 38, 78), (6, 54, 82), (22, 70, 66)))
L['wave'] = path('M4 54 C20 34 34 34 50 54 C66 74 80 74 96 54', S + ' stroke-width="11"') + path('M4 30 C20 10 34 10 50 30 C66 50 80 50 96 30', S + ' stroke-width="7"')
L['lightning'] = poly([(58, 4), (18, 56), (46, 56), (36, 96), (82, 40), (54, 40), (66, 4)])
L['mountain'] = poly([(2, 86), (36, 26), (52, 52), (66, 34), (98, 86)]) + poly([(36, 26), (44, 40), (36, 46), (29, 39)], 'fill="#000" fill-opacity="0"')
L['peaks-sun'] = poly([(2, 88), (34, 36), (52, 62), (68, 44), (98, 88)]) + circle(72, 22, 11)
L['palm'] = path('M48 96 C50 72 52 56 50 42 L56 42 C58 58 58 74 56 96 Z') + ''.join(
    path(d) for d in ('M53 40 C40 18 20 16 6 26 C24 22 38 28 53 40 Z', 'M53 40 C66 16 86 14 96 26 C80 22 68 28 53 40 Z',
                      'M53 40 C36 34 18 44 12 60 C24 46 38 42 53 40 Z', 'M53 40 C70 34 88 44 92 60 C80 46 66 42 53 40 Z',
                      'M53 40 C50 22 56 8 66 4 C60 16 58 28 53 40 Z'))
L['leaf'] = path('M50 96 C48 70 50 60 50 48 M50 48 C20 44 8 22 14 4 C40 4 58 22 50 48 Z', W) + path('M50 96 C50 74 54 62 58 54', S + ' stroke-width="5"')
L['flower'] = ''.join(f'<ellipse cx="50" cy="26" rx="13" ry="22" transform="rotate({a} 50 50)" {W}/>' for a in range(0, 360, 60)) + circle(50, 50, 10, 'fill="#000"')
L['lotus'] = path('M50 14 C62 30 62 56 50 76 C38 56 38 30 50 14 Z') + path('M50 76 C40 60 22 48 6 46 C14 66 30 78 50 76 Z') + \
    path('M50 76 C60 60 78 48 94 46 C86 66 70 78 50 76 Z') + '<rect x="16" y="84" width="68" height="7" rx="3.5" ' + W + '/>'
L['clover'] = ''.join(circle(50 + 21 * math.cos(math.radians(a)), 50 + 21 * math.sin(math.radians(a)), 20) for a in (-90, 30, 150)) + path('M50 56 C52 74 58 86 66 96', S + ' stroke-width="7"')
L['heart'] = path('M50 92 C14 64 4 44 10 26 C18 4 44 6 50 26 C56 6 82 4 90 26 C96 44 86 64 50 92 Z')
L['snowflake'] = ''.join(path(f'M50 50 L{50 + 44 * math.cos(math.radians(a)):.1f} {50 + 44 * math.sin(math.radians(a)):.1f}', S + ' stroke-width="7"') +
                         path(f'M{50 + 26 * math.cos(math.radians(a)) + 12 * math.cos(math.radians(a + 50)):.1f} {50 + 26 * math.sin(math.radians(a)) + 12 * math.sin(math.radians(a + 50)):.1f} '
                              f'L{50 + 26 * math.cos(math.radians(a)):.1f} {50 + 26 * math.sin(math.radians(a)):.1f} '
                              f'L{50 + 26 * math.cos(math.radians(a)) + 12 * math.cos(math.radians(a - 50)):.1f} {50 + 26 * math.sin(math.radians(a)) + 12 * math.sin(math.radians(a - 50)):.1f}', S + ' stroke-width="6"')
                         for a in range(-90, 270, 60))
L['spiral'] = path('M50 50 m0 -6 a6 6 0 1 1 -6 6 a12 12 0 1 1 12 12 a20 20 0 1 1 -20 -20 a30 30 0 1 1 30 30 a40 40 0 0 1 -40 -40', S + ' stroke-width="7"')
L['propeller'] = circle(50, 50, 9) + ''.join(
    f'<path d="M50 50 C44 34 44 14 50 4 C58 14 58 34 50 50 Z" transform="rotate({a} 50 50)" {W}/>' for a in (0, 120, 240))
L['jet'] = path('M50 2 C55 2 56 12 56 22 L56 38 L94 58 L94 66 L56 56 L55 80 L68 90 L68 96 L50 91 L32 96 L32 90 L45 80 L44 56 L6 66 L6 58 L44 38 L44 22 C44 12 45 2 50 2 Z')
L['prop-plane'] = path('M50 8 C54 8 55 16 55 24 L55 34 L94 38 L94 48 L55 50 L54 78 L70 84 L70 92 L50 90 L30 92 L30 84 L46 78 L45 50 L6 48 L6 38 L45 34 L45 24 C45 16 46 8 50 8 Z') + '<rect x="34" y="4" width="32" height="4" rx="2" ' + W + '/>'
L['paper-plane'] = poly([(4, 46), (96, 8), (66, 90), (46, 60)]) + poly([(46, 60), (96, 8), (38, 82)], 'fill="#fff" fill-opacity="0.6"')
L['swallow'] = path('M50 40 C38 22 20 14 2 16 C18 24 30 36 38 50 C30 54 22 64 18 82 C30 70 40 62 50 60 C60 62 70 70 82 82 C78 64 70 54 62 50 C70 36 82 24 98 16 C80 14 62 22 50 40 Z')
L['gull'] = path('M2 48 C18 34 36 34 50 52 C64 34 82 34 98 48 C82 42 66 44 50 66 C34 44 18 42 2 48 Z')
L['crane'] = path('M14 86 C34 66 50 44 58 22 C60 14 66 8 74 10 L88 14 L74 18 C70 30 62 52 46 68 C66 58 82 56 96 60 C78 64 54 76 34 92 Z')
L['wing'] = ''.join(path(f'M10 {y} C40 {y - 6} 70 {y - 18} 94 {y - 34} C74 {y - 10} 44 {y + 4} 10 {y + 8} Z') for y in (40, 56, 72)) + circle(14, 60, 10)
L['feather'] = path('M84 6 C52 10 28 34 22 70 L14 94 L20 94 L28 74 C60 70 84 44 84 6 Z') + path('M28 74 C46 54 62 36 80 12', 'fill="none" stroke="#000" stroke-opacity="0.35" stroke-width="3"')
L['comet'] = circle(70, 30, 16) + path('M58 40 L4 94 L52 46 Z') + path('M62 44 L20 96 L66 48 Z') + path('M54 36 L2 74 L56 38 Z')
L['anchor-wing'] = circle(50, 50, 13) + path('M38 50 C26 34 10 30 2 34 C12 40 22 48 26 58 Z') + path('M62 50 C74 34 90 30 98 34 C88 40 78 48 74 58 Z')
L['keystone'] = poly([(22, 6), (78, 6), (94, 94), (6, 94)]) + poly([(40, 30), (60, 30), (64, 74), (36, 74)], 'fill="#000" fill-opacity="0"')
L['cross'] = poly([(38, 6), (62, 6), (62, 38), (94, 38), (94, 62), (62, 62), (62, 94), (38, 94), (38, 62), (6, 62), (6, 38), (38, 38)])

for name, body in L.items():
    with open(os.path.join(OUT, name + '.svg'), 'w', encoding='utf-8') as f:
        f.write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="100" height="100">{body}</svg>\n')
print(f'{len(L)} logos written to {os.path.abspath(OUT)}')
