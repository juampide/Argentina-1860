"""Copia al proyecto los objetos CC0 de Poly Haven: modelo, color (con transparencia si la tiene) y relieve en PNG.
Uso: python.exe -I objetos.py CARPETA_POLYHAVEN SALIDA"""
import sys, os, shutil, glob
import numpy as np, OpenImageIO as oiio
PH, SAL = sys.argv[1:3]
def leer(p, n): return oiio.ImageBuf(p).get_pixels(oiio.FLOAT)[..., :n]
def png(p, a):
    b = oiio.ImageBuf(np.clip(a, 0, 1).astype(np.float32).copy(order="C")); b.set_write_format(oiio.UINT8)
    if a.shape[2] == 4: b.specmod().attribute("oiio:UnassociatedAlpha", 1)
    if not b.write(p): raise SystemExit(b.geterror())
for a in "wine_barrel_01 wooden_crate_01 wooden_bucket_01 wooden_bucket_02 wooden_stool_02 painted_wooden_bench wicker_basket_01 planter_pot_clay wooden_lantern_01 shrub_sorrel_01 weed_plant_02 painted_wooden_chair_02 wooden_table_02 ceramic_vase_04 ceramic_pot brass_pot_02 brass_pan_01 wooden_candlestick wooden_bowl_02".split():
    d = os.path.join(SAL, a); os.makedirs(d, exist_ok=True); shutil.copy(f"{PH}/{a}/{a}_1k.fbx", f"{d}/{a}.fbx"); t = f"{PH}/{a}/textures/{a}_"
    c = leer(t + "diff_1k.jpg", 3)
    if os.path.exists(t + "alpha_1k.png"): c = np.dstack([c, leer(t + "alpha_1k.png", 1)])
    png(f"{d}/{a}_color.png", c); png(f"{d}/{a}_relieve.png", leer(t + "nor_gl_1k.exr", 3)); print(a)
