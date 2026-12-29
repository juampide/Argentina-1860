# Ruidos de la mesa de truco hechos por código: naipe sobre la madera y mazo barajado.
# Uso: python Arte/truco/sonidos.py  → Assets/Resources/Sonidos/naipe1..3.wav y barajar.wav
import os, wave
import numpy as np
SR = 44100; SAL = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Sonidos"); r = np.random.default_rng(3)
def filtro(x, a):   # pasabajos simple
    y = np.zeros_like(x); v = 0.
    for i, k in enumerate(x): v += a * (k - v); y[i] = v
    return y
def golpe(n, tono, brillo):
    t = np.arange(n) / SR
    papel = filtro(r.normal(size=n), brillo) * np.exp(-t * 95) * np.minimum(1, t * 900)
    mesa = np.sin(2 * np.pi * tono * t * (1 - t * .8)) * np.exp(-t * 48) * .55
    return papel * 1.5 + mesa
def guardar(nom, x):
    x = x / np.abs(x).max() * .72; w = wave.open(os.path.join(SAL, nom + ".wav"), "wb"); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype("<i2").tobytes()); w.close()
for i, (t, b) in enumerate(((150, .5), (172, .42), (134, .58))): guardar(f"naipe{i + 1}", golpe(int(SR * .16), t, b))
x = np.zeros(int(SR * 1.0))
for k in range(26):   # el mazo: muchas cartas livianas que caen cada vez más rápido
    p = int(SR * (.03 + .72 * (k / 26) ** .8)); g = golpe(int(SR * .05), 300, .75)[: len(x) - p]; x[p:p + len(g)] += g * r.uniform(.35, .8)
guardar("barajar", x)
