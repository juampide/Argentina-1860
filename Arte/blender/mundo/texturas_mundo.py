"""Texturas propias del mundo, mezcladas a partir de las CC0 de Poly Haven y ambientCG que ya están en el proyecto.
Correr con el Python de Blender (trae numpy y OpenImageIO):  python.exe -I Arte/blender/mundo/texturas_mundo.py Salida: Assets/Texturas/Mundo."""
import os
import numpy as np
import OpenImageIO as oiio
RAIZ = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
PH, AM, OUT = (os.path.join(RAIZ, 'Assets', 'Texturas', *p) for p in (('Terceros', 'PolyHaven'), ('Terceros', 'ambientCG'), ('Mundo',)))
N = 2048
rnd = np.random.default_rng(1867)

def medida(b, h, w): return b if (b.spec().height, b.spec().width) == (h, w) else oiio.ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h, 0, 1, 0, b.nchannels))
def lee(p, n=N): return medida(oiio.ImageBuf(p), n, n).get_pixels(oiio.FLOAT)[..., :3].astype(np.float32)
def escribe(a, p, q):
    b = oiio.ImageBuf(np.ascontiguousarray(np.clip(a, 0, 1).astype(np.float32))); b.set_write_format(oiio.UINT8); b.specmod().attribute('Compression', f'jpeg:{q}')
    if not b.write(p): raise SystemExit(b.geterror())
def ph(n, k='color', t=N): return lee(f'{PH}/{n}/{n}_{k}.jpg', t)
def am(n, k='Color', t=N): return lee(f'{AM}/{n}/{n}_2K-JPG_{k}.jpg', t)
def guarda(a, n, q=90): escribe(a, f'{OUT}/{n}.jpg', q)
def hexa(h): return np.float32([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
def luz(a): return a @ np.float32([.299, .587, .114])

def ruido(n, f, oct=4):
    """ruido que se repite sin costura, de 0 a 1"""
    s = np.zeros((n, n), np.float32); amp = 1; tot = 0
    for _ in range(oct):
        g = rnd.random((f, f)).astype(np.float32); g = np.pad(g, 2, mode='wrap')
        t = int((f + 4) * n / f); k = medida(oiio.ImageBuf(g[..., None].copy()), t, t).get_pixels(oiio.FLOAT)[..., 0]; o = int(2 * n / f)
        s += amp * k[o:o + n, o:o + n]; tot += amp; amp *= .5; f *= 2
    s /= tot; return np.clip((s - s.min()) / (s.max() - s.min()), 0, 1)

def rampa(a, colores, media=None):
    """recolorea por luminancia normalizada: conserva el detalle y cambia el tono"""
    l = luz(a); lo, hi = np.percentile(l, (1, 99)); l = np.clip((l - lo) / (hi - lo), 0, 1)
    c = np.stack([hexa(x) for x in colores]); x = np.linspace(0, 1, len(c))
    r = np.empty(l.shape + (3,), np.float32)
    for i in range(3): r[..., i] = np.interp(l, x, c[:, i])
    return r

def mez(a, b, m): return a * (1 - m[..., None]) + b * m[..., None]
def suave(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def neutra(a, media=.80, fuerza=.75):
    """en grises, para teñirla con el color de cada pieza"""
    l = luz(a); l = (l - l.mean()) / l.std() * .13 * fuerza / .75 + media
    return np.repeat(np.clip(l, .25, 1)[..., None], 3, -1)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    # paja del quincho: gris de Poly Haven llevado a paja asoleada, con manchas viejas
    p = ph('thatch_roof_angled')
    paja = mez(rampa(p, ('#2b2116', '#6d5636', '#a88b58', '#d6bd86')), rampa(p, ('#26211b', '#5a4d3c', '#8b7c63', '#b3a68c')), suave(ruido(N, 4), .4, .75) * .75)
    guarda(paja, 'paja_color')
    # adobe: barro revocado con caída que muestra los ladrillos crudos
    a = rampa(ph('rough_plaster_broken'), ('#4a3522', '#8a6a48', '#a98a62', '#c9ad84')) * .5 + ph('rough_plaster_broken') * np.float32([.95, .90, .85]) * .5
    guarda(a, 'adobe_color')
    l = rampa(ph('rough_plaster_brick_02'), ('#3a2a1b', '#7a5c3e', '#9c7d58', '#c4a77e'))
    guarda(l, 'adobe_crudo_color')
    # maderas
    guarda(ph('rough_wood') * np.float32([1.0, .86, .72]) * .98, 'palo_color')
    guarda(rampa(ph('old_planks_02'), ('#1f1610', '#553f2c', '#7d6148', '#a08468')), 'tabla_color')
    guarda(neutra(ph('rough_wood')), 'fibra_neutra')
    guarda(neutra(ph('worn_plaster_wall'), .86, .30) * .5 + neutra(ph('dirt'), .86, .45) * .5, 'lisa_neutra')
    guarda(rampa(ph('clay_roof_tiles_02'), ('#3a1d12', '#7e3f27', '#a55a3a', '#c98a63')) * .6 + ph('clay_roof_tiles_02') * .4 * np.float32([.9, .9, 1.0]), 'teja_color')
    # suelo de la pampa
    m1, m2 = ruido(N, 5), ruido(N, 9)
    verde = mez(rampa(am('Grass004'), ('#23280f', '#4d5524', '#767a3a', '#a09a58')), rampa(ph('forrest_ground_01'), ('#2a2413', '#5d5a2c', '#868046', '#b0a270')), suave(m1, .45, .7) * .8)
    verde = mez(verde, rampa(ph('leafy_grass'), ('#2c2716', '#6b6034', '#948656', '#b9aa7c')), suave(m2, .6, .85) * .6)
    guarda(verde, 'pasto_verde_color')
    seco = mez(rampa(am('Grass005'), ('#3a2f18', '#7d6a3a', '#a8925a', '#d0bb85')), rampa(ph('withered_grass'), ('#493a22', '#8d7647', '#b39c6c', '#d4c196')), suave(m2, .4, .7) * .85)
    guarda(seco, 'pasto_seco_color')
    tierra = mez(rampa(ph('dirt'), ('#3b2c1d', '#6e573c', '#8c7252', '#b49c78')), rampa(ph('brown_mud_02'), ('#2c2015', '#5c4630', '#7f6649', '#a68c68')), suave(m1, .5, .72) * .8)
    guarda(tierra, 'tierra_color')
    guarda(ph('grass_path_2') * np.float32([.9, .82, .68]), 'camino_color')
    nv = am('Grass004', 'NormalGL') * .5 + ph('forrest_ground_01', 'relieve') * .5; guarda(nv, 'pasto_verde_relieve')
    guarda(am('Grass005', 'NormalGL') * .5 + ph('withered_grass', 'relieve') * .5, 'pasto_seco_relieve')
    guarda(ph('dirt', 'relieve') * .5 + ph('brown_mud_02', 'relieve') * .5, 'tierra_relieve')
    # ciudad de 1867: ladrillo de vereda gastado y empedrado con barro
    guarda(rampa(ph('double_brick_floor'), ('#2e1f17', '#744b37', '#95694f', '#b8937a')), 'ladrillo_piso_color')
    guarda(ph('cobblestone_large_01') * np.float32([.88, .84, .78]), 'empedrado_color')
    fs = sorted(f for f in os.listdir(OUT) if f.endswith('.jpg')); S = 300
    o = np.zeros((S * ((len(fs) + 5) // 6), S * 6, 3), np.float32)
    for i, f in enumerate(fs): y, x = S * (i // 6), S * (i % 6); o[y:y + S, x:x + S] = lee(f'{OUT}/{f}', S)
    escribe(o, f'{RAIZ}/Library/CapturasMCP/tex3.jpg', 88); print(*fs)
