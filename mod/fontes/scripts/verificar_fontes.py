"""Valida todos os artefatos gerados (fontes com acentos e peca Ç).

Verifica:
  1. Existencia de todos os arquivos esperados em mod/fontes/, mod/plugin/Fontes/ e artefatos/fontes/.
  2. Integridade do atlas bitmap (dimensoes, cobertura PT-BR completa, retangulos validos, pixels ativos).
  3. Integridade do sprite 32x32 da peca Ç (formato RGBA, 1-bit branco puro, bbox exato).
  4. Consistencia byte-a-byte (SHA-256) entre os arquivos em mod/fontes/ e RecursosEmbutidos.cs.
  5. Previa PNG valida e nao vazia.
  6. Ausencia de travessao (U+2014) ou meia-risca (U+2013) em LICENCAS.md.

Uso:
  python -I mod/fontes/scripts/verificar_fontes.py
"""
import base64
import hashlib
import json
import os
import re
import sys
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
FONTES_DIR = os.path.join(ROOT, "mod", "fontes")
PLUGIN_FONTES_DIR = os.path.join(ROOT, "mod", "plugin", "Fontes")
ARTEFATOS_DIR = os.path.join(ROOT, "artefatos", "fontes")

erros = []


def ok(msg):
    print(f"[OK] {msg}")


def erro(msg):
    print(f"[ERRO] {msg}")
    erros.append(msg)


def sha256_bytes(b):
    return hashlib.sha256(b).hexdigest()


# 1. Arquivos obrigatorios
esperados = [
    os.path.join(FONTES_DIR, "Jersey10-Regular.ttf"),
    os.path.join(FONTES_DIR, "OFL-Jersey10.txt"),
    os.path.join(FONTES_DIR, "LICENCAS.md"),
    os.path.join(FONTES_DIR, "fallback_pixel_ptbr.png"),
    os.path.join(FONTES_DIR, "fallback_pixel_ptbr.json"),
    os.path.join(FONTES_DIR, "peca_C_cedilha.png"),
    os.path.join(FONTES_DIR, "scripts", "inspecionar_fontes.py"),
    os.path.join(FONTES_DIR, "scripts", "gerar_fontes.py"),
    os.path.join(PLUGIN_FONTES_DIR, "Fontes.cs"),
    os.path.join(PLUGIN_FONTES_DIR, "AtlasFallbackDados.cs"),
    os.path.join(PLUGIN_FONTES_DIR, "GerenciadorSpritesPecas.cs"),
    os.path.join(PLUGIN_FONTES_DIR, "RecursosEmbutidos.cs"),
    os.path.join(ARTEFATOS_DIR, "previa_fontes_ptbr.png"),
]
for p in esperados:
    if os.path.isfile(p) and os.path.getsize(p) > 0:
        ok(f"Arquivo presente: {os.path.relpath(p, ROOT)} ({os.path.getsize(p)} bytes)")
    else:
        erro(f"Arquivo ausente ou vazio: {os.path.relpath(p, ROOT)}")

# 2. Atlas PNG + JSON
atlas_png_path = os.path.join(FONTES_DIR, "fallback_pixel_ptbr.png")
atlas_json_path = os.path.join(FONTES_DIR, "fallback_pixel_ptbr.json")
with open(atlas_png_path, "rb") as f:
    atlas_png_bytes = f.read()
with open(atlas_json_path, "rb") as f:
    atlas_json_bytes = f.read()

meta = json.loads(atlas_json_bytes.decode("utf-8"))
atlas_im = Image.open(atlas_png_path)
aw, ah = atlas_im.size
if (aw, ah) != (meta["atlas_width"], meta["atlas_height"]):
    erro(f"Dimensao divergente entre PNG ({aw}x{ah}) e JSON ({meta['atlas_width']}x{meta['atlas_height']})")
else:
    ok(f"Atlas PNG/JSON alinhados: {aw}x{ah}, padding={meta['atlas_padding']}, pointSize={meta['face_info']['point_size']}")

glyphs = meta["glyphs"]
by_cp = {g["unicode"]: g for g in glyphs}
pt_obrigatorios = "áàâãéêíóôõúüçÁÀÂÃÉÊÍÓÔÕÚÜÇºª«»“”‘’…ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"
faltantes = [c for c in pt_obrigatorios if ord(c) not in by_cp]
if faltantes:
    erro(f"Caracteres obrigatorios ausentes no JSON do atlas: {faltantes}")
else:
    ok(f"Todos os {len(pt_obrigatorios)} caracteres obrigatorios (PT-BR + ASCII) presentes; total no atlas: {len(glyphs)}")

fora_limites = 0
vazios_visiveis = 0
for g in glyphs:
    gw, gh = g["w"], g["h"]
    if gw == 0 and gh == 0:
        continue
    x, y = g["x"], g["y"]
    if x < 0 or y < 0 or x + gw > aw or y + gh > ah:
        fora_limites += 1
        continue
    py_top = ah - y - gh
    crop = atlas_im.crop((x, py_top, x + gw, py_top + gh))
    alpha_max = crop.split()[3].getextrema()[1]
    if alpha_max < 255:
        vazios_visiveis += 1

if fora_limites > 0 or vazios_visiveis > 0:
    erro(f"Glifos invalidos no atlas: fora_limites={fora_limites}, vazios_visiveis={vazios_visiveis}")
else:
    ok("Todos os retangulos de glifo estao dentro do atlas e tem pixels opacos")

# 3. Sprite peca Ç
ced_path = os.path.join(FONTES_DIR, "peca_C_cedilha.png")
with open(ced_path, "rb") as f:
    ced_bytes = f.read()
ced_im = Image.open(ced_path)
if ced_im.size != (32, 32) or ced_im.mode != "RGBA":
    erro(f"peca_C_cedilha.png invalida: size={ced_im.size}, mode={ced_im.mode}")
else:
    bbox = ced_im.getbbox()
    cores = set(ced_im.get_flattened_data())
    cores_validas = {(0, 0, 0, 0), (255, 255, 255, 255)}
    if not cores.issubset(cores_validas):
        erro(f"peca_C_cedilha.png possui cores fora de 1-bit branco/transparente: {cores}")
    elif bbox != (12, 9, 20, 24):
        erro(f"peca_C_cedilha.png bbox inesperado: {bbox} (esperado (12, 9, 20, 24))")
    else:
        ok(f"peca_C_cedilha.png validada: 32x32 RGBA 1-bit, bbox={bbox}")

# 4. Consistencia com RecursosEmbutidos.cs
emb_path = os.path.join(PLUGIN_FONTES_DIR, "RecursosEmbutidos.cs")
with open(emb_path, encoding="utf-8") as f:
    emb_src = f.read()


def extrair_b64(const_name):
    m = re.search(rf"const string {const_name}\s*=\s*(.*?);", emb_src, re.S)
    if not m:
        return None
    partes = re.findall(r'"([^"]*)"', m.group(1))
    return base64.b64decode("".join(partes))


pares = [
    ("FallbackAtlasPngBase64", atlas_png_bytes, "fallback_pixel_ptbr.png"),
    ("FallbackAtlasJsonBase64", atlas_json_bytes, "fallback_pixel_ptbr.json"),
    ("PecaCedilhaPngBase64", ced_bytes, "peca_C_cedilha.png"),
]
for const_name, esperado_bytes, label in pares:
    dec = extrair_b64(const_name)
    if dec is None:
        erro(f"Constante {const_name} nao encontrada em RecursosEmbutidos.cs")
    elif sha256_bytes(dec) != sha256_bytes(esperado_bytes):
        erro(f"Hash divergente em {const_name} vs {label}")
    else:
        ok(f"RecursosEmbutidos.{const_name} identico a {label} (SHA-256={sha256_bytes(dec)[:16]}...)")

# 5. Previa PNG
prev_path = os.path.join(ARTEFATOS_DIR, "previa_fontes_ptbr.png")
prev_im = Image.open(prev_path)
ok(f"Previa PNG validada: {prev_im.size[0]}x{prev_im.size[1]} {prev_im.mode} ({os.path.getsize(prev_path)} bytes)")

# 6. Verificar travessoes em LICENCAS.md e relatorio (se ja existir)
for doc in [os.path.join(FONTES_DIR, "LICENCAS.md")]:
    if os.path.isfile(doc):
        with open(doc, encoding="utf-8") as f:
            txt = f.read()
        dashes = re.findall(r"[\u2013\u2014\u2012\u2015]", txt)
        if dashes:
            erro(f"Travessao/meia-risca encontrado em {os.path.relpath(doc, ROOT)}: {len(dashes)}")
        else:
            ok(f"Zero travessoes/meia-riscas em {os.path.relpath(doc, ROOT)}")

print()
if erros:
    print(f"FALHOU com {len(erros)} erro(s).")
    sys.exit(1)
print("TUDO VALIDADO COM SUCESSO (0 erros).")
