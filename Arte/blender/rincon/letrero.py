"""Letrero pintado de la pulpería (máscara en grises). Python común con Pillow. Uso: letrero.py salida.png"""
import sys
from PIL import Image, ImageDraw, ImageFont
W, H = 4096, 512
f = ImageFont.truetype("C:/Windows/Fonts/BOOKOSB.TTF", 400)
im = Image.new("L", (W, H), 0); d = ImageDraw.Draw(im)
t = "PULPERIA"; esp = 70
ancho = sum(d.textlength(c, f) for c in t) + esp * (len(t) - 1); x = (W - ancho) / 2
for c in t:
    d.text((x, 262), c, 255, font=f, anchor="lm"); x += d.textlength(c, f) + esp
im.save(sys.argv[1])
