"""Ropa civil masculina de 1867, con el mismo método que el uniforme: volúmenes sueltos (tubos con pliegues) medidos sobre el cuerpo.
Estilos: "peon" (camisa, bombacha o chiripá, faja, pañuelo, sombrero de ala, poncho opcional), "levita" (urbano: levita larga, corbata, galera),
"sotana" (cura: sotana negra hasta el piso, cuello romano).
Coordenadas locales del cuerpo base (Z arriba, frente -Y). Los nombres de las piezas definen a qué grupo y hueso van en exportar_unity.py."""
import bpy, bmesh, math
from mathutils import Vector, Matrix
from lib import *
import ropa
from uniforme2 import _ropa_tubo, _arbol


def vestir_civil(cuerpo, loc, centro_cab, estilo="peon", poncho=False, colores=None, sombrero=True, botas_altas=False):
    """colores: dict opcional con 'camisa', 'pantalon', 'poncho', 'faja', 'sombrero' (rgb 0-1 lineal del shader)."""
    c = {"camisa": (0.30, 0.26, 0.20), "pantalon": (0.10, 0.085, 0.07), "poncho": (0.30, 0.06, 0.04), "faja": (0.32, 0.04, 0.03), "sombrero": (0.045, 0.040, 0.035),
         "levita": (0.035, 0.035, 0.040), "chaleco": (0.09, 0.075, 0.06), "sotana": (0.014, 0.014, 0.017)}
    if colores:
        c.update(colores)
    previos = set(bpy.data.objects)
    vs = [v.co.copy() for v in cuerpo.data.vertices]

    def medir(z, lado, xmin, xmax, banda=0.022, margen=0.016):
        sel = [p for p in vs if abs(p.z - z) < banda and xmin <= lado * p.x <= xmax] if lado else [p for p in vs if abs(p.z - z) < banda and xmin <= abs(p.x) <= xmax]
        if not sel:
            return None
        x0 = min(p.x for p in sel); x1 = max(p.x for p in sel); y0 = min(p.y for p in sel); y1 = max(p.y for p in sel)
        return ((x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2 + margen, (y1 - y0) / 2 + margen)

    cuero_m = ropa.cuero("cuero_marron", color=(0.20, 0.100, 0.045), rugosidad=0.5)
    zapato_m = ropa.cuero("zapatos", color=(0.020, 0.017, 0.015), rugosidad=0.5)
    suela_m = ropa.cuero("suela", color=(0.012, 0.010, 0.009), rugosidad=0.7)
    blanco = ropa.tela("blanco", (0.50, 0.47, 0.40), rugosidad=0.9, mugre=0.35)
    t_camisa = ropa.tela("camisa", c["camisa"], rugosidad=0.9, mugre=0.45, escala_trama=360)
    t_pant = ropa.tela("pantalon_civil", c["pantalon"], rugosidad=0.92, mugre=0.55, desgaste_abajo=0.5, z_base=0.05, z_alto=0.75)
    t_faja = ropa.tela("faja", c["faja"], rugosidad=0.9, mugre=0.3)
    t_somb = ropa.tela("sombrero", c["sombrero"], rugosidad=0.95, mugre=0.5, escala_trama=200)

    # ---------- piernas ----------
    def anillos_pierna(s, suelto_muslo, bota_alta):
        zs = [0.99, 0.90, 0.78, 0.66, 0.54, 0.46, 0.36, 0.26, 0.17, 0.105] if estilo != "levita" else [0.70, 0.62, 0.54, 0.46, 0.36, 0.26, 0.17, 0.105]      # la levita tapa la cadera
        if botas_altas: zs = [0.99, 0.90, 0.78, 0.66, 0.54, 0.46, 0.405]
        out = []
        tobillo = medir(0.30, s, 0.0, 0.215, margen=0.015)
        for z in zs:
            m = medir(z, s, 0.0, 0.215, margen=0.018 if z > 0.45 else 0.015)
            if z < 0.30 and tobillo is not None:
                m = (tobillo[0], tobillo[1], tobillo[2] * 1.02, tobillo[3] * 1.02)
            if m is None: continue
            if botas_altas and z < 0.43:
                m = (m[0], m[1], m[2] * 0.96, m[3] * 0.96)     # el pantalón se mete en la caña
            cx, cy, rx, ry = m
            amp = 0.035 + 0.12 * math.exp(-((z - 0.46) / 0.07) ** 2) * (0.5 if suelto_muslo > 1 else 1) + 0.05 * math.exp(-((z - 0.80) / 0.08) ** 2)
            suelto = 1.0 + (0.06 if z < 0.30 else 0.0)
            if suelto_muslo > 1.0 and z > 0.30:
                suelto *= suelto_muslo * (0.82 + 0.18 * min(1.0, (z - 0.30) / 0.30))       # bombacha: ancha en el muslo y la pantorrilla, fruncida abajo
            out.append(((cx, cy, z), rx * suelto, ry * suelto, 0.0, (amp, 6, z * 26.0 + s * 1.3)))
        return out

    if estilo not in ("sotana", "vestido", "senora"):
        bomb = 1.28 if estilo in ("peon", "paisano") else 1.0
        for s in (-1, 1):
            _ropa_tubo("pierna", anillos_pierna(s, bomb, False), t_pant, lados=44, grosor=0.006)
        cad = []
        for z in ((0.74, 0.80, 0.86, 0.92, 0.98, 1.03) if estilo in ("peon", "emigrante", "paisano") else ()):
            m = medir(z, 0, 0.0, 0.215 if z < 0.86 else 0.170, margen=0.020)
            if m: cad.append(((m[0], m[1], z), m[2], m[3], 0.0, (0.03, 5, z * 20.0)))
        if cad:
            _ropa_tubo("cadera", cad, t_pant, lados=36, grosor=0.006)

    # ---------- zapatos (en la sotana, solo se ven las puntas) ----------
    for s_ in (-1, 1):
        sel = [p for p in vs if p.z < 0.11 and s_ * p.x > 0.0]
        if not sel: continue
        x0 = min(p.x for p in sel); x1 = max(p.x for p in sel); y0 = min(p.y for p in sel); y1 = max(p.y for p in sel)
        cx = (x0 + x1) / 2; ancho = (x1 - x0) / 2 + 0.010
        ta = medir(0.30, s_, 0.0, 0.215, margen=0.0)
        cxa, yt = (ta[0], ta[1]) if ta else (cx, y1 - 0.052)
        if botas_altas:
            _ropa_tubo("cana", [((cxa, yt, 0.020), 0.052, 0.058), ((cxa, yt, 0.075), 0.049, 0.054), ((cxa, yt, 0.140), 0.051, 0.056), ((cxa, yt, 0.230), 0.056, 0.062), ((cxa, yt, 0.320), 0.062, 0.068), ((cxa, yt, 0.395), 0.066, 0.072), ((cxa, yt, 0.425), 0.070, 0.076)], zapato_m, lados=26, grosor=0.007)
        else:
            _ropa_tubo("cana", [((cxa, yt, 0.020), 0.052, 0.058), ((cxa, yt, 0.075), 0.049, 0.054), ((cxa, yt, 0.140), 0.051, 0.056)], zapato_m, lados=22, grosor=0.006)
        esfera("empeine", (cx, (y0 + yt) / 2 - 0.004, 0.036), (ancho, (yt - y0) / 2 + 0.030, 0.037), zapato_m, seg=26, anillos=14, subdiv=1)
        esfera("puntera", (cx, y0 + 0.022, 0.027), (ancho * 0.94, 0.036, 0.028), zapato_m, seg=20, anillos=10, subdiv=1)
        esfera("suela", (cx, (y0 + y1) / 2 - 0.004, 0.009), (ancho + 0.004, (y1 - y0) / 2 + 0.022, 0.012), suela_m, seg=26, anillos=10, subdiv=1)
        esfera("tacon", (cx, y1 - 0.032, 0.011), (ancho * 0.82, 0.036, 0.016), suela_m, seg=16, anillos=8, subdiv=1)

    # ---------- torso ----------
    ang = lambda z, f: (0.045, 6, z * 17.0 + f)
    if estilo in ("peon", "emigrante", "paisano"):
        perfil = ((0.98, 0.150, 0.108, 0.0, 0.015, 7), (1.08, 0.148, 0.106, -0.002, 0.045, 6),
                  (1.17, 0.152, 0.106, -0.003, 0.040, 5), (1.26, 0.158, 0.106, -0.003, 0.035, 5), (1.33, 0.160, 0.102, -0.002, 0.030, 5))
        tela_torso = t_camisa; nombre_torso = "saco"
    elif estilo == "levita":
        perfil = ((0.62, 0.232, 0.168, 0.0, 0.050, 7), (0.70, 0.214, 0.154, 0.0, 0.045, 7), (0.80, 0.196, 0.142, 0.0, 0.040, 7), (0.92, 0.160, 0.118, 0.0, 0.040, 7),
                  (1.00, 0.132, 0.100, 0.0, 0.050, 8), (1.08, 0.132, 0.098, -0.002, 0.040, 6), (1.17, 0.146, 0.102, -0.003, 0.030, 5), (1.26, 0.156, 0.104, -0.003, 0.025, 5),
                  (1.33, 0.162, 0.100, -0.002, 0.022, 5))
        tela_torso = ropa.tela("levita", c["levita"], rugosidad=0.9, mugre=0.35, fuerza_trama=0.5); nombre_torso = "saco"
    elif estilo in ("vestido", "senora"):
        # vestido de mujer: corpiño ajustado y pollera larga hasta el piso (paisana: recta y holgada; señora: campana de miriñaque)
        if estilo == "senora":
            falda = ((0.10, 0.66, 0.62, 0.0, 0.020, 9), (0.30, 0.64, 0.60, 0.0, 0.020, 9), (0.55, 0.52, 0.48, 0.0, 0.020, 9), (0.80, 0.34, 0.30, 0.0, 0.020, 8), (0.98, 0.17, 0.14, 0.0, 0.015, 7))
        else:
            falda = ((0.10, 0.34, 0.31, 0.0, 0.055, 9), (0.30, 0.32, 0.29, 0.0, 0.055, 9), (0.55, 0.28, 0.25, 0.0, 0.050, 8), (0.80, 0.23, 0.20, 0.0, 0.040, 7), (0.98, 0.17, 0.14, 0.0, 0.025, 6))
        perfil = falda + ((1.08, 0.150, 0.112, -0.002, 0.020, 6), (1.17, 0.152, 0.112, -0.003, 0.018, 5), (1.26, 0.158, 0.108, -0.003, 0.015, 5), (1.33, 0.160, 0.102, -0.002, 0.012, 5))
        tela_torso = ropa.tela("vestido", c["sotana"], rugosidad=0.9, mugre=0.35, fuerza_trama=0.5); nombre_torso = "sotana"
    else:   # sotana: cae recta y ancha hasta el piso
        perfil = ((0.10, 0.285, 0.230, 0.0, 0.080, 9), (0.30, 0.262, 0.212, 0.0, 0.085, 9), (0.55, 0.238, 0.190, 0.0, 0.085, 9), (0.80, 0.210, 0.165, 0.0, 0.070, 8),
                  (1.00, 0.170, 0.130, 0.0, 0.055, 7), (1.15, 0.150, 0.112, 0.0, 0.040, 6), (1.26, 0.156, 0.106, -0.003, 0.030, 5), (1.33, 0.162, 0.100, -0.002, 0.022, 5))
        tela_torso = ropa.tela("sotana", c["sotana"], rugosidad=0.92, mugre=0.35, fuerza_trama=0.5); nombre_torso = "sotana"
    torso = []
    for z, rx, ry, cy, extra, nl in perfil:
        zz = min(z, 1.33)
        m = medir(zz, 0, 0.0, 0.185 if zz < 1.28 else 0.215, margen=0.010) if z > 0.75 else None
        if m is not None:
            rx = max(rx, m[2]); ry = max(ry, m[3])
        cy_c = m[1] if m is not None else cy
        if estilo in ("vestido", "senora") and 1.02 < z < 1.30:
            ry *= 1.24; cy_c -= 0.12 * ry       # el busto sobresale de la elipse medida: se agranda hacia el frente
        torso.append(((0.0, cy_c, z), rx, ry, 0.0, (extra, nl, z * 17.0 + z * 3.0)))
    if estilo in ("vestido", "senora"):     # hombros que bajan en pendiente y escote que se cierra sobre el cuello fino de la mujer
        torso += [((0, 0.001, 1.360), 0.170, 0.100, 0.0), ((0, 0.002, 1.395), 0.126, 0.084, 0.0), ((0, 0.003, 1.425), 0.082, 0.068, 0.0), ((0, 0.003, 1.448), 0.060, 0.056, 0.0), ((0, 0.003, 1.468), 0.054, 0.052, 0.0)]
    else:
        torso += [((0, 0.001, 1.360), 0.176, 0.102, 0.0), ((0, 0.002, 1.398), 0.138, 0.088, 0.0), ((0, 0.003, 1.432), 0.098, 0.075, 0.0), ((0, 0.003, 1.458), 0.067, 0.065, 0.0)]
    saco = _ropa_tubo(nombre_torso, torso, tela_torso, lados=72, grosor=0.007, subdiv=1)
    arbol = _arbol(saco)

    # mangas (en la sotana, anchas; en la camisa, arremangadas apenas bajo el codo no: largas y sueltas)
    ancho_manga = 1.35 if estilo == "sotana" else 1.0
    def anillos_manga(s):
        out = []
        for t in (0.0, 0.10, 0.22, 0.36, 0.50, 0.64, 0.78, 0.90, 1.0):
            z = 1.372 - 0.470 * t
            x_c = 0.150 + 0.197 * t
            m = medir(z, s, max(0.10, x_c - 0.075), x_c + 0.075, margen=0.013) if t > 0.05 else None
            if m is None:
                out.append(((s * x_c, -0.004, z), 0.070, 0.066, 0.0, (0.04, 5, t * 9.0 + s)))
            else:
                cx, cy, rx, ry = m
                amp = 0.035 + 0.11 * math.exp(-((t - 0.52) / 0.10) ** 2) + 0.075 * math.exp(-((t - 0.96) / 0.08) ** 2)
                k = ancho_manga * (1.0 + 0.25 * t if estilo == "sotana" else 1.0)
                out.append(((cx, cy, z), rx * k, ry * k, 0.0, (amp, 5, t * 11.0 + s * 1.7)))
        out = list(reversed(out))
        out.append(((s * 0.146, -0.003, 1.404), 0.062, 0.058))
        out.append(((s * 0.128, -0.003, 1.426), 0.034, 0.032))
        return out
    for s in (-1, 1):
        _ropa_tubo("manga", anillos_manga(s), tela_torso, lados=36, grosor=0.0055, cerrar_arriba=True)

    # ---------- detalles por estilo ----------
    if estilo == "emigrante":
        # chaleco de paño sobre la camisa: cerrado al frente, con botones, sin mangas; el cuello de la camisa asoma
        t_chal = ropa.tela("chaleco", c["chaleco"], rugosidad=0.9, mugre=0.22, escala_trama=300)
        anillos_ch = []
        for z, rx, ry in ((0.95, 0.158, 0.114), (1.02, 0.150, 0.108), (1.10, 0.150, 0.106), (1.18, 0.154, 0.108), (1.26, 0.160, 0.108), (1.33, 0.164, 0.104)):
            m = medir(z, 0, 0.0, 0.185, margen=0.022)
            if m is not None: rx = max(rx, m[2] + 0.012); ry = max(ry, m[3] + 0.012)
            anillos_ch.append(((0.0, m[1] if m else 0.0, z), rx, ry, 0.0, (0.02, 5, z * 11.0)))
        _ropa_tubo("chaleco", anillos_ch, t_chal, lados=64, grosor=0.007, subdiv=1, cerrar_abajo=True)
        for k in range(5):
            hit = arbol.ray_cast(Vector((0.0, -0.7, 1.28 - k * 0.07)), Vector((0, 1, 0)))
            if hit[0] is not None:
                esfera("boton", hit[0] + hit[1] * 0.012, (0.0075, 0.004, 0.0075), ropa.cuero("boton_cuero", color=(0.03, 0.02, 0.015)), seg=12, anillos=6)
        _ropa_tubo("cuello_camisa", [((0, 0.002, 1.440), 0.066, 0.064), ((0, 0.002, 1.482), 0.062, 0.060)], blanco, lados=24, grosor=0.005)
        _ropa_tubo("panuelo", [((0, 0.002, 1.440), 0.070, 0.068), ((0, 0.002, 1.470), 0.066, 0.064)], t_faja, lados=24, grosor=0.006)
    if estilo == "paisano":
        # cinto ancho de cuero (tirador) con una gran hebilla de plata, pañuelo oscuro anudado al cuello, camisa de cuello abierto
        zf = 0.95
        ring = min(torso, key=lambda r: abs(r[0][2] - zf))
        _ropa_tubo("faja", [((ring[0][0], ring[0][1], zf - 0.050), ring[1] + 0.040, ring[2] + 0.040), ((ring[0][0], ring[0][1], zf + 0.050), ring[1] + 0.040, ring[2] + 0.040)], cuero_m, lados=48, grosor=0.012)
        esfera("hebilla", (ring[0][0], ring[0][1] - ring[2] - 0.050, zf), (0.050, 0.008, 0.040), ropa.metal_dorado("plata"), seg=18, anillos=10)
        _ropa_tubo("panuelo", [((0, 0.002, 1.440), 0.070, 0.068), ((0, 0.002, 1.486), 0.064, 0.062)], t_faja, lados=24, grosor=0.006)
        esfera("panuelo_nudo", (0, -0.064, 1.452), (0.024, 0.016, 0.022), t_faja, seg=12, anillos=8)
        esfera("panuelo_punta", (0.012, -0.070, 1.420), (0.016, 0.010, 0.034), t_faja, seg=10, anillos=6)
        _ropa_tubo("cuello_camisa", [((0, 0.002, 1.455), 0.066, 0.064), ((0, 0.002, 1.488), 0.062, 0.060)], t_camisa, lados=24, grosor=0.005)
    if estilo == "peon":
        # faja ancha en la cintura
        zf = 0.95
        ring = min(torso, key=lambda r: abs(r[0][2] - zf))
        _ropa_tubo("faja", [((ring[0][0], ring[0][1], zf - 0.065), ring[1] + 0.045, ring[2] + 0.045), ((ring[0][0], ring[0][1], zf), ring[1] + 0.052, ring[2] + 0.052, 0.0, (0.03, 6, 2.0)), ((ring[0][0], ring[0][1], zf + 0.065), ring[1] + 0.045, ring[2] + 0.045)], t_faja, lados=48, grosor=0.012)
        # pañuelo al cuello, con nudo
        _ropa_tubo("panuelo", [((0, 0.002, 1.440), 0.068, 0.066), ((0, 0.002, 1.482), 0.064, 0.062)], t_faja, lados=24, grosor=0.006)
        esfera("panuelo_nudo", (0, -0.062, 1.455), (0.022, 0.015, 0.020), t_faja, seg=12, anillos=8)
        # camisa abierta al cuello
        _ropa_tubo("cuello_camisa", [((0, 0.002, 1.455), 0.066, 0.064), ((0, 0.002, 1.486), 0.063, 0.061)], t_camisa, lados=24, grosor=0.005)
    elif estilo == "levita":
        for k in range(5):      # botones al pecho
            z = 1.34 - k * 0.07
            hit = arbol.ray_cast(Vector((0.0, -0.7, z)), Vector((0, 1, 0)))
            if hit[0] is not None:
                esfera("boton", hit[0] + hit[1] * 0.004, (0.0085, 0.0045, 0.0085), ropa.metal_dorado(), seg=14, anillos=8)
        _ropa_tubo("cuello_blanco", [((0, 0.002, 1.450), 0.066, 0.064), ((0, 0.002, 1.482), 0.062, 0.060), ((0, 0.003, 1.502), 0.060, 0.058)], blanco, lados=24, grosor=0.005)
        esfera("corbata", (0, -0.066, 1.452), (0.026, 0.016, 0.024), t_faja, seg=14, anillos=8)
        esfera("corbata", (0, -0.070, 1.420), (0.016, 0.012, 0.034), t_faja, seg=14, anillos=8)
    elif estilo in ("vestido", "senora"):
        _ropa_tubo("cuello_sotana", [((0, 0.002, 1.440), 0.058, 0.056), ((0, 0.002, 1.462), 0.054, 0.052)], tela_torso, lados=24, grosor=0.004)
        t_pano = ropa.tela("panuelo_m", c["faja"], rugosidad=0.9, mugre=0.3)
        # pañuelo cruzado sobre los hombros (fichú): cubre la unión entre el cuello de la cabeza y el vestido
        _ropa_tubo("panuelo", [((0, 0.002, 1.392), 0.150, 0.108), ((0, 0.002, 1.424), 0.104, 0.086), ((0, 0.002, 1.452), 0.070, 0.066), ((0, 0.002, 1.478), 0.060, 0.058)], t_pano, lados=40, grosor=0.006)
    else:       # sotana
        _ropa_tubo("cuello_sotana", [((0, 0.002, 1.455), 0.062, 0.060), ((0, 0.002, 1.490), 0.058, 0.056)], tela_torso, lados=24, grosor=0.005)
        _ropa_tubo("cuello_romano", [((0, 0.002, 1.482), 0.0595, 0.0575), ((0, 0.002, 1.496), 0.0590, 0.0570)], blanco, lados=24, grosor=0.004)
        zf = 0.98
        ring = min(torso, key=lambda r: abs(r[0][2] - zf))
        _ropa_tubo("faja", [((ring[0][0], ring[0][1], zf - 0.04), ring[1] + 0.012, ring[2] + 0.012), ((ring[0][0], ring[0][1], zf + 0.04), ring[1] + 0.012, ring[2] + 0.012)],
                   ropa.tela("faja_negra", (0.01, 0.01, 0.012), rugosidad=0.9), lados=40, grosor=0.008)
        for k in range(10):     # botones de la sotana
            z = 1.36 - k * 0.12
            hit = arbol.ray_cast(Vector((0.0, -0.8, z)), Vector((0, 1, 0)))
            if hit[0] is not None:
                esfera("boton_sotana", hit[0] + hit[1] * 0.004, (0.0070, 0.0040, 0.0070), ropa.cuero("boton_s", color=(0.01, 0.01, 0.012)), seg=10, anillos=6)

    # ---------- poncho ----------
    if poncho:
        t_pon = ropa.tela("poncho", c["poncho"], rugosidad=0.95, mugre=0.5, escala_trama=260)
        # poncho corto: del cuello a media cadera, con caída suave (antes llegaba a las rodillas y parecía una carpa)
        anillos = [((0, 0.0, 0.80), 0.335, 0.250, 0.0, (0.06, 9, 0.7)), ((0, 0.0, 0.90), 0.322, 0.240, 0.0, (0.05, 9, 1.3)), ((0, 0.0, 1.00), 0.305, 0.230, 0.0, (0.05, 8, 2.1)), ((0, 0.0, 1.12), 0.290, 0.220, 0.0, (0.04, 7, 3.4)),
                   ((0, 0.0, 1.24), 0.262, 0.200, 0.0, (0.03, 6, 4.2)), ((0, 0.0, 1.33), 0.225, 0.172, 0.0, (0.02, 5, 5.0)), ((0, 0.0, 1.39), 0.180, 0.140, 0.0, (0.015, 4, 1.0)),
                   ((0, 0.0, 1.44), 0.150, 0.118), ((0, 0.0, 1.462), 0.085, 0.075)]
        _ropa_tubo("poncho", anillos, t_pon, lados=64, grosor=0.007, subdiv=1)

    # ---------- sombrero ----------
    z0 = loc.z + 0.040
    cyh = centro_cab.y
    if not sombrero:
        pass
    elif estilo in ("peon", "paisano"):
        _ropa_tubo("sombrero", [((0, cyh, z0), 0.098, 0.108), ((0, cyh, z0 + 0.055), 0.094, 0.104), ((0, cyh, z0 + 0.105), 0.088, 0.098)], t_somb, lados=36, grosor=0.004, cerrar_arriba=True)
        esfera("sombrero_ala", (0, cyh - 0.004, z0 + 0.004), (0.215, 0.225, 0.0055), t_somb, seg=40, anillos=6, subdiv=0, rot=(-0.05, 0, 0))
        _ropa_tubo("sombrero_cinta", [((0, cyh, z0 + 0.008), 0.0995, 0.1095), ((0, cyh, z0 + 0.034), 0.0975, 0.1075)], t_faja, lados=36, grosor=0.0035)
    elif estilo == "levita":
        _ropa_tubo("galera", [((0, cyh, z0), 0.100, 0.110), ((0, cyh, z0 + 0.090), 0.098, 0.108), ((0, cyh, z0 + 0.170), 0.100, 0.110)], t_somb, lados=36, grosor=0.004, cerrar_arriba=True)
        esfera("galera_ala", (0, cyh - 0.004, z0 + 0.004), (0.150, 0.162, 0.0055), t_somb, seg=36, anillos=6, subdiv=0, rot=(0.02, 0, 0))
        _ropa_tubo("galera_cinta", [((0, cyh, z0 + 0.006), 0.1015, 0.1115), ((0, cyh, z0 + 0.032), 0.1005, 0.1105)], ropa.tela("cinta_negra", (0.01, 0.01, 0.012), rugosidad=0.8), lados=36, grosor=0.0035)

    return list(set(bpy.data.objects) - previos)
