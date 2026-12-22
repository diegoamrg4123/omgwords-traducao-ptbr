#!/usr/bin/env python3
"""Gera sprites PT-BR 83x82 para os espacos vazios de Reliquia e Dadiva (RelicFrameSpot e BoonFrameSpot).

Uso:
  python -I scripts/gerar_sprites_espacos.py

Saidas:
  mod/plugin/SpritesEspacosDados.cs            PNGs 83x82 embutidos em base64 (sem dependencias externas)
  artefatos/sprites_espacos_ptbr_preview.png   amostra visual 4x (nearest-neighbor) para conferencia

Fonte usada: mod/fontes/Jersey10-Regular.ttf (SIL OFL 1.1), tamanho nativo 20 px,
sem antialiasing (binarizacao >= 128), cor #575757 sobre fundo #000000 com cantos
arredondados identicos aos assets originais (83x82 RGBA, 48 pixels transparentes nos cantos).
"""

from __future__ import annotations

import base64
import hashlib
import io
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

RAIZ = Path(__file__).resolve().parent.parent
FONTE_TTF = RAIZ / "mod" / "fontes" / "Jersey10-Regular.ttf"
SAIDA_CS = RAIZ / "mod" / "plugin" / "SpritesEspacosDados.cs"
SAIDA_PREVIEW = RAIZ / "artefatos" / "sprites_espacos_ptbr_preview.png"

LARGURA = 83
ALTURA = 82
TAMANHO_FONTE = 20
COR_FUNDO = (0, 0, 0, 255)
COR_TEXTO = (87, 87, 87, 255)
TRANSPARENTE = (0, 0, 0, 0)

# Mascara simetrica dos 4 cantos arredondados (12 pixels por canto = 48 no total)
CANTO_TRANSPARENTE = (
    (0, 0), (1, 0), (2, 0), (3, 0), (4, 0),
    (0, 1), (1, 1), (2, 1),
    (0, 2), (1, 2),
    (0, 3),
    (0, 4),
)


def criar_base_83x82() -> Image.Image:
    img = Image.new("RGBA", (LARGURA, ALTURA), COR_FUNDO)
    px = img.load()
    for x, y in CANTO_TRANSPARENTE:
        px[x, y] = TRANSPARENTE
        px[LARGURA - 1 - x, y] = TRANSPARENTE
        px[x, ALTURA - 1 - y] = TRANSPARENTE
        px[LARGURA - 1 - x, ALTURA - 1 - y] = TRANSPARENTE
    return img


def renderizar_espaco(texto: str, fonte: ImageFont.FreeTypeFont) -> tuple[Image.Image, dict]:
    # Renderiza em tela temporaria com ancora na linha de base (ls = left-baseline)
    tmp = Image.new("L", (200, 80), 0)
    draw = ImageDraw.Draw(tmp)
    baseline_tmp = 50
    draw.text((10, baseline_tmp), texto, fill=255, font=fonte, anchor="ls")
    bw = tmp.point(lambda v: 255 if v >= 128 else 0)
    bbox = bw.getbbox()
    if bbox is None:
        raise RuntimeError(f"Texto vazio ao renderizar: {texto!r}")

    x0, y0, x1, y1 = bbox
    tw = x1 - x0
    th = y1 - y0
    # Margem direita de 5 px (x_max = 77) e linha de base fixa em y = 74
    margem_direita = 5
    baseline_dest = 74
    dest_x0 = LARGURA - margem_direita - tw
    dest_y0 = baseline_dest - (baseline_tmp - y0)

    if dest_x0 < 5 or dest_y0 < 5 or dest_y0 + th > ALTURA - 3:
        raise RuntimeError(
            f"Texto {texto!r} fora da area segura: x={dest_x0}..{dest_x0+tw-1}, y={dest_y0}..{dest_y0+th-1}"
        )

    img = criar_base_83x82()
    dst_px = img.load()
    src_px = bw.load()
    pixels_texto = 0
    for sy in range(y0, y1):
        for sx in range(x0, x1):
            if src_px[sx, sy] > 0:
                dx = dest_x0 + (sx - x0)
                dy = dest_y0 + (sy - y0)
                dst_px[dx, dy] = COR_TEXTO
                pixels_texto += 1

    info = {
        "texto": texto,
        "largura_texto": tw,
        "altura_texto": th,
        "bbox_destino": [dest_x0, dest_y0, dest_x0 + tw - 1, dest_y0 + th - 1],
        "pixels_texto": pixels_texto,
    }
    return img, info


def imagem_para_png_bytes(img: Image.Image) -> bytes:
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


def formatar_base64_cs(b64: str, largura: int = 100) -> str:
    partes = [b64[i : i + largura] for i in range(0, len(b64), largura)]
    linhas = [f'            "{partes[0]}"']
    for p in partes[1:]:
        linhas.append(f'            + "{p}"')
    return "\n".join(linhas) + ";"


def gerar_preview(img_reliquia: Image.Image, img_dadiva: Image.Image) -> None:
    escala = 4
    w_s, h_s = LARGURA * escala, ALTURA * escala
    pad = 24
    canvas = Image.new("RGBA", (w_s * 2 + pad * 3, h_s + pad * 2), (40, 44, 52, 255))
    canvas.paste(img_reliquia.resize((w_s, h_s), Image.Resampling.NEAREST), (pad, pad), img_reliquia.resize((w_s, h_s), Image.Resampling.NEAREST))
    canvas.paste(img_dadiva.resize((w_s, h_s), Image.Resampling.NEAREST), (pad * 2 + w_s, pad), img_dadiva.resize((w_s, h_s), Image.Resampling.NEAREST))
    SAIDA_PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(SAIDA_PREVIEW, format="PNG")


def main() -> None:
    if not FONTE_TTF.is_file():
        raise FileNotFoundError(f"Fonte nao encontrada: {FONTE_TTF}")

    fonte = ImageFont.truetype(str(FONTE_TTF), TAMANHO_FONTE)
    img_rel, info_rel = renderizar_espaco("Relíquia", fonte)
    img_dad, info_dad = renderizar_espaco("Dádiva", fonte)

    png_rel = imagem_para_png_bytes(img_rel)
    png_dad = imagem_para_png_bytes(img_dad)
    b64_rel = base64.b64encode(png_rel).decode("ascii")
    b64_dad = base64.b64encode(png_dad).decode("ascii")

    cs = f"""// Arquivo gerado automaticamente por scripts/gerar_sprites_espacos.py.
// Fonte de origem: Jersey 10 Regular (SIL OFL 1.1, mod/fontes/Jersey10-Regular.ttf).
// Nao editar manualmente; rode python -I scripts/gerar_sprites_espacos.py para atualizar.

using System;

namespace OmgWordsPtBr
{{
    public static class SpritesEspacosDados
    {{
        public const int Largura = {LARGURA};
        public const int Altura = {ALTURA};

        internal const string RelicFrameSpotPngBase64 =
{formatar_base64_cs(b64_rel)}

        internal const string BoonFrameSpotPngBase64 =
{formatar_base64_cs(b64_dad)}

        public static byte[] ObterRelicFrameSpotPng() => Convert.FromBase64String(RelicFrameSpotPngBase64);
        public static byte[] ObterBoonFrameSpotPng() => Convert.FromBase64String(BoonFrameSpotPngBase64);
    }}
}}
"""
    SAIDA_CS.write_text(cs, encoding="utf-8", newline="\n")
    gerar_preview(img_rel, img_dad)

    print(f"RelicFrameSpot ('Reliquia'): {LARGURA}x{ALTURA}, {len(png_rel)} bytes, sha256={hashlib.sha256(png_rel).hexdigest()[:16]}..., info={info_rel}")
    print(f"BoonFrameSpot  ('Dadiva'):   {LARGURA}x{ALTURA}, {len(png_dad)} bytes, sha256={hashlib.sha256(png_dad).hexdigest()[:16]}..., info={info_dad}")
    print(f"Gerado: {SAIDA_CS}")
    print(f"Preview: {SAIDA_PREVIEW}")


if __name__ == "__main__":
    main()
