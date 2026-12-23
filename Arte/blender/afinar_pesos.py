"""Última pasada de pesos, para todos los personajes, justo antes de exportar (la llama cc_base.exportar).
Corrige lo que en reposo no se ve y aparece al moverse (medido con las poses extremas de blender-character-rigging):
- pañuelos, cuellos y alzacuellos copiaban el peso de la cabeza y del hombro: al girar la cabeza se estiraban. Van con el cuello y el pecho, igual que
  el cuello de camisas y sotanas;
- botones, hebillas y chapas son duros: cada pieza suelta se mueve entera;
- ningún vértice sigue a más de 4 huesos (Unity descarta los que sobran) y los pesos suman 1."""

CUELLO = ("panuelo", "alzacuello")
ROPA = ("saco", "forro", "chaleco", "camisa", "manga", "solapa")
DUROS = ("botones", "hebilla", "chapa_propia")


def _leer(o):
    nm = {g.index: g.name for g in o.vertex_groups}
    return [{nm[g.group]: g.weight for g in v.groups if g.weight > 0} for v in o.data.vertices]


def _cuatro(w):
    t = sorted(w.items(), key=lambda e: -e[1])[:4]; s = sum(x for _, x in t)
    return {h: x / s for h, x in t} if s > 1e-9 else w


def _escribir(o, viejos, nuevos):
    n = 0
    for i, (a, b) in enumerate(zip(viejos, nuevos)):
        if a.keys() == b.keys() and all(abs(a[h] - b[h]) < 1e-4 for h in a): continue
        n += 1
        for h in a:
            if h not in b: o.vertex_groups[h].remove([i])
        for h, x in b.items(): (o.vertex_groups.get(h) or o.vertex_groups.new(name=h)).add([i], x, 'REPLACE')
    return n


def _vecinos(o):
    v = [[] for _ in o.data.vertices]
    for e in o.data.edges: a, b = e.vertices; v[a].append(b); v[b].append(a)
    return v


def _promedio(ws):
    t = {}
    for w in ws:
        for h, x in w.items(): t[h] = t.get(h, 0) + x / len(ws)
    return t


def _suavizar(ws, vecinos, vueltas):
    for _ in range(vueltas): ws = [_promedio([w, _promedio([ws[j] for j in vs])]) if vs else w for w, vs in zip(ws, vecinos)]
    return ws


def _islas(vecinos):
    visto = [False] * len(vecinos)
    for i in range(len(vecinos)):
        if visto[i]: continue
        pila, isla = [i], []; visto[i] = True
        while pila:
            j = pila.pop(); isla.append(j)
            for k in vecinos[j]:
                if not visto[k]: visto[k] = True; pila.append(k)
        yield isla


def afinar(piezas):
    for o in piezas:
        if o.type != 'MESH' or not o.vertex_groups: continue
        viejos = _leer(o); ws = [dict(w) for w in viejos]
        if o.name.startswith(CUELLO):
            for w in ws:
                for h in list(w):
                    if h == "Head": w["Neck"] = w.get("Neck", 0) + w.pop(h)
                    elif h.startswith(("Shoulder", "UpperArm")): w["Chest"] = w.get("Chest", 0) + w.pop(h)
            ws = _suavizar(ws, _vecinos(o), 6)
        elif o.name.startswith(ROPA):          # el cuello de la camisa tampoco gira con la cabeza (si no, atraviesa al pañuelo)
            for w in ws:
                if "Head" in w: w["Neck"] = w.get("Neck", 0) + w.pop("Head")
        elif o.name.startswith(DUROS):
            for isla in _islas(_vecinos(o)):
                m = _promedio([ws[i] for i in isla])
                for i in isla: ws[i] = m
        n = _escribir(o, viejos, [_cuatro(w) for w in ws])
        if n: print("PESOS", o.name, n)
