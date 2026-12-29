"""Sonidos del juego hechos por cuenta (numpy + scipy), sin grabaciones de terceros.
Uso: python Arte/sonidos/sintetizar.py [milonga.wav]   -> Assets/Resources/Sonidos/*.wav"""
import sys, os
import numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt, sosfiltfilt, fftconvolve
SR = 44100
SAL = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Sonidos"); os.makedirs(SAL, exist_ok=True)
R = np.random.default_rng(1867)

def n(s): return int(s * SR)
def T(s): return np.arange(n(s)) / SR
def ruido(s): return R.standard_normal(n(s))
def banda(x, a, b, o=2): return sosfilt(butter(o, [a, b], "band", fs=SR, output="sos"), x)
def bajos(x, f, o=2): return sosfilt(butter(o, f, "low", fs=SR, output="sos"), x)
def altos(x, f, o=2): return sosfilt(butter(o, f, "high", fs=SR, output="sos"), x)
def rosa(m):
    f = np.fft.rfft(R.standard_normal(m)); k = np.arange(len(f)); k[0] = 1
    x = np.fft.irfft(f / np.sqrt(k), m); return x / x.std()
def lento(m, hz):
    """Curva al azar suave entre 0 y 1 que cierra en bucle."""
    k = max(3, int(m / SR * hz)); p = R.random(k); p = np.append(p, p[0]); x = np.linspace(0, k, m, endpoint=False)
    i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f); return p[i] * (1 - f) + p[i + 1] * f
def bucle(x, s=1.5):
    """Funde el final con el principio para que no se note el corte."""
    c = n(s); f = np.linspace(0, 1, c); y = x[:-c].copy(); y[:c] = x[:c] * np.sqrt(f) + x[-c:] * np.sqrt(1 - f); return y
def cae(s, t60): return np.exp(-6.9 * T(s) / t60)
def pon(b, x, t, v=1.0):
    i = n(t); m = min(len(x), len(b) - i)
    if m > 0: b[i:i + m] += x[:m] * v
def guardar(nombre, x, pico=0.8, bordes=True):
    x = np.asarray(x, float); x = x - x.mean()
    if bordes: f = min(n(0.004), len(x) // 4); x[:f] *= np.linspace(0, 1, f); x[-f:] *= np.linspace(1, 0, f)
    x = x / np.abs(x).max() * pico
    sf.write(f"{SAL}/{nombre}.wav", x, SR, subtype="PCM_16"); print(f"{nombre:16s} {len(x)/SR:5.1f} s  rms {20*np.log10(np.sqrt((x**2).mean())):.0f} dB")

# ---------- ambiente (bucles) ----------
def viento():
    m = n(25.5); g = lento(m, 0.35); g2 = lento(m, 0.9); x = rosa(m)
    grave = bajos(x, 260) * (0.45 + 0.8 * g)
    silba = banda(rosa(m), 420, 900) * g ** 2 * (0.5 + 0.5 * g2) * 0.55
    pasto = banda(R.standard_normal(m), 2500, 7500) * (0.15 + g * g2) * 0.16      # el pajonal que se roza
    guardar("viento", bucle(grave + silba + pasto), 0.7, False)
def lluvia():
    m = n(13.5); x = altos(R.standard_normal(m), 900) * 0.22 + bajos(rosa(m), 500) * 0.12
    for _ in range(1500):
        f = R.uniform(1200, 5200); s = 0.018; pon(x, np.sin(2*np.pi*f*T(s)) * cae(s, 0.012), R.uniform(0, m/SR - 0.03), R.uniform(0.1, 0.55))
    guardar("lluvia", bucle(x), 0.65, False)
def grillos():
    m = n(17.5); x = np.zeros(m)
    for f, per, v in [(4300, 0.62, 1), (4650, 0.81, 0.6), (3900, 1.07, 0.45), (5100, 0.55, 0.25)]:
        t = R.random() * per
        while t < m/SR - 0.3:
            for q in range(3 if f < 5000 else 4):
                s = 0.028; pon(x, np.sin(2*np.pi*f*T(s)*(1+R.normal(0,.001))) * np.hanning(n(s)), t + q*0.044, v*R.uniform(0.75, 1))
            t += per * R.uniform(0.94, 1.08)
    for _ in range(9):                                                                # sapo lejano
        t = R.uniform(0, m/SR - 1); s = 0.16
        for q in range(R.integers(2, 5)): pon(x, bajos(np.sign(np.sin(2*np.pi*92*T(s))), 700) * np.hanning(n(s)), t + q*0.24, 0.16)
    guardar("grillos", bucle(x + bajos(rosa(m), 300) * 0.02), 0.45, False)
def fuego():
    m = n(13.5); x = bajos(rosa(m), 180) * (0.35 + 0.5 * lento(m, 3)) * 0.5 + banda(R.standard_normal(m), 700, 3500) * (0.1 + 0.3 * lento(m, 5)) * 0.12
    for _ in range(170):
        s = R.uniform(0.004, 0.03); c = banda(ruido(s + 0.01), R.uniform(900, 2500), R.uniform(3500, 9000)) * cae(s + 0.01, s); pon(x, c, R.uniform(0, m/SR - 0.05), R.exponential(0.55))
    guardar("fuego", bucle(np.tanh(x * 1.1)), 0.75, False)

# ---------- pájaros ----------
def canto(notas):
    """notas: (inicio, dura, f0, f1, volumen, vibrato en Hz, hondura)"""
    b = np.zeros(n(max(a + d for a, d, *_ in notas) + 0.7))
    for a, d, f0, f1, v, vib, h in notas:
        t = T(d); f = f0 + (f1 - f0) * t / d + h * np.sin(2*np.pi*vib*t); fase = 2*np.pi*np.cumsum(f)/SR
        pon(b, (np.sin(fase) + 0.18*np.sin(2*fase)) * np.sin(np.pi * np.linspace(0, 1, len(t))) ** 0.6, a, v)
    eco = ruido(0.6) * cae(0.6, 0.55); return b + 0.02 * fftconvolve(b, eco)[:len(b)]
def pajaros():
    guardar("pajaro1", canto([(i*0.11, 0.075, 3300+R.uniform(-80, 80), 2700, 0.6+0.02*i, 0, 0) for i in range(11)]), 0.5)                 # repique que baja
    guardar("pajaro2", canto([(0, .16, 2500, 3100, .7, 0, 0), (.22, .1, 3400, 3300, .8, 0, 0), (.36, .34, 2900, 2250, 1, 22, 90)]), 0.5)      # silbo de tres notas
    guardar("pajaro3", canto([(i*0.19, .1, 4100, 3500 if i % 2 else 4500, .7, 0, 0) for i in range(5)]), 0.4)
    b = np.zeros(n(1.7))                                                                                                             # tero: grito doble, áspero
    for i, t0 in enumerate([0, .2, .46, .66, .95, 1.15]):
        t = T(.13); f = 1500 + 900*np.sin(np.pi*t/.13); q = np.sin(2*np.pi*np.cumsum(f)/SR); q = np.tanh(2.5*q + .8*np.sin(4*np.pi*np.cumsum(f)/SR)); pon(b, banda(q, 900, 6000) * np.hanning(len(t)), t0, .8 if i % 2 else 1)
    guardar("tero", b, 0.5)

# ---------- pasos y cascos ----------
def pasos():
    for i in range(4):
        s = 0.26; x = np.zeros(n(s)); pon(x, np.sin(2*np.pi*(78+6*i)*T(.09)) * cae(.09, .07), 0, .5)
        for t0, v in [(0, 1), (R.uniform(.05, .08), .55)]:                                          # taco y punta sobre pasto seco
            y = banda(ruido(.13), 700, 6500) * cae(.13, .1); y *= 0.4 + R.random(len(y)) ** 6 * 2.2; pon(x, y, t0, v*.32)
        guardar(f"paso{i+1}", x, 0.6)
    for i in range(3):
        s = 0.3; x = np.zeros(n(s)); f = 62 + 9*i; t = T(.16)
        pon(x, np.sin(2*np.pi*(f*t + 40*.03*(1-np.exp(-t/.03)))) * cae(.16, .15), 0, 1); pon(x, banda(ruido(.12), 250, 1800) * cae(.12, .08), .002, .5); pon(x, banda(ruido(.18), 1500, 6000) * cae(.18, .16), .02, .07)
        guardar(f"casco{i+1}", x, 0.8)

# ---------- pelea ----------
def silbido(nombre, s, f0, f1, v):
    m = n(s); e = np.sin(np.pi * np.linspace(0, 1, m) ** 0.7) ** 2.2; x = R.standard_normal(m); y = np.zeros(m); b = 400
    for i in range(0, m, b):                                                                          # filtro que sube y baja con el movimiento
        f = f0 + (f1 - f0) * e[min(i, m-1)]; a = max(0, i - 1500); q = sosfilt(butter(2, [f*.7, min(f*1.5, 18000)], "band", fs=SR, output="sos"), x[a:i+b]); y[i:i+b] = q[i-a:]
    guardar(nombre, bajos(y, 9000) * e, v)
def metal(s, base, largo, golpe):
    x = np.zeros(n(s)); t = T(s)
    for r, a in [(1, .7), (1.83, 1), (2.76, .9), (3.51, .6), (5.4, .75), (6.79, .4), (8.93, .35), (11.3, .2)]:
        f = base * r * R.uniform(.985, 1.015); x += a * np.sin(2*np.pi*f*t + R.random()*6) * np.exp(-6.9*t/(largo/np.sqrt(r))) * (1 + .25*np.sin(2*np.pi*R.uniform(4, 11)*t))
    pon(x, altos(ruido(.02), 2500) * cae(.02, .012), 0, golpe); return x
def carne(f, seco, humedo):
    s = .32; x = np.zeros(n(s)); t = T(.2); pon(x, np.sin(2*np.pi*(f*t + 55*.02*(1-np.exp(-t/.02)))) * cae(.2, .16), 0, 1)
    pon(x, banda(ruido(.06), 500, 3200) * cae(.06, .035), 0, seco); pon(x, banda(ruido(.2), 300, 1500) * cae(.2, .15) * (R.random(n(.2)) ** 3 * 2), .015, humedo); return np.tanh(1.6*x)
def pelea():
    silbido("aire_puno", .22, 250, 1100, .5); silbido("aire_hoja", .3, 700, 3600, .55)
    for i in range(3): guardar(f"golpe{i+1}", carne(72+8*i, .8, .25), 0.9)
    for i in range(2):
        x = carne(64+6*i, .5, .7); pon(x, altos(ruido(.07), 3000) * cae(.07, .05), 0, .35); guardar(f"tajo{i+1}", x, 0.85)
    for i in range(3): guardar(f"choque{i+1}", metal(.9, 830+140*i, .8, 1.4), 0.75)
    guardar("parada", metal(1.5, 1010, 1.5, 1.8), 0.8)
    x = carne(95, 1, .1); pon(x, banda(ruido(.08), 200, 900) * cae(.08, .06), 0, .8); guardar("bloqueo", x, 0.8)
    x = np.zeros(n(.6)); t = T(.12)
    pon(x, np.sin(2*np.pi*58*t)*cae(.12, .12), .05, 1); pon(x, banda(ruido(.35), 200, 2600)*cae(.35, .3), .04, .5); pon(x, np.sin(2*np.pi*50*t)*cae(.12, .12), .22, .7); guardar("caida", x, 0.85)

# ---------- arco ----------
def arco():
    s = 1.3; x = np.zeros(n(s)); t = 0.0
    while t < s - .05:                                                                                # madera que cruje al doblarse
        d = .012; f = 380 + 420*t/s; pon(x, (np.sin(2*np.pi*f*T(d)) + .5*banda(ruido(d), 500, 3000)) * cae(d, .008), t, R.uniform(.2, .9) * (.3 + t/s)); t += R.uniform(.012, .05)
    guardar("tensar", bajos(x, 3500), 0.35)
    s = .55; t = T(s); x = np.zeros(n(s))
    for k in range(1, 9): x += np.sin(2*np.pi*118*k*(1+.0008*k*k)*t) * np.exp(-6.9*t/(.4/k**.6)) / k**.8
    pon(x, banda(ruido(.05), 600, 5000)*cae(.05, .03), 0, 1.6); y = banda(ruido(.35), 1800, 6500) * np.hanning(n(.35)); pon(x, y, .02, .22); guardar("soltar", x, 0.8)
    x = np.zeros(n(.4)); pon(x, np.sin(2*np.pi*165*T(.1))*cae(.1, .08), 0, 1); pon(x, banda(ruido(.05), 700, 4500)*cae(.05, .03), 0, .9); t = T(.35); pon(x, np.sin(2*np.pi*46*t)*np.sin(2*np.pi*230*t)*cae(.35, .28), .01, .35); guardar("flecha", x, 0.8)

viento(); lluvia(); grillos(); fuego(); pajaros(); pasos(); pelea(); arco()
if len(sys.argv) > 1:
    x, sr = sf.read(sys.argv[1]); x = x.mean(1) if x.ndim > 1 else x
    x = np.interp(np.arange(0, len(x)/sr, 1/SR), np.arange(len(x))/sr, x); x[-n(4):] *= np.linspace(1, 0, n(4)) ** 1.5
    guardar("milonga", bajos(altos(x, 70), 7500), 0.75)
