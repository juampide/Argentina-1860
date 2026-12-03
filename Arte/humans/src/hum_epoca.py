"""Peinados y barbas de 1867 + generador de caras de época sobre Humans. Se importa ANTES de build_hair."""
import numpy as np
import hum_styles, hum_faces

hum_styles.HAIR.update({
    "Peinado": dict(cap=0.004, spacing=0.017, length=(0.030, 0.050), flow="part", part_x=0.030, lift=0.05, stiff=0.6,
                    width=0.026, thick=0.006, gravity=0.5, hug=0.004),
    "Corto": dict(cap=0.004, spacing=0.016, length=(0.028, 0.042), flow="back", lift=0.04, stiff=0.65,
                  width=0.024, thick=0.006, gravity=0.3, hug=0.004),
    "Melena": dict(cap=0.004, spacing=0.018, length=(0.12, 0.17), flow="part", part_x=0.0, lift=0.05, stiff=0.4,
                   width=0.032, thick=0.007, gravity=1.3, steps=14, hug=0.006, cover_ears=True, curl=0.35),
})
hum_styles.HAIR.update({
    "Entradas": dict(cap=0.004, spacing=0.017, length=(0.030, 0.045), flow="part", part_x=0.030, lift=0.05, stiff=0.6,
                     width=0.026, thick=0.006, gravity=0.5, hug=0.004, recede=0.45),
    "Gaucho": dict(cap=0.004, spacing=0.018, length=(0.075, 0.105), flow="part", part_x=0.0, lift=0.05, stiff=0.45,
                   width=0.030, thick=0.007, gravity=1.0, steps=12, hug=0.006, cover_ears=True, curl=0.25),
    # mujeres: raya al medio y rodete bajo, rodete alto, bucles, melena suelta
    "RodeteBajo": dict(smooth=0.15, cap=0.004, spacing=0.017, flow="tie", tie=(0.0, 0.080, 0.015), lift=0.04, stiff=0.5,
                       width=0.028, thick=0.006, hug=0.004, cover_ears=True, bun=dict(radius=0.040, n=26, width=0.040, thick=0.020)),
    "RodeteAlto": dict(smooth=0.15, cap=0.004, spacing=0.017, flow="tie", tie=(0.0, 0.035, 0.085), lift=0.05, stiff=0.5,
                       width=0.028, thick=0.006, hug=0.004, bun=dict(radius=0.042, n=26, width=0.040, thick=0.020)),
    "Bucles": dict(cap=0.004, spacing=0.016, length=(0.11, 0.17), flow="part", part_x=0.0, lift=0.08, stiff=0.3,
                   width=0.026, thick=0.008, gravity=0.9, steps=14, hug=0.006, cover_ears=True, curl=1.0),
    "Suelta": dict(cap=0.004, spacing=0.019, length=(0.20, 0.27), flow="part", part_x=0.0, lift=0.06, stiff=0.45,
                   width=0.034, thick=0.007, gravity=2.0, steps=16, hug=0.006, cover_ears=True),
    "Trenza": dict(cap=0.003, spacing=0.018, flow="tie", tie=(0.0, 0.080, 0.020), lift=0.05, stiff=0.35, smooth=0.15,
                   width=0.03, thick=0.006, hug=0.003, cover_ears=True,
                   tail=dict(braid=True, length=(0.28, 0.34), width=0.034, radius=0.012, turns=5.0)),
    "ColaTrenza": dict(smooth=0.15, cap=0.003, spacing=0.018, flow="tie", tie=(0.0, 0.075, 0.03), lift=0.05, stiff=0.35,
                       width=0.03, thick=0.006, hug=0.003, cover_ears=True,
                       tail=dict(n=16, length=(0.26, 0.32), width=0.022)),
})
hum_styles.BEARD.update({
    "Patillas": dict(cap=0.0035, cheeks=0.0, no_mustache=True, sideburns=True, jaw_band=0.012),
    "BarbaCorta": dict(cap=0.005, spacing=0.0095, length=(0.012, 0.020), chin_extra=0.03, chin_r=0.03,
                       converge=1.2, lift=0.02, width=0.017, thick=0.005, gravity=0.6, cheeks=0.6, hug=0.003,
                       sideburns=True),
    "Manubrio": dict(cap=0.0025, spacing=0.007, length=(0.034, 0.048), lift=0.0, width=0.012, thick=0.004,
                     gravity=0.05, mustache_only=True, hug=0.003),
    "Candado": dict(cap=0.003, spacing=0.010, length=(0.014, 0.022), chin_extra=0.022, chin_r=0.022,
                    converge=2.0, lift=0.0, width=0.016, thick=0.005, gravity=0.8, chin_only=True, hug=0.003),
})

COLORES = {   # sRGB aproximado de pelo natural
    "negro": "#1b1512", "castano_oscuro": "#3a2518", "castano": "#5c3b22", "castano_rojizo": "#7a3a1c",
    "colorado": "#9a4a22", "castano_claro": "#7a5632", "gris_oscuro": "#5a5652", "rubio_oscuro": "#8a6a3a", "canoso": "#8a8580",
}


def cara_epoca(seed, anc=(0.05, 0.10, 0.85), edad=0.2, pelo="Peinado", barba=None, color="castano", color_barba=None,
               iris=None, sexo="m", tono=None, cejas="Normal"):
    """Hombre de 1867 sin ropa ni cascos. anc = (africano, asiatico/indigena, europeo); edad 0.12~25 años .. 0.5~55."""
    for k in range(200):
        f = hum_faces.random_face(seed + k * 101)
        if f["masc"] == (sexo == "m"):
            break
    w = {k: v for k, v in f["keys"].items() if k not in ("Old", "Young", "AncAfrican", "AncAsian", "AncEuropean")}
    s = sum(anc)
    for key, a in zip(("AncAfrican", "AncAsian", "AncEuropean"), anc):
        w[key] = a / s
    if edad < 0.12:
        w["Young"] = (0.12 - edad) / 0.12 * 0.8
    else:
        w["Old"] = (edad - 0.12) * 0.75
    g = w.get("Masculine", 0.0) - w.get("Feminine", 0.0)
    for k, (a, b) in hum_faces.CORRECTIVES.items():
        w[k] = g * w.get(b, 0.0) if (a == "Masculine" and b.startswith("Anc")) else w.get(a, 0.0) * w.get(b, 0.0)
    f["keys"] = w
    a = np.array(anc, float) / s
    t = 0.15 * a[2] + 0.45 * a[1] + 0.85 * a[0]
    t = min(max(t if tono is None else tono, 0.0), 1.0) * (len(hum_faces.SKIN_TONES) - 1)
    i = int(t)
    tone = np.array(hum_faces.srgb(hum_faces.SKIN_TONES[i])) * (1 - (t - i)) + \
        np.array(hum_faces.srgb(hum_faces.SKIN_TONES[min(i + 1, len(hum_faces.SKIN_TONES) - 1)])) * (t - i)
    root = hum_faces.srgb(COLORES[color])
    f["props"].update(tone=tuple(tone), hair=root, stubble=0.0, age=max(0.0, (edad - 0.4) / 0.6) * 1.1,
                      scalp=1.0, beard_shadow=0.3 if barba else 0.0)
    if iris:
        f["props"]["iris"] = hum_faces.srgb(hum_faces.IRIS[iris])
    f["outfit"] = {}
    f["style"], f["beard"], f["brow_style"] = pelo, barba, cejas
    f["hair_colors"] = dict(root=root)
    f["beard_colors"] = dict(root=hum_faces.srgb(COLORES[color_barba or color]))
    f["brow_colors"] = dict(root=tuple(c * 0.8 for c in root))
    f["look"] = "natural"
    return f


# ---------------------------------------------------------------- máscara de barba corregida
import hum_hair
ss = hum_hair.ss


def _beard_mask(self, P, cheeks=0.5, chin_only=False, no_mustache=False, mustache_only=False,
                sideburns=False, jaw_band=0.0, sideburns_only=False, **_):
    F = self.F
    x, y, z = P[..., 0], P[..., 1], P[..., 2]
    ax = np.abs(x)
    yf = self.ear_y_front
    if mustache_only:
        return ss(F.mouth[2] + 0.004, F.mouth[2] + 0.008, z) \
            * ss(F.nose_tip[2] - 0.004, F.nose_tip[2] - 0.010, z) \
            * ss(F.mouth_w * 0.8, F.mouth_w * 0.6, ax) * ss(F.mouth[1] + 0.03, F.mouth[1] + 0.012, y)
    if sideburns_only:      # patillas: una tira ancha delante de la oreja, de la sien al ángulo de la mandíbula
        z_top, z_bot = self.eye_z + 0.006, self.eye_z - 0.060
        dz = np.clip(z_top - z, 0, 0.07)
        return ss(0.036, 0.048, ax) * ss(yf + 0.004, yf - 0.008, y) * ss(yf - 0.042 + 0.30 * dz, yf - 0.028 + 0.30 * dz, y) \
            * ss(z_bot - 0.004, z_bot + 0.006, z) * ss(z_top + 0.004, z_top - 0.004, z)
    # bordes irregulares (no una línea recta de pintura): ruido barato y suave sobre z e y
    nz = 0.0020 * (np.sin(95 * x + 65 * y + 45 * z) + np.sin(120 * y - 85 * z + 30 * x) + 0.4 * np.sin(240 * z + 140 * x))
    z = z + nz
    y = y + 0.6 * nz
    cheek_line = F.eye['l'][0][2] - 0.045 + 0.014 * cheeks - 0.22 * (ax - 0.03)
    rise = np.zeros_like(z)
    if sideburns:
        rise = ss(yf - 0.05, yf - 0.004, y) ** 1.2 * ss(0.035, 0.05, ax)
        cheek_line = cheek_line + (self.eye_z + 0.006 - cheek_line) * rise
    m = ss(cheek_line + 0.003, cheek_line - 0.006, z)
    if jaw_band:
        t = np.clip((yf - y) / (yf - F.chin[1]), 0, 1)
        z0 = float(self.ear_co[:, 2].min()) - 0.012
        jaw_z = z0 + (F.chin[2] - 0.022 - z0) * t
        band = ss(jaw_z + jaw_band + 0.004, jaw_z + jaw_band - 0.004, z)
        m *= np.maximum(band, ss(0.3, 0.8, rise))
    # borde de atrás: frente a la oreja arriba; bajo la oreja la barba sigue por la mandíbula hacia el cuello
    ear_bot = float(self.ear_co[:, 2].min())
    ext = 0.030 * ss(ear_bot - 0.002, ear_bot - 0.030, z)
    m *= ss(yf + 0.004 + ext, yf - 0.008 + ext, y)
    m *= ss(F.chin[2] - 0.036, F.chin[2] - 0.022, z) * ss(F.mouth[1] + 0.085 + ext, F.mouth[1] + 0.06 + ext, y)
    m *= ss(0.0020, 0.0045, self.lip_dist(P))                       # casi pegada al labio (antes quedaba un anillo de piel)
    m *= 1 - ss(F.nose_tip[2] - 0.013, F.nose_tip[2] - 0.008, z) * ss(0.028, 0.018, ax)
    if chin_only:
        m *= ss(0.036, 0.026, ax) * ss(F.chin[1] + 0.03, F.chin[1] + 0.015, y)
    if no_mustache:
        m *= 1 - ss(F.mouth[2] + 0.002, F.mouth[2] + 0.007, z) * ss(0.05, 0.035, ax)
    return m


hum_hair.HeadFrame.beard_mask = _beard_mask
hum_styles.BEARD.update({
    "Perilla": dict(cap=0.003, spacing=0.010, length=(0.012, 0.018), chin_extra=0.016, chin_r=0.020, converge=2.0,
                    lift=0.0, width=0.015, thick=0.005, gravity=0.8, chin_only=True, no_mustache=True, hug=0.003),
    "Patillas": dict(cap=0.0035, sideburns_only=True),
})


hum_styles.BEARD["Short"] = dict(cap=0.0035, cheeks=0.5, spacing=0.0075, length=(0.007, 0.013), lift=0.0, width=0.013,
                                 thick=0.0045, gravity=0.5, hug=0.002, chin_extra=0.012, chin_r=0.03, converge=1.0)
hum_styles.BEARD["ShortSideburns"] = dict(hum_styles.BEARD["Short"], sideburns=True)
hum_styles.BEARD["BarbaCorta"] = dict(cap=0.0045, spacing=0.0085, length=(0.010, 0.016), chin_extra=0.028, chin_r=0.03,
                                      converge=1.2, lift=0.0, width=0.015, thick=0.005, gravity=0.6, cheeks=0.6,
                                      hug=0.002, sideburns=True)
hum_styles.BEARD["Perilla"] = dict(hum_styles.BEARD["Perilla"], no_mustache=True)
hum_styles.BEARD.pop("Candado", None)
hum_styles.BEARD.pop("Goatee", None)

COMBOS = {"Candado": ("Perilla", "Manubrio")}      # una barba con bigote aparte: dos piezas


def aplicar(head, face):
    """apply_face + las piezas de barba extra de un combo (apply_face solo conoce una barba)."""
    import bpy, hum_material
    nombre = face.get("beard")
    extra = []
    if nombre in COMBOS:
        a, *extra = COMBOS[nombre]
        face = dict(face, beard=a)
    hum_faces.apply_face(head, face)
    for n in extra:
        ob = bpy.data.objects["Beard_" + n]
        ob.hide_set(False); ob.hide_render = False
        hum_faces._set_keys(ob, face["keys"])
        hum_material.set_hair_props(ob, **face["beard_colors"])


for _n in ("Short", "ShortSideburns", "BarbaCorta", "Full", "Perilla"):
    hum_styles.BEARD[_n] = dict(hum_styles.BEARD[_n], no_mustache=True)
hum_styles.BEARD["Patillas"] = dict(hum_styles.BEARD["Short"], sideburns=False, sideburns_only=True, no_mustache=False,
                                    chin_extra=0.0, spacing=0.0065, length=(0.008, 0.014), width=0.012)
COMBOS = {"Candado": "Perilla+Manubrio"}


def aplicar(head, face):
    """apply_face + las piezas extra de una barba compuesta 'A+B' (apply_face solo conoce una barba)."""
    import bpy, hum_material
    nombre = COMBOS.get(face.get("beard"), face.get("beard"))
    partes = nombre.split("+") if nombre else []
    face = dict(face, beard=partes[0] if partes else None)
    hum_faces.apply_face(head, face)
    for n in partes[1:]:
        ob = bpy.data.objects["Beard_" + n]
        ob.hide_set(False); ob.hide_render = False
        hum_faces._set_keys(ob, face["keys"])
        hum_material.set_hair_props(ob, **face["beard_colors"])


# bigotes que no cuelgan sobre el labio
hum_styles.BEARD["Manubrio"] = dict(hum_styles.BEARD["Manubrio"], m_down=-0.10, length=(0.030, 0.042))
hum_styles.BEARD["Mustache"] = dict(hum_styles.BEARD["Mustache"], m_down=-0.18, length=(0.022, 0.030))


for _n, _v in (("Peinado", 0.75), ("Corto", 0.75), ("Entradas", 0.75), ("Gaucho", 0.55)):
    hum_styles.HAIR[_n] = dict(hum_styles.HAIR[_n], trim_low=_v)


# la patilla del pelo termina a mitad de oreja (antes bajaba hasta el lóbulo y quedaba una punta colgando)
_hair_mask_orig = hum_hair.HeadFrame.hair_mask


def _hair_mask(self, P, recede=0.0, soft=0.004):
    base = _hair_mask_orig(self, P, recede, soft)
    yf = self.ear_y_front
    ear_mid = float(self.ear_co[:, 2].mean())
    x, y, z = P[..., 0], P[..., 1], P[..., 2]
    cut = ss(yf + 0.014, yf - 0.002, y) * ss(ear_mid + 0.004, ear_mid - 0.018, z) * ss(0.040, 0.055, np.abs(x))
    return base * (1.0 - cut)


hum_hair.HeadFrame.hair_mask = _hair_mask

for _n in ("Peinado", "Entradas", "Gaucho"):
    hum_styles.HAIR[_n] = dict(hum_styles.HAIR[_n], trim_side=0.75)


FEMENINO = dict(EyeSize_Pos=0.22, BrowRidge_Neg=0.7, BrowHeight_Pos=0.25, LipUpper_Pos=0.45, LipLower_Pos=0.45,
                CheekBones_Pos=0.40, ChinWidth_Neg=0.65, JawWide_Neg=0.65, NoseWidth_Neg=0.35, NoseLength_Neg=0.20,
                NeckWidth_Neg=0.45, FaceOval_Pos=0.50, EyeOpen_Pos=0.15, FaceFat_Neg=0.25, ForeheadHeight_Neg=0.25)
_cara_orig = cara_epoca


def cara_epoca(*a, femenino=0.9, **kw):
    f = _cara_orig(*a, **kw)
    w = f["keys"]
    w.pop("EarPointed_Pos", None)                             # orejas de elfo: no
    if w.get("HeadWidth_Pos", 0.0) > 0.18:
        w["HeadWidth_Pos"] = 0.18                             # cabezas anchas dan caras redondas e infantiles
    if kw.get("sexo", "m") == "f":
        w["HeadWidth_Neg"] = max(w.get("HeadWidth_Neg", 0.0), 0.15)
        w.pop("HeadWidth_Pos", None)
        w["EyeSpacing_Pos"] = min(w.get("EyeSpacing_Pos", 0.0), 0.1)
        w.pop("Masculine", None)
        w["Feminine"] = 1.0
        for k, v in FEMENINO.items():
            neg = k.endswith("_Neg")
            opp = k[:-4] + ("_Pos" if neg else "_Neg")
            w.pop(opp, None)
            w[k] = max(w.get(k, 0.0), v * femenino)
        for k, (a_, b_) in hum_faces.CORRECTIVES.items():       # recalcular correctivos con el nuevo sexo
            if a_ == "Feminine":
                w[k] = w.get(a_, 0.0) * w.get(b_, 0.0)
            elif a_ == "Masculine" and b_.startswith("Anc"):
                w[k] = -w.get(b_, 0.0)
            else:
                w[k] = w.get(a_, 0.0) * w.get(b_, 0.0)
        w["Thin"] = max(w.get("Thin", 0.0), 0.3)
        w.pop("Heavy", None)
        f["props"]["brows"] = 0.2
        tn = f["props"]["tone"]
        f["props"]["lip"] = (min(1.0, tn[0] * 0.80), tn[1] * 0.36, tn[2] * 0.42)      # labios más rosados
        f["props"]["blush"] = min(1.0, f["props"].get("blush", 0.5) * 1.3 + 0.15)
        f["props"]["lash"] = (0.006, 0.005, 0.005)                                       # pestañas negras
    else:
        f["props"]["lash"] = (0.10, 0.075, 0.06)                                         # hombres: pestañas apenas marcadas
    return f
