# Erzeugt MouseAssist.ico (App und Dienst) und MouseAssist.png (Kopfzeile):
# python make-icon.py MouseAssist.ico vorschau512.png groessen.png MouseAssist.png
import sys
from PIL import Image, ImageDraw
S = 1024
def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def render():
    # Hintergrund: abgerundetes Quadrat mit diagonalem Verlauf Blau -> Indigo
    grad = Image.new('RGBA', (S, S))
    gp = grad.load()
    c0, c1 = (59, 130, 246), (79, 70, 229)
    for y in range(S):
        for x in range(S):
            gp[x, y] = lerp(c0, c1, (x + y) / (2 * S)) + (255,)
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((40, 40, S - 40, S - 40), radius=220, fill=255)
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    img.paste(grad, (0, 0), mask)
    d = ImageDraw.Draw(img)
    # Maus: weißer Körper, leicht nach links versetzt
    mx0, my0, mx1, my1 = 250, 200, 650, 840
    d.rounded_rectangle((mx0, my0, mx1, my1), radius=200, fill=(255, 255, 255, 255))
    blue = (49, 98, 235, 255)
    cx = (mx0 + mx1) // 2
    d.line((cx, my0 + 10, cx, 470), fill=blue, width=26)          # Tastentrennung
    d.line((mx0 + 10, 470, mx1 - 10, 470), fill=blue, width=26)   # Unterkante Tasten
    d.rounded_rectangle((cx - 26, 290, cx + 26, 400), radius=26, fill=blue)  # Mausrad
    # Hilfe-Abzeichen: grüner Kreis mit weißem Haken unten rechts
    bx, by, r = 720, 720, 210
    d.ellipse((bx - r - 30, by - r - 30, bx + r + 30, by + r + 30), fill=(79, 70, 229, 255))
    d.ellipse((bx - r, by - r, bx + r, by + r), fill=(34, 197, 94, 255))
    d.line((bx - 105, by + 5, bx - 25, by + 85, bx + 110, by - 75), fill=(255, 255, 255, 255), width=56, joint='curve')
    for (px, py) in [(bx - 105, by + 5), (bx + 110, by - 75)]:
        d.ellipse((px - 28, py - 28, px + 28, py + 28), fill=(255, 255, 255, 255))
    return img
img = render()
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
img.resize((256, 256), Image.LANCZOS).save(sys.argv[1], sizes=[(s, s) for s in sizes])
img.resize((512, 512), Image.LANCZOS).save(sys.argv[2])
prev = Image.new('RGBA', (16 + 32 + 48 + 64 + 128 + 60, 140), (240, 240, 240, 255)); x = 10
for s in [16, 32, 48, 64, 128]:
    prev.alpha_composite(img.resize((s, s), Image.LANCZOS), (x, 5)); x += s + 10
prev.save(sys.argv[3])
img.resize((128, 128), Image.LANCZOS).save(sys.argv[4])
