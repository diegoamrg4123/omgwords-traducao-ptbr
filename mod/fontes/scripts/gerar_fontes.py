"""Gera os artefatos de fontes PT-BR e peca C-cedilha para o mod OMG Words.

Entradas:
  - mod/fontes/Jersey10-Regular.ttf (SIL OFL 1.1)

Saidas:
  - mod/fontes/peca_C_cedilha.png (sprite 32x32 RGBA pixel art para a peca Ç)
  - mod/fontes/fallback_pixel_ptbr.png (atlas bitmap 1-bit 512x256 para TMP)
  - mod/fontes/fallback_pixel_ptbr.json (metricas FaceInfo, glyphs e chars)
  - mod/plugin/Fontes/RecursosEmbutidos.cs (espelho embutido em Base64)
  - artefatos/fontes/previa_fontes_ptbr.png (previa visual com frase e pecas)

Uso:
  python -I mod/fontes/scripts/gerar_fontes.py
"""
import base64
import hashlib
import json
import os
import struct
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
FONTES_DIR = os.path.join(ROOT, "mod", "fontes")
PLUGIN_FONTES_DIR = os.path.join(ROOT, "mod", "plugin", "Fontes")
ARTEFATOS_DIR = os.path.join(ROOT, "artefatos", "fontes")

TTF_PATH = os.path.join(FONTES_DIR, "Jersey10-Regular.ttf")
OUT_CEDILHA_PNG = os.path.join(FONTES_DIR, "peca_C_cedilha.png")
OUT_ATLAS_PNG = os.path.join(FONTES_DIR, "fallback_pixel_ptbr.png")
OUT_ATLAS_JSON = os.path.join(FONTES_DIR, "fallback_pixel_ptbr.json")
OUT_EMBEDDED_CS = os.path.join(PLUGIN_FONTES_DIR, "RecursosEmbutidos.cs")
OUT_PREVIEW_PNG = os.path.join(ARTEFATOS_DIR, "previa_fontes_ptbr.png")

os.makedirs(FONTES_DIR, exist_ok=True)
os.makedirs(PLUGIN_FONTES_DIR, exist_ok=True)
os.makedirs(ARTEFATOS_DIR, exist_ok=True)

# ---------------------------------------------------------------------------
# 1. Peca Ç em pixel art 32x32 (branco puro sobre fundo transparente)
#    Proporcoes compativeis com TileAlphabet: corpo 8x12 em y=9..20, x=12..19,
#    traco 2px, cedilha de 3px em y=21..23 (alinhada ao recuo inferior do Q).
# ---------------------------------------------------------------------------
CEDILHA_BITMAP = [
    "..######",
    ".#######",
    "###.....",
    "##......",
    "##......",
    "##......",
    "##......",
    "##......",
    "##......",
    "###.....",
    ".#######",
    "..######",
    "....##..",
    ".....##.",
    "...####.",
]

# Mini alfabeto pixel art de pecas (somente para previa e demonstracao)
# Na execucao no jogo, A-Z ja vem de TileAlphabet; Ç usa peca_C_cedilha.png
# e pecas compostas ausentes (ex.: CH, LH, NH, AO, ÇAO) sao compostas do atlas.


def gerar_peca_cedilha():
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    ox = 12  # (32 - 8) // 2
    oy = 9   # alinha topo do C ao y=9 (mesmo alinhamento de C e Q em TileAlphabet)
    for dy, row in enumerate(CEDILHA_BITMAP):
        for dx, ch in enumerate(row):
            if ch == "#":
                im.putpixel((ox + dx, oy + dy), (255, 255, 255, 255))
    im.save(OUT_CEDILHA_PNG, format="PNG", optimize=True)
    return im


# ---------------------------------------------------------------------------
# 2. Leitura de cmap do TTF para garantir que so entrem glifos realmente
#    existentes na fonte Jersey 10.
# ---------------------------------------------------------------------------
def ler_cmap_ttf(path):
    with open(path, "rb") as f:
        data = f.read()
    num_tables = struct.unpack(">H", data[4:6])[0]
    cmap_off = None
    for i in range(num_tables):
        tag = data[12 + i * 16 : 16 + i * 16]
        if tag == b"cmap":
            cmap_off = struct.unpack(">I", data[20 + i * 16 : 24 + i * 16])[0]
            break
    if cmap_off is None:
        raise RuntimeError("Tabela cmap nao encontrada no TTF")
    n_sub = struct.unpack(">H", data[cmap_off + 2 : cmap_off + 4])[0]
    chars = set()
    for i in range(n_sub):
        plat, enc, off = struct.unpack(">HHI", data[cmap_off + 4 + i * 8 : cmap_off + 12 + i * 8])
        if plat not in (0, 3):
            continue
        sub = cmap_off + off
        fmt = struct.unpack(">H", data[sub : sub + 2])[0]
        if fmt == 4:
            seg2 = struct.unpack(">H", data[sub + 6 : sub + 8])[0]
            seg = seg2 // 2
            end_codes = struct.unpack(f">{seg}H", data[sub + 14 : sub + 14 + seg2])
            start_codes = struct.unpack(f">{seg}H", data[sub + 16 + seg2 : sub + 16 + 2 * seg2])
            for s, e in zip(start_codes, end_codes):
                if s == 0xFFFF:
                    break
                for c in range(s, e + 1):
                    chars.add(c)
        elif fmt == 12:
            ng = struct.unpack(">I", data[sub + 12 : sub + 16])[0]
            for j in range(ng):
                s, e, _ = struct.unpack(">III", data[sub + 16 + j * 12 : sub + 28 + j * 12])
                for c in range(s, e + 1):
                    chars.add(c)
    return chars


# ---------------------------------------------------------------------------
# 3. Atlas bitmap 1-bit (512x256) gerado de Jersey10-Regular.ttf @ 20px
#    Alinhado as metricas de VCRosdNEUE (pointSize=16, capLine=11, meanLine=9,
#    ascentLine=12, descentLine=-4, lineHeight=17.4375, padding=4).
# ---------------------------------------------------------------------------
def gerar_atlas_fallback():
    cmap = ler_cmap_ttf(TTF_PATH)

    # Conjunto alvo: ASCII imprimivel + Latin-1 completo + pontuacao tipografica PT
    alvos = list(range(32, 127)) + list(range(160, 256)) + [
        0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D,
        0x2022, 0x2026, 0x20AC, 0x2122,
    ]
    codepoints = sorted(c for c in set(alvos) if c in cmap or c in (32, 160))

    # Verificacao obrigatoria de acentos PT-BR
    pt_obrigatorios = "áàâãéêíóôõúüçÁÀÂÃÉÊÍÓÔÕÚÜÇºª«»“”‘’…"
    faltantes = [c for c in pt_obrigatorios if ord(c) not in codepoints]
    if faltantes:
        raise RuntimeError(f"Caracteres PT-BR ausentes na fonte: {faltantes}")

    render_size = 20
    font = ImageFont.truetype(TTF_PATH, render_size)

    atlas_w, atlas_h = 512, 256
    padding = 4
    atlas = Image.new("RGBA", (atlas_w, atlas_h), (0, 0, 0, 0))

    # Empacotamento por prateleiras (shelf packing)
    cursor_x = padding
    cursor_y = padding
    shelf_h = 0

    glyphs_out = []
    space_adv = float(round(font.getlength(" ")))
    if space_adv <= 0:
        space_adv = 6.0

    # Renderiza cada caractere num canvas temporario com baseline fixa (ls)
    origin_x, baseline_y = 16, 36
    tmp_w, tmp_h = 64, 64

    for idx, cp in enumerate(codepoints, start=1):
        ch = chr(cp)
        if cp in (32, 160):
            glyphs_out.append({
                "unicode": cp,
                "index": idx,
                "x": 0,
                "y": 0,
                "w": 0,
                "h": 0,
                "bx": 0.0,
                "by": 0.0,
                "adv": space_adv,
            })
            continue

        tmp = Image.new("L", (tmp_w, tmp_h), 0)
        td = ImageDraw.Draw(tmp)
        td.fontmode = "1"
        td.text((origin_x, baseline_y), ch, fill=255, font=font, anchor="ls")
        bb = tmp.getbbox()
        adv = float(round(font.getlength(ch)))

        if bb is None:
            glyphs_out.append({
                "unicode": cp,
                "index": idx,
                "x": 0,
                "y": 0,
                "w": 0,
                "h": 0,
                "bx": 0.0,
                "by": 0.0,
                "adv": adv if adv > 0 else space_adv,
            })
            continue

        gw = bb[2] - bb[0]
        gh = bb[3] - bb[1]
        bx = float(bb[0] - origin_x)
        by = float(baseline_y - bb[1])

        if cursor_x + gw + padding > atlas_w:
            cursor_x = padding
            cursor_y += shelf_h + padding
            shelf_h = 0

        if cursor_y + gh + padding > atlas_h:
            raise RuntimeError(f"Atlas {atlas_w}x{atlas_h} lotou no codepoint U+{cp:04X}")

        crop = tmp.crop(bb)
        # Grava em RGBA branco com alpha 0/255 (TextMeshPro/Bitmap le .a; branco facilita composicao de pecas)
        white = Image.new("RGBA", (gw, gh), (255, 255, 255, 255))
        atlas.paste(white, (cursor_x, cursor_y), crop)

        # Unity Texture2D tem Y=0 na base; PIL tem Y=0 no topo
        unity_y = atlas_h - cursor_y - gh

        glyphs_out.append({
            "unicode": cp,
            "index": idx,
            "x": cursor_x,
            "y": unity_y,
            "w": gw,
            "h": gh,
            "bx": bx,
            "by": by,
            "adv": adv,
        })

        cursor_x += gw + padding
        if gh > shelf_h:
            shelf_h = gh

    atlas.save(OUT_ATLAS_PNG, format="PNG", optimize=True)

    meta = {
        "versao": 1,
        "fonte_origem": "Jersey 10 Regular (SIL OFL 1.1)",
        "render_size_px": render_size,
        "atlas_width": atlas_w,
        "atlas_height": atlas_h,
        "atlas_padding": padding,
        "face_info": {
            "family_name": "Jersey10_PtBr_Fallback",
            "style_name": "Regular",
            "point_size": 16,
            "scale": 1.0,
            "line_height": 17.4375,
            "ascent_line": 12.0,
            "cap_line": 11.0,
            "mean_line": 9.0,
            "baseline": 0.0,
            "descent_line": -4.0,
            "superscript_offset": 12.0,
            "superscript_size": 0.5,
            "subscript_offset": -4.0,
            "subscript_size": 0.5,
            "underline_offset": -2.390625,
            "underline_thickness": 0.796875,
            "strikethrough_offset": 3.6,
            "strikethrough_thickness": 0.796875,
            "tab_width": 5.0,
        },
        "glyphs": glyphs_out,
    }

    with open(OUT_ATLAS_JSON, "w", encoding="utf-8", newline="\n") as f:
        json.dump(meta, f, ensure_ascii=False, separators=(",", ":"))

    return atlas, meta


# ---------------------------------------------------------------------------
# 4. Gera RecursosEmbutidos.cs para garantir funcionamento mesmo que os
#    arquivos externos em mod/fontes/ nao sejam copiados ao lado da DLL.
# ---------------------------------------------------------------------------
def gerar_recursos_embutidos_cs():
    with open(OUT_ATLAS_PNG, "rb") as f:
        atlas_png_bytes = f.read()
    with open(OUT_ATLAS_JSON, "rb") as f:
        atlas_json_bytes = f.read()
    with open(OUT_CEDILHA_PNG, "rb") as f:
        cedilha_png_bytes = f.read()

    def chunk_b64(data):
        s = base64.b64encode(data).decode("ascii")
        lines = [s[i : i + 100] for i in range(0, len(s), 100)]
        return "\n            + ".join(f'"{ln}"' for ln in lines)

    cs = f"""// Arquivo gerado automaticamente por mod/fontes/scripts/gerar_fontes.py.
// Fonte de origem: Jersey 10 Regular (SIL OFL 1.1) e pixel art original da peca C-cedilha.
// Nao editar manualmente; rode gerar_fontes.py para atualizar.

using System;

namespace OmgWordsPtBr.FontesInterno
{{
    internal static class RecursosEmbutidos
    {{
        internal const string FallbackAtlasPngBase64 =
            {chunk_b64(atlas_png_bytes)};

        internal const string FallbackAtlasJsonBase64 =
            {chunk_b64(atlas_json_bytes)};

        internal const string PecaCedilhaPngBase64 =
            {chunk_b64(cedilha_png_bytes)};

        internal static byte[] ObterFallbackAtlasPng() => Convert.FromBase64String(FallbackAtlasPngBase64);
        internal static byte[] ObterFallbackAtlasJson() => Convert.FromBase64String(FallbackAtlasJsonBase64);
        internal static byte[] ObterPecaCedilhaPng() => Convert.FromBase64String(PecaCedilhaPngBase64);
    }}
}}
"""
    with open(OUT_EMBEDDED_CS, "w", encoding="utf-8", newline="\n") as f:
        f.write(cs)

    return {
        "atlas_png_bytes": len(atlas_png_bytes),
        "atlas_json_bytes": len(atlas_json_bytes),
        "cedilha_png_bytes": len(cedilha_png_bytes),
        "atlas_png_sha256": hashlib.sha256(atlas_png_bytes).hexdigest(),
        "atlas_json_sha256": hashlib.sha256(atlas_json_bytes).hexdigest(),
        "cedilha_png_sha256": hashlib.sha256(cedilha_png_bytes).hexdigest(),
    }


# ---------------------------------------------------------------------------
# 5. Gera imagem de previa PNG em artefatos/fontes/previa_fontes_ptbr.png
#    usando exclusivamente os glifos gerados (fallback_pixel_ptbr + peca Ç).
# ---------------------------------------------------------------------------
def desenhar_texto_atlas(canvas, atlas, glyph_map, x, baseline_y, texto, cor=(245, 245, 245), escala=1):
    ah = atlas.height
    pen_x = float(x)
    for ch in texto:
        g = glyph_map.get(ord(ch))
        if g is None:
            pen_x += 8 * escala
            continue
        gw, gh = g["w"], g["h"]
        if gw > 0 and gh > 0:
            py_top = ah - g["y"] - gh
            crop = atlas.crop((g["x"], py_top, g["x"] + gw, py_top + gh))
            alpha = crop.split()[3]
            if escala > 1:
                alpha = alpha.resize((gw * escala, gh * escala), Image.NEAREST)
            px = int(round(pen_x + g["bx"] * escala))
            py = int(round(baseline_y - g["by"] * escala))
            canvas.paste(Image.new("RGBA", alpha.size, cor + (255,)), (px, py), alpha)
        pen_x += g["adv"] * escala
    return pen_x


def compor_sprite_multiletra(atlas, glyph_map, texto):
    """Compoe um sprite 32x32 branco sobre transparente a partir do atlas."""
    ah = atlas.height
    glyphs = [glyph_map.get(ord(c)) for c in texto]
    glyphs = [g for g in glyphs if g is not None]
    if not glyphs:
        return Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    gap = 1
    total_w = sum(g["w"] for g in glyphs) + gap * (len(glyphs) - 1)
    # Se passar de 30px, aperta o espaco
    if total_w > 30:
        gap = 0
        total_w = sum(g["w"] for g in glyphs)
    # Centraliza no 32x32 com baseline em y=20 (igual C/Q)
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    cur_x = (32 - total_w) // 2
    base_y = 20
    for g in glyphs:
        gw, gh = g["w"], g["h"]
        if gw > 0 and gh > 0:
            py_top = ah - g["y"] - gh
            crop = atlas.crop((g["x"], py_top, g["x"] + gw, py_top + gh))
            alpha = crop.split()[3]
            py = int(round(base_y - g["by"]))
            im.paste(Image.new("RGBA", (gw, gh), (255, 255, 255, 255)), (cur_x, py), alpha)
            cur_x += gw + gap
    return im


def gerar_previa(atlas, meta, cedilha_im):
    glyph_map = {g["unicode"]: g for g in meta["glyphs"]}
    W, H = 980, 620
    bg = Image.new("RGBA", (W, H), (28, 30, 38, 255))
    draw = ImageDraw.Draw(bg)

    # Cabecalho
    desenhar_texto_atlas(bg, atlas, glyph_map, 24, 34, "OMG Words PT-BR: Prévia de Fontes e Peça Ç", (255, 215, 110), escala=2)
    draw.line([(24, 46), (W - 24, 46)], fill=(70, 76, 95, 255), width=2)

    # Secao 1: Frase obrigatoria do spec em 2x e 3x
    desenhar_texto_atlas(bg, atlas, glyph_map, 24, 72, "1. Frase de verificação (atlas bitmap pixel, filtro Point):", (160, 185, 220), escala=1)

    frase = "Ação, coração, pães, você, é, há, à, ÇÃO, Ç"
    # Guia sutil de baseline em 2x
    draw.line([(24, 108), (W - 24, 108)], fill=(50, 56, 72, 255), width=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 28, 108, frase, (245, 245, 245), escala=2)

    draw.line([(24, 160), (W - 24, 160)], fill=(50, 56, 72, 255), width=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 28, 160, frase, (140, 240, 180), escala=3)

    # Secao 2: Todos os acentos do portugues (minusculas e maiusculas + pontuacao)
    desenhar_texto_atlas(bg, atlas, glyph_map, 24, 200, "2. Acentos e sinais PT-BR completos:", (160, 185, 220), escala=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 28, 232, "á à â ã é ê í ó ô õ ú ü ç   |   Á À Â Ã É Ê Í Ó Ô Õ Ú Ü Ç   |   º ª « » …", (245, 245, 245), escala=2)

    # Secao 3: Alfabeto de pecas com Ç (estilo peca do jogo)
    draw.line([(24, 254), (W - 24, 254)], fill=(70, 76, 95, 255), width=2)
    desenhar_texto_atlas(bg, atlas, glyph_map, 24, 280, "3. Alfabeto de peças PT-BR (destaque na peça Ç pixel art):", (160, 185, 220), escala=1)

    alfabeto_pecas = [
        ("A", 1), ("B", 3), ("C", 2), ("Ç", 3), ("D", 2), ("E", 1), ("F", 4), ("G", 4),
        ("H", 4), ("I", 1), ("J", 5), ("L", 2), ("M", 1), ("N", 3), ("O", 1), ("P", 2),
        ("Q", 6), ("R", 1), ("S", 1), ("T", 1), ("U", 1), ("V", 4), ("X", 8), ("Z", 8),
        ("?", 0), ("!", 8),
    ]

    def desenhar_peca(px, py, letra, pontos, destaque=False, escala_sprite=2):
        tam = 32 * escala_sprite
        cor_borda = (240, 175, 45, 255) if destaque else (160, 148, 128, 255)
        cor_fundo = (255, 247, 225, 255) if destaque else (246, 240, 224, 255)
        cor_sombra = (195, 184, 162, 255)
        draw.rounded_rectangle([px, py, px + tam, py + tam], radius=6, fill=cor_fundo, outline=cor_borda, width=2)
        draw.line([(px + 4, py + tam - 3), (px + tam - 4, py + tam - 3)], fill=cor_sombra, width=2)

        if letra == "Ç":
            sp = cedilha_im
        else:
            sp = compor_sprite_multiletra(atlas, glyph_map, letra)

        cor_letra = (210, 30, 190) if letra == "?" else (18, 18, 22)
        sp_scaled = sp.resize((tam, tam), Image.NEAREST)
        alpha = sp_scaled.split()[3]
        bg.paste(Image.new("RGBA", (tam, tam), cor_letra + (255,)), (px, py), alpha)

        # Pontos no canto inferior direito
        desenhar_texto_atlas(bg, atlas, glyph_map, px + tam - 12, py + tam - 6, str(pontos), (60, 55, 50), escala=1)

    start_x, start_y = 28, 296
    cols = 13
    step = 72
    for i, (ltr, pts) in enumerate(alfabeto_pecas):
        r = i // cols
        c = i % cols
        desenhar_peca(start_x + c * step, start_y + r * step, ltr, pts, destaque=(ltr == "Ç"), escala_sprite=2)

    # Secao 4: Zoom da peca Ç + exemplos de pecas compostas PT-BR
    y_sec4 = 458
    desenhar_texto_atlas(bg, atlas, glyph_map, 24, y_sec4, "4. Detalhe da peça Ç (4x) e exemplos de composição automática de peças compostas:", (160, 185, 220), escala=1)

    # Peca Ç em zoom 4x (128x128)
    desenhar_peca(28, y_sec4 + 14, "Ç", 3, destaque=True, escala_sprite=4)
    desenhar_texto_atlas(bg, atlas, glyph_map, 174, y_sec4 + 42, "peca_C_cedilha.png (32x32 RGBA)", (255, 220, 120), escala=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 174, y_sec4 + 62, "Corpo 8x12 (y=9..20), traço 2px", (210, 215, 225), escala=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 174, y_sec4 + 80, "Cedilha 3px (y=21..23), sem colidir", (210, 215, 225), escala=1)
    desenhar_texto_atlas(bg, atlas, glyph_map, 174, y_sec4 + 98, "com os pontos no canto inferior direito.", (210, 215, 225), escala=1)

    # Pecas compostas (exemplos PT-BR para o modo Linguist)
    compostas = [("QU", 3), ("CH", 4), ("LH", 5), ("NH", 5), ("RR", 3), ("SS", 3), ("ÃO", 4), ("ÇÃO", 6)]
    cx = 496
    cy = y_sec4 + 34
    for idx, (ltr, pts) in enumerate(compostas):
        col = idx % 4
        row = idx // 4
        desenhar_peca(cx + col * 72, cy + row * 72 - 18, ltr, pts, destaque=("Ç" in ltr or "Ã" in ltr), escala_sprite=2)

    bg.convert("RGB").save(OUT_PREVIEW_PNG, format="PNG", optimize=True)


def main():
    cedilha_im = gerar_peca_cedilha()
    atlas, meta = gerar_atlas_fallback()
    stats = gerar_recursos_embutidos_cs()
    gerar_previa(atlas, meta, cedilha_im)

    print("OK: artefatos gerados com sucesso.")
    print(f"  Glifos no atlas: {len(meta['glyphs'])}")
    print(f"  Atlas PNG: {OUT_ATLAS_PNG} ({stats['atlas_png_bytes']} bytes, sha256={stats['atlas_png_sha256'][:16]}...)")
    print(f"  Atlas JSON: {OUT_ATLAS_JSON} ({stats['atlas_json_bytes']} bytes, sha256={stats['atlas_json_sha256'][:16]}...)")
    print(f"  Peca Ç PNG: {OUT_CEDILHA_PNG} ({stats['cedilha_png_bytes']} bytes, sha256={stats['cedilha_png_sha256'][:16]}...)")
    print(f"  RecursosEmbutidos.cs: {OUT_EMBEDDED_CS}")
    print(f"  Previa PNG: {OUT_PREVIEW_PNG}")


if __name__ == "__main__":
    main()
