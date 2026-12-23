"""Fábrica de personajes: arma y exporta personajes con el mismo esqueleto que el Teniente Obregón (51 huesos), a partir de una descripción.
Así todas las animaciones (esgrima, caballo, hablar...) les sirven sin repasar nada.
Uso: blender -b human-base-meshes/bundle.blend -P fabrica.py -- <preset> [--exportar] [--hornear]
Cada preset describe un hombre; variando la edad, la contextura, el color de piel, el pelo, el bigote y el uniforme salen personajes distintos.
(Mujeres y vestimenta civil: pendientes; la base femenina ya está en el paquete de Human Base Meshes.)"""
import sys, os, math, bpy
sys.path.insert(0, os.path.dirname(__file__))
from lib import *
from mathutils import Vector
import obregon_cara as cara
import piel as piel_mod
import pelo3, bigote as bigote_mod
import ropa

SALIDA = "D:/Claude Code/Rol Buenos Aires/Assets/Modelos/Personajes"

# edad: más años, más arrugas y ojeras. flaco/cansancio: parámetros de la cara. contextura: 1 = el cuerpo flaco de Obregón; más cerca de 1.2 = más robusto.
# tonos de piel (color base): la Argentina de 1867 era de mucho mestizaje: criollos de piel clara, trigueños, mestizos, morenos, afrodescendientes e indígenas
# (valores lineales del shader: Obregón es 0,58 0,38 0,28)
TONOS = {"clara": (0.64, 0.44, 0.33), "trigueña": (0.42, 0.26, 0.17), "mestiza": (0.30, 0.17, 0.105), "morena": (0.18, 0.095, 0.060), "oscura": (0.095, 0.050, 0.033)}

# cara: ancho (1 = normal), mandibula, nariz (largo hacia adelante), nariz_ancho, pomulos y frente (0 = normal)
PRESETS = {
    "SoldadoRaso1": dict(uniforme="soldado", tinte=(1.00, 1.00, 1.00), flaco=0.8, cansancio=0.6, contextura=1.08, tono="mestiza", pelo=(0.03, 0.022, 0.016), bigote=None, copete=0.028,
                         ancho=1.05, mandibula=0.96, nariz=0.9, nariz_ancho=0.95, pomulos=1.2, frente=0.0, escala=1.0),
    "SoldadoRaso2": dict(uniforme="soldado", tinte=(0.92, 0.95, 0.98), flaco=1.6, cansancio=1.3, contextura=1.03, tono="trigueña", pelo=(0.04, 0.03, 0.022), bigote="manubrio", copete=0.020,
                         ancho=0.94, mandibula=0.92, nariz=1.5, nariz_ancho=1.1, pomulos=-0.3, frente=0.5, escala=0.99),
    "SoldadoVeterano": dict(uniforme="soldado", tinte=(0.85, 0.88, 0.92), flaco=2.0, cansancio=2.2, contextura=1.06, tono="morena", pelo=(0.32, 0.31, 0.30), bigote="manubrio", copete=0.012,
                            ancho=1.04, mandibula=1.12, nariz=1.1, nariz_ancho=1.2, pomulos=0.8, frente=-0.3, escala=1.0),
    "Sargento": dict(uniforme="soldado", tinte=(0.90, 0.92, 0.96), flaco=1.7, cansancio=1.5, contextura=1.15, tono="clara", pelo=(0.20, 0.13, 0.08), bigote="manubrio", copete=0.024,
                     ancho=1.08, mandibula=1.18, nariz=1.2, nariz_ancho=1.0, pomulos=0.4, frente=0.8, escala=1.05),
    "SoldadoRaso3": dict(uniforme="soldado", tinte=(0.98, 0.98, 0.96), flaco=1.0, cansancio=0.8, contextura=1.10, tono="oscura", pelo=(0.012, 0.010, 0.009), bigote=None, copete=0.010,
                         ancho=1.06, mandibula=1.04, nariz=0.8, nariz_ancho=1.35, pomulos=0.7, frente=0.2, escala=1.02),
    "SoldadoRaso4": dict(uniforme="soldado", tinte=(0.95, 0.96, 1.0), flaco=1.2, cansancio=1.0, contextura=1.0, tono="mestiza", pelo=(0.02, 0.015, 0.012), bigote="manubrio", copete=0.034,
                         ancho=0.97, mandibula=0.98, nariz=1.0, nariz_ancho=0.9, pomulos=1.6, frente=0.1, escala=0.98),
    # --- civiles ---
    "Peon1": dict(civil="peon", poncho=False, flaco=1.3, cansancio=1.1, contextura=1.06, tono="mestiza", pelo=(0.02, 0.015, 0.012), bigote="manubrio", copete=0.030,
                  ancho=1.02, mandibula=1.0, nariz=1.1, nariz_ancho=1.1, pomulos=1.0, frente=0.0, escala=1.0,
                  colores_ropa=dict(camisa=(0.34, 0.30, 0.24), pantalon=(0.075, 0.07, 0.065), faja=(0.30, 0.04, 0.03), sombrero=(0.10, 0.075, 0.05)),
                  colores_grupos=dict(saco=(0.62, 0.58, 0.50), pantalon=(0.30, 0.28, 0.26), faja=(0.55, 0.12, 0.10), sombrero=(0.28, 0.23, 0.17))),
    "PeonPoncho": dict(civil="peon", poncho=True, sombrero=True, flaco=1.5, cansancio=1.4, contextura=1.02, tono="trigueña", pelo=(0.05, 0.035, 0.025), bigote="manubrio", copete=0.024,
                       ancho=0.96, mandibula=0.95, nariz=1.3, nariz_ancho=1.0, pomulos=0.2, frente=0.3, escala=0.99,
                       colores_ropa=dict(camisa=(0.3, 0.26, 0.2), pantalon=(0.08, 0.07, 0.06), poncho=(0.30, 0.06, 0.04), faja=(0.30, 0.04, 0.03), sombrero=(0.05, 0.04, 0.035)),
                       colores_grupos=dict(saco=(0.50, 0.45, 0.36), pantalon=(0.30, 0.28, 0.26), poncho=(0.62, 0.22, 0.14), faja=(0.55, 0.12, 0.10), sombrero=(0.13, 0.11, 0.09))),
    "Levita1": dict(civil="levita", sombrero=True, flaco=1.6, cansancio=1.2, contextura=1.08, tono="clara", pelo=(0.10, 0.07, 0.05), bigote="manubrio", copete=0.020,
                    ancho=1.0, mandibula=1.05, nariz=1.2, nariz_ancho=1.0, pomulos=0.3, frente=0.6, escala=1.02,
                    colores_ropa=dict(levita=(0.03, 0.03, 0.04), pantalon=(0.10, 0.10, 0.11), sombrero=(0.03, 0.03, 0.035)),
                    colores_grupos=dict(saco=(0.13, 0.13, 0.15), pantalon=(0.35, 0.35, 0.37), sombrero=(0.10, 0.10, 0.11), faja=(0.50, 0.10, 0.10))),
    "Cura": dict(civil="sotana", flaco=1.9, cansancio=1.8, contextura=1.0, tono="clara", pelo=(0.35, 0.33, 0.31), bigote=None, copete=0.010,
                 ancho=0.97, mandibula=0.92, nariz=1.3, nariz_ancho=0.95, pomulos=-0.2, frente=0.8, escala=0.98,
                 colores_ropa=dict(sotana=(0.014, 0.014, 0.017)),
                 colores_grupos=dict(saco=(0.09, 0.09, 0.10), sotana=(0.09, 0.09, 0.10))),
    # --- por grado ---
    "Cabo": dict(uniforme="suboficial", sombrero=True, tinte=(0.95, 0.96, 1.0), flaco=1.4, cansancio=1.2, contextura=1.06, tono="trigueña", pelo=(0.03, 0.022, 0.016), bigote="manubrio", copete=0.022,
                 ancho=1.0, mandibula=1.05, nariz=1.1, nariz_ancho=1.1, pomulos=0.6, frente=0.2, escala=1.0),
    "Capitan": dict(uniforme="oficial", tinte=(1.0, 1.0, 1.05), flaco=1.5, cansancio=1.3, contextura=1.08, tono="clara", pelo=(0.07, 0.05, 0.035), bigote="manubrio", copete=0.024,
                    ancho=1.02, mandibula=1.1, nariz=1.2, nariz_ancho=1.0, pomulos=0.3, frente=0.5, escala=1.03),
    "Coronel": dict(uniforme="jefe", sombrero=True, tinte=(0.80, 0.82, 0.95), flaco=1.9, cansancio=1.6, contextura=1.14, tono="clara", pelo=(0.38, 0.37, 0.36), bigote="manubrio", copete=0.016,
                    ancho=1.04, mandibula=1.12, nariz=1.3, nariz_ancho=1.05, pomulos=0.2, frente=0.9, escala=1.04),
    # --- el protagonista: el Gallego, labrador de la meseta recién llegado (ropa de trabajo de la época, sin sombrero: se lo reconoce desde arriba) ---
    "Gallego": dict(civil="paisano", sombrero=False, botas_altas=True, flaco=1.3, cansancio=1.4, contextura=1.10, tono="clara", pelo=(0.07, 0.045, 0.028), bigote="manubrio", barba_mh="sigmund", copete=0.034,
                    ancho=1.03, mandibula=1.10, nariz=1.2, nariz_ancho=1.0, pomulos=0.5, frente=0.3, escala=1.0,
                    colores_ropa=dict(camisa=(0.50, 0.47, 0.40), pantalon=(0.040, 0.038, 0.035), faja=(0.06, 0.035, 0.025)),
                    colores_grupos=dict(saco=(0.80, 0.77, 0.70), pantalon=(0.20, 0.19, 0.18), faja=(0.24, 0.16, 0.11))),
    # --- con la cara de Humans (Arte/humans): "humans" = parámetros de hum_epoca.cara_epoca ---
    "Gallego2": dict(civil="paisano", sombrero=False, botas_altas=True, contextura=1.10, escala=1.0,
                     humans=dict(seed=3, anc=(0.05, 0.10, 0.85), edad=0.28, pelo="Peinado", barba="BarbaCorta+Mustache", color="castano_oscuro"),
                     colores_ropa=dict(camisa=(0.50, 0.47, 0.40), pantalon=(0.040, 0.038, 0.035), faja=(0.06, 0.035, 0.025)),
                     colores_grupos=dict(saco=(0.80, 0.77, 0.70), pantalon=(0.20, 0.19, 0.18), faja=(0.24, 0.16, 0.11))),
}


# --- caras de Humans (Arte/humans) para todo el elenco: ascendencia (africano, indígena, europeo), tono 0..1 (None = el de la ascendencia), edad (0.12 ~ 25 años, 0.5 ~ 55) ---
_E, _T, _M, _A = (0.05, 0.10, 0.85), (0.05, 0.22, 0.73), (0.04, 0.30, 0.66), (0.75, 0.0, 0.25)
HUMANS = {
    "SoldadoRaso1": dict(seed=11, anc=_M, tono=0.36, edad=0.14, pelo="Corto", barba=None, color="negro"),
    "SoldadoRaso2": dict(seed=12, anc=_T, tono=0.22, edad=0.20, pelo="Peinado", barba="Manubrio", color="castano_oscuro"),
    "SoldadoVeterano": dict(seed=13, anc=(0.25, 0.15, 0.6), tono=0.50, edad=0.47, pelo="Entradas", barba="Manubrio", color="canoso"),
    "Sargento": dict(seed=14, anc=_E, edad=0.32, pelo="Corto", barba="BarbaCorta+Manubrio", color="castano_rojizo"),
    "SoldadoRaso3": dict(seed=15, anc=_A, tono=0.82, edad=0.16, pelo="Corto", barba=None, color="negro"),
    "SoldadoRaso4": dict(seed=16, anc=_M, tono=0.40, edad=0.18, pelo="Peinado", barba="Manubrio", color="negro"),
    "Peon1": dict(seed=17, anc=_M, tono=0.38, edad=0.22, pelo="Gaucho", barba="Manubrio", color="negro"),
    "PeonPoncho": dict(seed=18, anc=_T, tono=0.25, edad=0.30, pelo="Gaucho", barba="Candado", color="castano_oscuro"),
    "Levita1": dict(seed=19, anc=_E, edad=0.36, pelo="Peinado", barba="Patillas+Manubrio", color="castano"),
    "Cura": dict(seed=20, anc=_E, edad=0.50, pelo="Entradas", barba=None, color="canoso"),
    "Cabo": dict(seed=21, anc=_T, tono=0.24, edad=0.26, pelo="Corto", barba="Manubrio", color="negro"),
    "Capitan": dict(seed=22, anc=_E, edad=0.28, pelo="Peinado", barba="BarbaCorta+Manubrio", color="castano"),
    "Coronel": dict(seed=23, anc=_E, edad=0.50, pelo="Entradas", barba="Patillas+Manubrio", color="canoso"),
    "Gallego": dict(seed=3, anc=_E, edad=0.28, pelo="Peinado", barba="BarbaCorta+Mustache", color="castano_oscuro"),
}
for _n, _h in HUMANS.items():
    PRESETS[_n]["humans"] = _h
    PRESETS[_n]["sombrero"] = False          # los sombreros se deciden aparte (pocos, por legibilidad desde arriba)
PRESETS.pop("Gallego2", None)


def _civil(base, nuevo, humans, **cambios):
    p = dict(PRESETS[base]); p.update(cambios); p["humans"] = humans; PRESETS[nuevo] = p


# hombres de las fichas del mundo (Assets/Datos/Personajes)
_civil("PeonPoncho", "Domador", dict(seed=31, anc=_T, tono=0.28, edad=0.52, pelo="Gaucho", barba="Full+Manubrio", color="canoso"))
_civil("Levita1", "Estanciero", dict(seed=32, anc=_E, edad=0.48, pelo="Entradas", barba="BarbaCorta+Mustache", color="canoso"))
_civil("Peon1", "Capataz", dict(seed=33, anc=_M, tono=0.34, edad=0.30, pelo="Peinado", barba="Manubrio", color="negro"),
       ropa_terceros="medieval_hombre", botas_altas=True)      # piloto de ropa de Marvelous (2026-12-22): camisa con cordones, bombacha corta y botas
_civil("Levita1", "Pulpero", dict(seed=34, anc=_E, edad=0.34, pelo="Peinado", barba="Manubrio", color="castano"))
_civil("Peon1", "Carretero", dict(seed=35, anc=_T, tono=0.26, edad=0.36, pelo="Corto", barba="Manubrio", color="castano_oscuro"))
_civil("PeonPoncho", "Baqueano", dict(seed=36, anc=_M, tono=0.42, edad=0.50, pelo="Gaucho", barba="Full", color="canoso"))
_civil("Peon1", "Peon2", dict(seed=37, anc=_M, tono=0.40, edad=0.18, pelo="Gaucho", barba=None, color="negro"))
_civil("Peon1", "Peon3", dict(seed=38, anc=_T, tono=0.30, edad=0.20, pelo="Peinado", barba=None, color="castano_oscuro"))
_civil("Levita1", "Viajero", dict(seed=39, anc=_E, edad=0.44, pelo="Entradas", barba="Patillas+Manubrio", color="canoso"))

# mujeres (cuerpo femenino de la base, cabeza de Humans con sexo="f"). civil: "vestido" (paisana) o "senora" (miriñaque). sin barba ni bigote.
def _mujer(nuevo, humans, civil, **cambios):
    p = dict(PRESETS["Peon1"]); p.update(cambios)
    for k in ("bigote", "barba_mh", "poncho", "sombrero", "botas_altas", "uniforme"): p.pop(k, None)
    p["humans"] = dict(humans, sexo="f", barba=None, cejas=humans.get("cejas", "Thin")); p["sexo"] = "f"; p["civil"] = civil; p["contextura"] = 1.0
    PRESETS[nuevo] = p


_mujer("MujerPrueba", dict(seed=51, anc=_M, tono=0.34, edad=0.22, pelo="RodeteBajo", color="castano_oscuro"), "desnudo")
# señoras (miriñaque) y paisanas (vestido recto con pañuelo); colores de vestido en sRGB
_mujer("Carmen", dict(seed=52, anc=_E, edad=0.24, pelo="RodeteAlto", color="castano_oscuro"), "senora", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.16, 0.26, 0.30), saco=(0.16, 0.26, 0.30), faja=(0.80, 0.76, 0.68)))
_mujer("Mercedes", dict(seed=53, anc=_E, edad=0.46, pelo="RodeteBajo", color="canoso"), "senora", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.30, 0.08, 0.10), saco=(0.30, 0.08, 0.10), faja=(0.12, 0.10, 0.10)))
_mujer("Paisana1", dict(seed=54, anc=_M, tono=0.40, edad=0.20, pelo="Trenza", color="negro"), "vestido", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.50, 0.38, 0.26), saco=(0.60, 0.55, 0.45), faja=(0.55, 0.12, 0.10)))
_mujer("Paisana2", dict(seed=55, anc=_T, tono=0.30, edad=0.30, pelo="ColaTrenza", color="castano_oscuro"), "vestido", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.22, 0.30, 0.42), saco=(0.62, 0.58, 0.50), faja=(0.35, 0.35, 0.38)))
_mujer("Paisana3", dict(seed=56, anc=_M, tono=0.44, edad=0.44, pelo="RodeteBajo", color="canoso"), "vestido", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.20, 0.17, 0.15), saco=(0.45, 0.42, 0.38), faja=(0.10, 0.10, 0.11)))
_mujer("Paisana4", dict(seed=57, anc=_T, tono=0.26, edad=0.24, pelo="Bucles", color="negro"), "vestido", cuello_dz=0.005, cabeza_dy=0.045, colores_grupos=dict(sotana=(0.40, 0.22, 0.18), saco=(0.68, 0.64, 0.56), faja=(0.50, 0.40, 0.12)))


# colores de ropa propios (sRGB) para que los civiles no se parezcan entre sí
def _ropa(nombre, **grupos):
    PRESETS[nombre]["colores_grupos"] = dict(PRESETS[nombre].get("colores_grupos") or {}, **grupos)


_ropa("Estanciero", saco=(0.22, 0.18, 0.13), pantalon=(0.34, 0.31, 0.26), faja=(0.35, 0.10, 0.08))
_ropa("Pulpero", saco=(0.34, 0.22, 0.17), pantalon=(0.26, 0.25, 0.23), faja=(0.20, 0.28, 0.20))
_ropa("Viajero", saco=(0.26, 0.28, 0.31), pantalon=(0.30, 0.30, 0.32), faja=(0.30, 0.10, 0.10))
_ropa("Levita1", saco=(0.10, 0.10, 0.12))
_ropa("Peon2", saco=(0.55, 0.50, 0.42), faja=(0.20, 0.28, 0.45), pantalon=(0.28, 0.26, 0.24))
_ropa("Peon3", saco=(0.64, 0.62, 0.56), faja=(0.25, 0.38, 0.22), pantalon=(0.34, 0.32, 0.28))
_ropa("Carretero", saco=(0.46, 0.40, 0.31), faja=(0.14, 0.10, 0.08), pantalon=(0.24, 0.22, 0.20))
_ropa("Capataz", saco=(0.52, 0.46, 0.40), faja=(0.42, 0.10, 0.08))
_ropa("Domador", saco=(0.50, 0.46, 0.40), poncho=(0.30, 0.30, 0.32), faja=(0.30, 0.18, 0.12))
_ropa("Baqueano", saco=(0.46, 0.42, 0.34), poncho=(0.36, 0.29, 0.18), faja=(0.28, 0.12, 0.08))
_ropa("PeonPoncho", poncho=(0.55, 0.16, 0.12))
HUMANS["Cura"] = dict(seed=20, anc=_E, edad=0.78, pelo="Entradas", barba=None, color="canoso")
PRESETS["Cura"]["humans"] = HUMANS["Cura"]


# calzado de MakeHuman (calzado.py): tipo y color del cuero (sRGB medio)
_NEGRO, _MARRON, _CUERO = (0.07, 0.06, 0.055), (0.20, 0.12, 0.07), (0.15, 0.09, 0.055)
CALZADO = {n: ("bota", _NEGRO) for n in ("SoldadoRaso1", "SoldadoRaso2", "SoldadoRaso3", "SoldadoRaso4", "SoldadoVeterano", "Sargento", "Cabo", "Capitan", "Coronel")}
CALZADO.update({n: ("botin", _MARRON) for n in ("Peon1", "PeonPoncho", "Capataz", "Carretero", "Domador", "Baqueano", "Peon2", "Peon3")})
CALZADO.update({n: ("zapato", _NEGRO) for n in ("Levita1", "Estanciero", "Pulpero", "Viajero", "Cura")})
CALZADO["Gallego"] = ("bota", _CUERO)
CALZADO["Capataz"] = ("bota", _CUERO)      # con la bombacha corta de ropa_terceros: bota alta que tape la canilla


def variar_cabeza(cuerpo, loc, ancho=1.0, mandibula=1.0, nariz=1.0, nariz_ancho=1.0, pomulos=0.0, frente=0.0):
    """Cambia la forma de la cabeza de la base: más ancha o angosta, mandíbula, nariz (hacia adelante y al ancho), pómulos y frente. y negativo = adelante."""
    sig = lambda x: 1.0 if x > 0 else -1.0
    for v in cuerpo.data.vertices:
        q = v.co
        dx, dy, dz = q.x - loc.x, q.y - loc.y, q.z - loc.z
        if dz < -0.24 or dz > 0.17: continue
        w_cab = min(1.0, max(0.0, (dz + 0.20) / 0.12))                        # la cabeza entera; se apaga hacia el cuello
        jaw = math.exp(-((dz + 0.12) / 0.05) ** 2)
        gn = math.exp(-(dx / 0.028) ** 2 - ((dz + 0.035) / 0.030) ** 2) * (1.0 if dy < -0.01 else 0.0)
        gp = math.exp(-((abs(dx) - 0.062) / 0.022) ** 2 - ((dz + 0.02) / 0.03) ** 2) * (1.0 if dy < 0.03 else 0.0)
        gf = math.exp(-(dx / 0.06) ** 2 - ((dz - 0.06) / 0.035) ** 2) * (1.0 if dy < 0.0 else 0.0)
        nx = dx * (1 + (ancho - 1) * w_cab)
        nx *= 1 + (mandibula - 1) * jaw
        nx *= 1 + (nariz_ancho - 1) * gn * 0.6
        nx += sig(dx) * pomulos * 0.0045 * gp
        q.x = loc.x + nx
        q.y += -(nariz - 1.0) * 0.016 * gn - pomulos * 0.0025 * gp - frente * 0.0045 * gf


def construir(nombre, p):
    hum = p.get("humans")        # cara con Humans (cabeza_humans.py): spec de hum_epoca.cara_epoca; reemplaza la cabeza de la base
    if hum and "--sincabeza" not in sys.argv:
        import cabeza_humans
        cabeza_humans.generar(nombre, hum)
    mujer = p.get("sexo", "m") == "f"
    cuerpo, mr, oL, oR = cara.preparar("f" if mujer else "m")
    c = p.get("contextura", 1.0)
    if not mujer:
        ropa.adelgazar(cuerpo, factor_x=0.78 + (c - 1.0) * 1.2, factor_y=0.86 + (c - 1.0) * 0.9)
    info_hum = None
    if hum:
        import cabeza_humans
        mr.levels = 2; mr.render_levels = 2
        dz_cab = p.get("cabeza_dz", 0.025)       # la cabeza de Humans sube un poco para dejar ver el cuello
        info_hum = cabeza_humans.injertar(cuerpo, nombre, oL, oR, z_corte=1.436 + dz_cab, dz=dz_cab, dy=p.get("cabeza_dy", 0.0))
        base = tuple(max(0.0, min(1.0, v)) ** 2.2 for v in info_hum["tono"])
        loc = cuerpo.matrix_world.inverted() @ ((oL.matrix_world.translation + oR.matrix_world.translation) / 2)
        loc.z += dz_cab
        centro_cab = Vector((loc.x, loc.y + 0.085, loc.z + 0.045))
    else:
        cara.envejecer(cuerpo, oL, oR, flaco=p.get("flaco", 1.0), cansancio=p.get("cansancio", 1.0))
        ojo0 = (oL.matrix_world.translation + oR.matrix_world.translation) / 2
        loc0 = cuerpo.matrix_world.inverted() @ ojo0
        variar_cabeza(cuerpo, loc0, p.get("ancho", 1.0), p.get("mandibula", 1.0), p.get("nariz", 1.0), p.get("nariz_ancho", 1.0), p.get("pomulos", 0.0), p.get("frente", 0.0))
        base = TONOS[p["tono"]]
        piel = piel_mod.piel_obregon(loc0, base=base)
        cuerpo.data.materials.clear(); cuerpo.data.materials.append(piel)
        for o in (oL, oR): o.location.y += 0.0035
        bpy.context.view_layer.update()
        cara.iris(oL, oR)
        mr.levels = 2; mr.render_levels = 2
        loc = cuerpo.matrix_world.inverted() @ ((oL.matrix_world.translation + oR.matrix_world.translation) / 2)
        mp = piel_mod.pelo_textura(p["pelo"])
        centro_cab = Vector((loc.x, loc.y + 0.085, loc.z + 0.045))
        pelo3.pelo_masas(cuerpo, mp, centro_cab, grosor=0.0105, copete=p.get("copete", 0.024), seed=p.get("semilla_pelo", 3))
        if p.get("bigote"):
            mb = bigote_mod.material_bigote(tuple(max(0.01, v * 0.7) for v in p["pelo"]))
            if p.get("bigote"):
                bigote_mod.bigote_masa(cuerpo, mb, loc.z)
        if p.get("barba_mh"):
            import barba_ext
            barba_ext.colocar(cuerpo, loc, p["barba_mh"], tuple(max(0.01, v * 1.0) for v in p["pelo"]), f"D:/Claude Code/Rol Buenos Aires/Assets/Resources/Personajes/{nombre}_barba.png",
                              desplazamiento_z=p.get("barba_dz", 0.0), escala=p.get("barba_escala", 1.0))

    mr.levels = 1
    bpy.context.view_layer.update()
    previos = set(bpy.data.objects)
    if p.get("civil") == "desnudo":
        pass                    # solo el cuerpo (pruebas)
    elif p.get("ropa_terceros"):      # prendas de Marvelous calzadas sobre el cuerpo (ropa_terceros.py) en vez de los tubos de civil.py
        import ropa_terceros
        ropa_terceros.vestir(cuerpo, p["ropa_terceros"], nombre)
    elif p.get("civil"):
        import civil
        civil.vestir_civil(cuerpo, loc, centro_cab, estilo=p["civil"], poncho=p.get("poncho", False), colores=p.get("colores_ropa"), sombrero=p.get("sombrero", False), botas_altas=p.get("botas_altas", False))
    else:
        import uniforme2 as uniforme
        uniforme.vestir(cuerpo, loc, centro_cab, variante=p.get("uniforme", "soldado"), tinte=p.get("tinte", (1, 1, 1)), sombrero=p.get("sombrero", False))
    cal = CALZADO.get(nombre)
    if cal:
        import calzado
        calzado.quitar_viejos(previos)
        calzado.colocar(cuerpo, nombre, cal[0], cal[1], alto_cana=(0.40 if p.get("botas_altas") else None),
                        piernas=[o for o in set(bpy.data.objects) - previos if o.name.startswith("pierna")])
    for o in set(bpy.data.objects) - previos:
        o.location += cuerpo.location
        if info_hum and ("panuelo_nudo" in o.name or "panuelo_punta" in o.name) and not p.get("nudo", False):
            o.hide_render = True          # el nudo del pañuelo, del color de la barba, parecía pelo en el cuello
            continue
        if info_hum and any(k in o.name for k in ("cuello", "panuelo", "corbata", "insignia")):
            o.location.z -= (0.012 if "panuelo" in o.name else p.get("cuello_dz", 0.03))      # los cuellos de la ropa se hicieron para la cabeza vieja (mentón más alto)
    bpy.context.view_layer.update()
    if p.get("civil") and (p.get("simular") or "--simular" in sys.argv):      # tela que cae con su peso en vez de tubos (tela_sim.py)
        import tela_sim
        tela_sim.simular_civil(cuerpo, [o for o in set(bpy.data.objects) - previos], p["civil"])
        bpy.context.view_layer.update()

    if "--exportar" in sys.argv:
        import exportar_unity
        # las manos van con color liso: el del tono de piel (Obregón: 0,86 0,70 0,60 sobre una base de 0,58 0,38 0,28)
        manos = tuple(min(1.0, (c ** (1 / 2.2)) * 1.10) for c in base)      # el color liso va en sRGB; el del shader es lineal
        extra = {}
        if info_hum:       # cuello y manos con el tono de la cara; cejas con su color
            extra = {"manos": tuple(info_hum["tono"]), "piel": tuple(min(1.0, v * 0.97) for v in info_hum["tono"]), "hcejas": info_hum["cejas"]}
            manos = extra["manos"]
        exportar_unity.exportar(cuerpo, f"{SALIDA}/{nombre}.fbx", nombre=nombre, colores=dict({"manos": manos}, **dict(extra, **(p.get("colores_grupos") or {}))))

    if info_hum:
        import cabeza_humans
        cabeza_humans.vista_previa(cuerpo, info_hum, nombre, z_corte=1.436 + p.get("cabeza_dz", 0.025))
    mr.levels = 2
    sc = escena(); sc.render.film_transparent = False
    cb = cuerpo.matrix_world @ Vector((loc.x, loc.y + 0.02, 0.86))
    luces(centro=tuple(cb), escala=2.2)
    alto = Vector((cb.x, cb.y, 1.28))
    cuello_v = Vector((cb.x, cb.y, 1.46))
    for vista, pos, mira, focal, ancho, alto_px in (("frente", (cb.x, cb.y - 3.6, 0.9), cb, 55, 500, 750), ("busto", (cb.x - 1.0, cb.y - 1.4, 1.42), alto, 60, 600, 600),
                                                    ("perfil", (cb.x - 1.6, cb.y, 1.46), cuello_v, 85, 500, 500), ("cuello", (cb.x, cb.y - 1.6, 1.46), cuello_v, 85, 500, 500),
                                                    ("cuello34", (cb.x - 0.55, cb.y - 0.75, 1.62), Vector((cb.x, cb.y - 0.02, 1.43)), 85, 600, 600),
                                                    ("cuelloatras", (cb.x + 0.4, cb.y + 0.9, 1.55), Vector((cb.x, cb.y, 1.44)), 85, 600, 600)):
        render(f"D:/Unity/blender/fabrica_{nombre}_{vista}.png", camara(pos, tuple(mira), focal), ancho, alto_px, 12)
    print("OK", nombre)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nombre = next((a for a in args if not a.startswith("--")), "SoldadoRaso1")
    preset = dict(PRESETS[nombre])
    for arg in args:          # --barba_mh=viking, --barba_dz=0.01, etc.: cambian un valor del preset sin editarlo
        if arg.startswith("--") and "=" in arg:
            k, v = arg[2:].split("=", 1)
            preset[k] = float(v) if v.replace(".", "", 1).replace("-", "", 1).isdigit() else v
    construir(nombre, preset)
