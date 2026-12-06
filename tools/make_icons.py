"""Draws 37 inventory icons (256x256 RGBA) + contact sheet. Run: python tools/make_icons.py"""
from PIL import Image, ImageDraw, ImageChops, ImageFilter, ImageFont
import math, random, os
from functools import reduce

S = 1024; K = 4
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "src", "HylandUnderworld", "Assets", "Icons")
A = None

def L(): return Image.new("L", (S, S), 0)
def mk(f):
    m = L(); f(ImageDraw.Draw(m)); return m
def E(x, y, rx, ry=None):
    ry = ry or rx
    return mk(lambda d: d.ellipse([(x-rx)*K, (y-ry)*K, (x+rx)*K, (y+ry)*K], fill=255))
def R(x0, y0, x1, y1, r=0):
    return mk(lambda d: d.rounded_rectangle([x0*K, y0*K, x1*K, y1*K], radius=r*K, fill=255))
def P(pts):
    return mk(lambda d: d.polygon([(a*K, b*K) for a, b in pts], fill=255))
def RP(cx, cy, w, h, ang):
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return P([(cx+x*c-y*s, cy+x*s+y*c) for x, y in [(-w/2, -h/2), (w/2, -h/2), (w/2, h/2), (-w/2, h/2)]])
def U(*ms): return reduce(ImageChops.lighter, ms)
def I(a, b): return ImageChops.multiply(a, b)
def Sub(a, b): return ImageChops.subtract(a, b)
def off(m, dx, dy): return ImageChops.offset(m, int(dx*K), int(dy*K))

def tone(c, f):
    c = c[:3]
    if f <= 1: return tuple(int(v*f) for v in c)
    return tuple(int(min(255, v+(255-v)*(f-1)*1.6)) for v in c)

def new():
    global A
    A = Image.new("RGBA", (S, S), (0, 0, 0, 0))
def paste(m, c): A.paste(tuple(c[:3])+(255,), (0, 0, S, S), m)
def fl(m, c): paste(m, c)
def sh(m, c, d=5, hl=True):
    paste(m, c)
    paste(Sub(m, off(m, -d, -d)), tone(c, .72))
    if hl: paste(Sub(m, off(m, d*.8, d*.8)), tone(c, 1.25))
def ln(pts, c, w=2, clip=None):
    t = L(); ImageDraw.Draw(t).line([(x*K, y*K) for x, y in pts], fill=255, width=int(w*K), joint="curve")
    if clip is not None: t = I(t, clip)
    paste(t, c)
def dot(x, y, r, c): paste(E(x, y, r), c)
def erase(m): A.paste((0, 0, 0, 0), (0, 0, S, S), m)
def tube(pts, w, c):
    ln(pts, tone(c, .65), w); ln(pts, c, w*.68); ln(pts, tone(c, 1.35), w*.2)
def bx(x, y, w, h, dx, dy, front, top=None, side=None):
    top = top or tone(front, 1.28); side = side or tone(front, .68)
    fl(P([(x+w, y+dy), (x+w+dx, y), (x+w+dx, y+h), (x+w, y+dy+h)]), side)
    fl(P([(x, y+dy), (x+dx, y), (x+w+dx, y), (x+w, y+dy)]), top)
    sh(R(x, y+dy, x+w, y+dy+h), front, d=3)
def glass_hl(x, y0, y1, w=3):
    ln([(x, y0), (x, y1)], (255, 255, 255), w)

def finish(name):
    a = A.getchannel("A").point(lambda v: 255 if v > 8 else 0)
    bb = a.getbbox(); c = A.crop(bb); w, h = c.size
    s = 740/max(w, h)
    c = c.resize((max(1, int(w*s)), max(1, int(h*s))), Image.LANCZOS)
    B = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    B.paste(c, ((S-c.width)//2, (S-c.height)//2 - 6))
    a = B.getchannel("A").point(lambda v: 255 if v > 8 else 0)
    ol = a
    for r in (24, 12):
        for i in range(24):
            ang = 2*math.pi*i/24
            ol = ImageChops.lighter(ol, ImageChops.offset(a, int(r*math.cos(ang)), int(r*math.sin(ang))))
    sha = ImageChops.offset(ol, 0, 18).filter(ImageFilter.GaussianBlur(16)).point(lambda v: v*70//255)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste((0, 0, 0, 255), (0, 0, S, S), sha)
    olc = Image.new("RGBA", (S, S), (18, 14, 22, 255)); olc.putalpha(ol.point(lambda v: v*200//255))
    out = Image.alpha_composite(out, olc)
    out = Image.alpha_composite(out, B)
    out = out.resize((256, 256), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    out.save(os.path.join(OUT, name+".png"))

# ---------- shared parts
def pill(cx, cy, r, col, kind):
    m = E(cx, cy, r); sh(m, col, d=r*.14)
    if kind == "molly":
        dot(cx, cy, r*.42, tone(col, .72)); dot(cx-.8, cy-.8, r*.34, tone(col, .95))
        fl(P([(cx, cy-r*.22), (cx+r*.2, cy), (cx, cy+r*.22), (cx-r*.2, cy)]), tone(col, 1.35))
    else:
        ln([(cx-r, cy+1), (cx+r, cy+1)], tone(col, .55), 4, m)
        ln([(cx-r, cy+4), (cx+r, cy+4)], tone(col, 1.35), 2, m)

def rock(cx, cy, r, seed, col, n=7):
    rnd = random.Random(seed); pts = []
    for i in range(n):
        a = 2*math.pi*i/n+rnd.uniform(-.2, .2); rr = r*rnd.uniform(.72, 1.05)
        pts.append((cx+rr*math.cos(a), cy+rr*math.sin(a)*.85))
    m = P(pts); sh(m, col, d=r*.2)
    ln([pts[0], pts[3]], tone(col, .8), 2, m); ln([pts[5], (cx, cy)], tone(col, .85), 2, m)
    dot(cx-r*.3, cy-r*.35, r*.12, tone(col, 1.5))

def strip(cx, cy, ln_, wd, ang, seed, col):
    rnd = random.Random(seed); c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    top, bot = [], []
    for i in range(7):
        t = i/6; u = (t-.5)*ln_; bow = 8*math.sin(math.pi*t)
        top.append((u, -wd/2*rnd.uniform(.85, 1.1)+bow)); bot.append((u, wd/2*rnd.uniform(.85, 1.1)+bow))
    pts = [(cx+u*c-v*s, cy+u*s+v*c) for u, v in top+bot[::-1]]
    m = P(pts); sh(m, col, d=5)
    for o in (-.22, .15):
        ln([(cx+u*c-(o*wd+8*math.sin(math.pi*(u/ln_+.5)))*s, cy+u*s+(o*wd+8*math.sin(math.pi*(u/ln_+.5)))*c) for u in (-ln_*.45, 0, ln_*.45)], tone(col, .6), 2, m)

# ---------- products
def molly():
    for x, y in [(88, 135), (165, 105), (150, 180)]: pill(x, y, 42, (240, 120, 175), "molly")
def tar():
    m = U(E(125, 150, 78, 55), E(100, 110, 50, 45), E(160, 115, 42, 38), P([(150, 190), (165, 190), (160, 230), (152, 230)]), E(156, 232, 8))
    sh(m, (85, 58, 40), d=9)
    fl(E(98, 95, 22, 12), (200, 170, 140)); fl(E(95, 93, 12, 6), (255, 245, 230))
    fl(E(150, 135, 8, 5), (160, 120, 90))
def blotter():
    fl(R(48, 48, 208, 208, 6), (230, 220, 245)); tabs = []
    for j in range(4):
        for i in range(4):
            t = (i+j)/6; c = (int(140-70*t), int(70+50*t), int(205+25*t))
            m = R(52+i*38, 52+j*38, 52+i*38+34, 52+j*38+34, 3); tabs.append(m); sh(m, c, d=2.5, hl=False)
    u = U(*tabs)
    for k, col in ((0, (255, 150, 235)), (math.pi, (130, 240, 255))):
        pts = [(128+(4+ t*5.2)*math.cos(t+k), 128+(4+t*5.2)*math.sin(t+k)) for t in [i*.15 for i in range(0, 50)]]
        ln(pts, col, 5, u)
def ketamine():
    sh(U(P([(35, 195), (95, 110), (130, 80), (165, 115), (222, 195)]), E(128, 190, 95, 28)), (238, 242, 248), d=7)
    for pts in ([(70, 120), (92, 85), (100, 125)], [(165, 100), (190, 70), (195, 112)], [(40, 170), (52, 140), (68, 172)], [(190, 150), (215, 138), (212, 170)]):
        sh(P(pts), (205, 232, 250), d=3)
    for x, y in [(120, 150), (150, 170), (100, 175), (140, 125)]: dot(x, y, 4, (255, 255, 255))
def xanax():
    for y in (60, 140):
        m = R(28, y, 228, y+56, 14); sh(m, (240, 240, 240), d=5)
        for x in (78, 128, 178):
            ln([(x, y), (x, y+56)], (150, 150, 160), 4, m); ln([(x+3, y), (x+3, y+56)], (255, 255, 255), 2, m)
def oxy():
    for x, y in [(85, 90), (170, 100), (125, 175)]: pill(x, y, 40, (70, 130, 230), "oxy")
def lean():
    w = (246, 246, 246)
    sh(P([(52, 52), (152, 52), (134, 205), (70, 205)]), w, d=5); fl(E(102, 52, 50, 11), (215, 215, 220))
    sh(P([(80, 80), (180, 80), (162, 230), (98, 230)]), w, d=5)
    fl(E(130, 80, 50, 11), (215, 215, 220)); fl(E(130, 82, 45, 8), (150, 70, 205)); fl(E(122, 80, 18, 3), (200, 150, 245))
    for y in (135, 175): ln([(92+(y-80)*.11, y), (130, y+6), (168-(y-80)*.11, y)], (205, 205, 212), 3)
def crack():
    for i, (x, y, r) in enumerate([(85, 100, 38), (160, 90, 33), (60, 170, 30), (130, 165, 42), (200, 165, 30)]): rock(x, y, r, i+3, (236, 226, 180))
def dmt():
    for i, (x, y, r) in enumerate([(90, 105, 48), (165, 130, 42), (110, 185, 36)]): rock(x, y, r, i+11, (245, 165, 35), n=6)
def pcp():
    glass = R(85, 85, 171, 230, 16); sh(glass, (200, 228, 242), d=5)
    fl(I(glass, R(85, 135, 171, 230)), (60, 140, 235)); fl(I(glass, R(85, 135, 171, 145)), (120, 190, 250))
    sh(R(105, 62, 151, 92, 4), (200, 228, 242), d=3)
    sh(R(98, 38, 158, 70, 6), (45, 45, 55), d=4); glass_hl(100, 100, 215, 5)

# ---------- ingredients
def safrole_oil():
    body = R(65, 100, 191, 228, 18); sh(body, (205, 125, 30), d=6); fl(R(78, 112, 178, 218, 12), (235, 165, 55))
    sh(R(110, 75, 146, 108, 4), (205, 125, 30), d=3); fl(R(98, 78, 158, 92, 4), (60, 60, 70))
    sh(U(E(128, 48, 20, 30)), (40, 40, 50), d=5); glass_hl(84, 120, 205, 5)
def pill_binder():
    sh(R(55, 105, 201, 225, 14), (240, 240, 240), d=6); fl(R(55, 140, 201, 190), (175, 205, 235))
    sh(R(48, 72, 208, 112, 10), (95, 120, 175), d=5)
def morphine_base():
    sh(P([(52, 78), (204, 78), (214, 225), (42, 225)]), (212, 228, 240), d=5)
    fl(P([(48, 165), (90, 150), (128, 140), (170, 150), (212, 165), (214, 225), (42, 225)]), (150, 95, 55))
    fl(P([(48, 165), (90, 150), (128, 140), (170, 150), (212, 165), (208, 180), (45, 180)]), (180, 125, 75))
    fl(R(52, 78, 204, 96, 3), (130, 150, 170)); ln([(55, 87), (200, 87)], (230, 60, 60), 4)
def acetic_anhydride():
    sh(R(55, 90, 190, 228, 20), (232, 236, 220), d=6)
    sh(R(86, 64, 140, 96, 4), (232, 236, 220), d=3); sh(R(82, 46, 144, 68, 5), (235, 130, 30), d=4)
    h = U(R(150, 68, 210, 128, 16)); sh(h, (232, 236, 220), d=4); erase(R(164, 82, 196, 114, 8))
    cx, cy = 122, 160
    fl(P([(cx, cy-40), (cx+40, cy), (cx, cy+40), (cx-40, cy)]), (225, 40, 40))
    fl(P([(cx, cy-30), (cx+30, cy), (cx, cy+30), (cx-30, cy)]), (255, 255, 255))
    fl(P([(cx, cy-20), (cx+20, cy), (cx, cy+20), (cx-20, cy)]), (30, 30, 30)); fl(E(cx, cy, 6), (255, 220, 40))
def ergot_extract():
    sh(R(90, 100, 166, 228, 22), (60, 40, 80), d=5); fl(I(R(90, 100, 166, 228, 22), R(90, 150, 166, 228)), (155, 70, 205))
    fl(R(100, 150, 156, 158), (190, 120, 235))
    sh(R(108, 72, 148, 106, 3), (60, 40, 80), d=3); sh(R(102, 50, 154, 78, 6), (140, 95, 60), d=4); glass_hl(104, 112, 215, 4)
def blotter_paper():
    for i in range(5):
        o = (4-i)*8
        sh(RP(115+o*.6, 135-o*1.2+30, 140, 180, -4+i*1.5), (250, 250, 250), d=3)
        ln([(55+o*.6, 215-o*1.2), (160+o*.6, 220-o*1.2)], (200, 200, 215), 2) if False else None
def ketamine_powder():
    g = R(88, 98, 168, 228, 14); sh(g, (215, 235, 245), d=5)
    fl(I(g, R(88, 135, 168, 228)), (250, 250, 252)); fl(I(g, R(88, 135, 168, 143)), (225, 232, 240))
    sh(R(100, 70, 156, 104, 4), (215, 235, 245), d=3)
    sh(R(84, 62, 172, 90, 8), (170, 180, 195), d=4); sh(R(100, 40, 156, 68, 8), (60, 190, 175), d=4); glass_hl(97, 150, 215, 4)
def saline_solution():
    sh(R(60, 45, 196, 205, 28), (205, 232, 246), d=6); sh(R(72, 70, 184, 195, 18), (160, 210, 240), d=4)
    sh(R(104, 20, 152, 56, 10), (205, 232, 246), d=3); erase(E(128, 36, 8))
    sh(R(112, 200, 144, 224, 4), (190, 195, 205), d=3)
    tube([(128, 220), (128, 240), (165, 248), (214, 232)], 8, (215, 235, 245))
    for y in (95, 125, 155): ln([(72, y), (88, y)], (90, 150, 190), 2)
    glass_hl(80, 80, 180, 5)
def alprazolam_powder():
    g = R(62, 98, 194, 228, 18); sh(g, (225, 236, 242), d=5)
    fl(I(g, R(62, 112, 194, 228)), (250, 250, 252)); sh(R(76, 140, 180, 198, 5), (245, 232, 180), d=3)
    sh(R(56, 68, 200, 104, 10), (40, 100, 120), d=4)
def oxycodone_base():
    sh(R(75, 88, 181, 228, 14), (232, 236, 240), d=5)
    c = R(68, 52, 188, 92, 8); sh(c, (40, 110, 230), d=4)
    for x in range(82, 180, 12): ln([(x, 54), (x, 90)], (25, 75, 170), 2, c)
    fl(R(75, 128, 181, 195), (250, 250, 250)); fl(R(75, 128, 181, 146), (40, 110, 230))
def codeine_syrup():
    b = P([(76, 228), (76, 118), (104, 96), (152, 96), (180, 118), (180, 228)]); sh(b, (120, 65, 30), d=6)
    fl(I(b, R(84, 118, 172, 220)), (165, 35, 105)); fl(I(b, R(84, 118, 172, 126)), (205, 85, 150))
    sh(R(104, 74, 152, 100, 3), (120, 65, 30), d=3); sh(R(96, 46, 160, 78, 6), (215, 40, 50), d=4)
    fl(R(84, 160, 172, 205, 4), (245, 235, 205)); glass_hl(86, 130, 150, 4)
def promethazine():
    sh(R(78, 70, 178, 228, 12), (240, 135, 30), d=6)
    sh(R(72, 42, 184, 80, 8), (245, 245, 245), d=4)
    fl(R(78, 112, 178, 195), (250, 250, 250)); fl(R(78, 112, 178, 128), (215, 70, 40))
def baking_soda():
    bx(52, 40, 120, 170, 48, 28, (240, 140, 30), top=(250, 210, 60))
    fl(R(52, 120, 172, 160+28-28+28), (250, 210, 60)); fl(E(112, 150, 26), (240, 140, 30)); fl(E(112, 150, 16), (250, 210, 60))
def mimosa_root_bark():
    strip(120, 90, 170, 52, -12, 1, (150, 72, 48)); strip(110, 150, 175, 54, 6, 2, (120, 58, 40)); strip(135, 205, 170, 46, -4, 3, (170, 90, 58))
def solvent_naphtha():
    b = R(55, 70, 201, 228, 12); sh(b, (200, 45, 40), d=6)
    sh(R(150, 38, 186, 76, 4), (150, 155, 165), d=3)
    sh(R(62, 48, 140, 90, 8), (200, 45, 40), d=4); erase(R(78, 62, 124, 80, 6))
    ln([(70, 120), (186, 215)], (150, 155, 165), 7, b); ln([(186, 120), (70, 215)], (150, 155, 165), 7, b)
def piperidine():
    g = P([(104, 38), (152, 38), (152, 98), (210, 205), (198, 228), (58, 228), (46, 205), (104, 98)]); sh(g, (215, 235, 230), d=5)
    fl(I(g, R(0, 160, 256, 256)), (110, 215, 120)); fl(I(g, R(0, 160, 256, 168)), (170, 240, 170))
    sh(R(96, 28, 160, 46, 4), (215, 235, 230), d=3)
    for x, y, r in [(110, 190, 6), (140, 200, 5), (125, 178, 4)]: dot(x, y, r, (200, 250, 205))
def cyclohexanone():
    body = R(58, 62, 198, 212); sh(body, (155, 165, 178), d=6)
    fl(I(body, R(58, 122, 198, 152)), (220, 80, 40))
    for y in (92, 180): ln([(58, y), (198, y)], (110, 118, 130), 3)
    sh(E(128, 212, 70, 22), (155, 165, 178), d=3); fl(I(E(128, 212, 70, 22), R(58, 200, 198, 212)), (155, 165, 178))
    fl(R(58, 62, 198, 212), (155, 165, 178)); sh(R(58, 62, 198, 212), (155, 165, 178), d=6)
    fl(I(R(58, 62, 198, 212), R(58, 122, 198, 152)), (220, 80, 40))
    for y in (92, 182): ln([(58, y), (198, y)], (110, 118, 130), 3)
    sh(E(128, 62, 70, 20), (190, 198, 208), d=3); dot(128, 62, 8, (110, 118, 130)); dot(160, 66, 5, (110, 118, 130))

# ---------- machines
def pill_press():
    bx(40, 160, 150, 44, 36, 20, (225, 228, 232))
    fl(R(60, 180, 100, 196, 3), (240, 120, 175))
    sh(R(90, 50, 140, 170, 4), (240, 120, 175), d=5); sh(R(72, 40, 160, 72, 8), (240, 120, 175), d=4)
    sh(R(108, 150, 122, 178), (150, 155, 165), d=2)
    tube([(160, 56), (205, 50)], 8, (150, 155, 165)); dot(208, 50, 11, (240, 120, 175))
    for x in (140, 160, 176): dot(x, 182, 6, (245, 150, 195))
def tar_still():
    bx(40, 200, 120, 24, 30, 14, (70, 70, 78))
    for x in (60, 85, 110): fl(P([(x, 206), (x+8, 190), (x+16, 206)]), (255, 170, 40))
    sh(U(R(40, 110, 160, 200, 36), E(100, 110, 60, 32)), (190, 110, 60), d=7)
    tube([(100, 70), (100, 40), (190, 40), (200, 100), (200, 160)], 16, (205, 125, 70))
    sh(R(176, 175, 224, 220, 6), (210, 232, 240), d=3); fl(R(180, 195, 220, 216, 4), (90, 60, 40))
    sh(E(100, 112, 24, 12), (225, 145, 90), d=2)
def blotter_dryer():
    bx(40, 40, 140, 170, 40, 22, (225, 228, 238), side=(150, 80, 205))
    fl(R(52, 78, 168, 198, 4), (80, 40, 120))
    for i, y in enumerate((90, 120, 150, 180)):
        fl(R(52, y+8, 168, y+13), (190, 190, 210))
        sh(R(60, y-6, 160, y+8), (250, 250, 250), d=2); fl(R(60, y-6, 160, y-2), (190, 130, 235))
    fl(R(60, 50, 160, 66), (150, 80, 205))
    for x in range(66, 160, 12): ln([(x, 53), (x, 63)], (225, 228, 238), 3)
def ket_evaporator():
    bx(40, 175, 150, 22, 36, 18, (240, 245, 245), top=(250, 252, 252))
    fl(P([(60, 195), (150, 195), (160, 188), (70, 188)]), (60, 60, 65))
    dot(66, 215, 7, (60, 190, 160))
    sh(R(105, 66, 143, 122, 4), (215, 242, 235), d=4)
    sh(E(124, 150, 52, 44), (215, 242, 235), d=6); fl(I(E(124, 150, 52, 44), R(0, 150, 256, 256)), (110, 225, 185))
    fl(E(124, 188, 40, 8), (255, 130, 40)); sh(R(110, 40, 138, 70, 4), (225, 120, 80), d=3)
    ln([(108, 130), (108, 165)], (255, 255, 255), 5)
def bar_press():
    bx(40, 195, 150, 20, 34, 14, (170, 175, 185))
    sh(R(54, 60, 74, 200, 3), (200, 205, 212), d=3); sh(R(150, 60, 170, 200, 3), (200, 205, 212), d=3)
    sh(R(44, 40, 180, 72, 6), (240, 240, 244), d=4)
    sh(R(104, 72, 130, 128, 3), (150, 155, 165), d=3); sh(R(112, 128, 122, 156), (200, 205, 212), d=2)
    sh(R(84, 156, 150, 170, 3), (150, 155, 165), d=3)
    sh(R(76, 178, 160, 196, 4), (250, 250, 250), d=3)
    dot(117, 44, 9, (210, 60, 60))
def oxy_tablet_press():
    bx(40, 160, 150, 50, 34, 18, (225, 230, 238))
    fl(R(56, 180, 110, 204, 3), (60, 120, 230))
    sh(R(100, 90, 130, 165), (60, 120, 230), d=4)
    fl(P([(52, 140), (170, 140), (190, 170), (70, 170)]), (110, 120, 135))
    sh(E(118, 148, 66, 20), (190, 198, 210), d=4)
    sh(P([(70, 34), (170, 34), (140, 100), (100, 100)]), (60, 120, 230), d=5)
    sh(R(64, 28, 176, 44, 5), (95, 150, 245), d=3)
    for x in (92, 118, 144): dot(x, 150, 7, (70, 130, 235))
def syrup_mixer():
    bx(36, 195, 140, 20, 36, 16, (200, 195, 215))
    sh(R(135, 60, 168, 205, 4), (150, 80, 205), d=4)
    sh(R(56, 40, 178, 96, 22), (150, 80, 205), d=5); fl(E(80, 68, 8), (225, 200, 245))
    sh(R(102, 96, 112, 140), (190, 195, 205), d=2)
    sh(U(E(107, 150, 18, 28)), (210, 215, 225), d=3)
    b = P([(50, 135), (170, 135), (152, 205), (68, 205)]); sh(b, (190, 195, 210), d=5)
    fl(E(110, 136, 60, 9), (110, 40, 160)); fl(E(100, 134, 26, 3), (190, 120, 235))
def crack_cooker():
    bx(34, 190, 160, 26, 34, 16, (70, 72, 80))
    for x in (58, 82, 106, 130): fl(P([(x, 198), (x+9, 178), (x+18, 198)]), (255, 150, 30)); fl(P([(x+5, 198), (x+9, 186), (x+13, 198)]), (255, 230, 90))
    sh(R(54, 118, 170, 182, 10), (245, 205, 40), d=6)
    sh(R(64, 74, 160, 124, 8), (200, 205, 215), d=5)
    sh(R(160, 88, 216, 100, 5), (60, 60, 70), d=3)
    sh(R(166, 130, 204, 140, 4), (60, 60, 70), d=2)
    for x in (90, 115, 140): ln([(x, 70), (x+8, 52), (x-4, 36)], (240, 245, 250), 4)
def dmt_extractor():
    bx(34, 205, 140, 14, 30, 12, (70, 72, 80))
    sh(R(50, 40, 62, 210), (100, 105, 115), d=2)
    ln([(62, 130), (112, 130)], (150, 155, 165), 6)
    sh(P([(112, 66), (168, 66), (180, 125), (140, 160), (100, 125)]), (235, 235, 240), d=5)
    fl(P([(104, 105), (176, 105), (180, 125), (140, 160), (100, 125)]), (245, 150, 30))
    fl(P([(108, 108), (172, 108), (176, 114), (104, 114)]), (255, 200, 90))
    sh(R(132, 155, 148, 185), (235, 235, 240), d=2); sh(R(118, 175, 164, 183), (245, 130, 30), d=2)
    sh(R(124, 40, 156, 70, 4), (245, 130, 30), d=3)
    sh(P([(120, 185), (162, 185), (156, 222), (126, 222)]), (225, 238, 245), d=3); fl(P([(124, 205), (158, 205), (156, 222), (126, 222)]), (245, 150, 30))
def pcp_reactor():
    bx(50, 205, 110, 14, 28, 10, (110, 120, 135))
    body = R(60, 98, 170, 205, 14); sh(body, (160, 205, 232), d=6)
    sh(R(52, 90, 178, 108, 5), (200, 215, 230), d=3); sh(R(52, 196, 178, 214, 5), (200, 215, 230), d=3)
    for x in (66, 92, 118, 144, 166): dot(x, 99, 3, (80, 95, 115)); dot(x, 205, 3, (80, 95, 115))
    sh(E(115, 92, 50, 30), (175, 215, 240), d=5)
    tube([(115, 70), (115, 52)], 8, (110, 120, 135))
    sh(E(115, 36, 26), (235, 240, 245), d=3); dot(115, 36, 19, (250, 252, 255))
    ln([(115, 36), (128, 26)], (215, 40, 40), 4); dot(115, 36, 3, (40, 40, 40))
    tube([(170, 150), (205, 150)], 10, (110, 120, 135)); dot(208, 150, 14, (215, 55, 55)); dot(208, 150, 5, (120, 30, 30))
    ln([(72, 130), (72, 190)], (255, 255, 255), 5)

ICONS = [molly, tar, blotter, ketamine, xanax, oxy, lean, crack, dmt, pcp,
         safrole_oil, pill_binder, morphine_base, acetic_anhydride, ergot_extract, blotter_paper, ketamine_powder,
         saline_solution, alprazolam_powder, oxycodone_base, codeine_syrup, promethazine, baking_soda, mimosa_root_bark,
         solvent_naphtha, piperidine, cyclohexanone,
         pill_press, tar_still, blotter_dryer, ket_evaporator, bar_press, oxy_tablet_press, syrup_mixer, crack_cooker,
         dmt_extractor, pcp_reactor]

if __name__ == "__main__":
    names = []
    for f in ICONS:
        new(); f(); finish(f.__name__); names.append(f.__name__)
    cols, cell = 7, 230
    rows = -(-len(names)//cols)
    sheet = Image.new("RGB", (cols*cell, rows*(cell+20)), (60, 60, 64))
    d = ImageDraw.Draw(sheet); font = ImageFont.load_default(size=15)
    for i, n in enumerate(names):
        im = Image.open(os.path.join(OUT, n+".png"))
        x, y = (i % cols)*cell, (i//cols)*(cell+20)
        sheet.paste(im.resize((206, 206), Image.LANCZOS), (x+12, y+4), im.resize((206, 206), Image.LANCZOS))
        d.text((x+cell//2, y+cell+2), n, fill=(230, 230, 230), font=font, anchor="mt")
    sheet.save(os.path.join(ROOT, "tools", "icons_sheet.png"))
    print(len(names), "icons")
