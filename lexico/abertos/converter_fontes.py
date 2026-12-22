"""Converte todas as fontes abertas baixadas para o formato do contrato.

Cada fonte e salva em lexico/abertos/fontes/<nome>.txt.
Tambem gera um resumo completo em
lexico/abertos/fontes/resumo_conversao.json.
"""

from __future__ import annotations

import collections
import gzip
import json
import pathlib
import re
import sys
import tarfile
import time
import zipfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from normalizar import (
    normalizar_palavra,
    salvar_lista_contrato,
    validar_arquivo_contrato,
)

RAIZ = pathlib.Path(__file__).resolve().parents[2]
TERCEIROS = RAIZ / "dados" / "terceiros"
SAIDA_FONTES = RAIZ / "lexico" / "abertos" / "fontes"


# ---------------------------------------------------------------------------
# 1. Expansor Hunspell (VERO LibreOffice 3.3.0 e GNU Aspell / VERO 2.1.4)
# ---------------------------------------------------------------------------


def parse_hunspell_aff(texto: str) -> tuple[dict, dict, str | None]:
    """Le regras PFX/SFX e FORBIDDENWORD de um arquivo .aff Hunspell."""
    pfx: dict[str, tuple[bool, list[tuple[str, str, re.Pattern[str]]]]] = {}
    sfx: dict[str, tuple[bool, list[tuple[str, str, re.Pattern[str]]]]] = {}
    forbidden_flag: str | None = None

    for linha in texto.splitlines():
        s = linha.strip()
        if not s or s.startswith("#"):
            continue
        tok = s.split()
        cmd = tok[0]
        if cmd == "FORBIDDENWORD" and len(tok) >= 2:
            forbidden_flag = tok[1]
        elif cmd in ("PFX", "SFX"):
            flag = tok[1]
            alvo = pfx if cmd == "PFX" else sfx
            if len(tok) == 4 and tok[2] in ("Y", "N") and tok[3].isdigit():
                alvo[flag] = (tok[2] == "Y", [])
            elif len(tok) >= 5 and flag in alvo:
                strip = "" if tok[2] == "0" else tok[2]
                add_raw = tok[3]
                # Remove 2nd-level flags (ex.: Alagoas/Ý) se houver
                add_base = add_raw.split("/", 1)[0]
                add = "" if add_base == "0" else add_base
                cond = tok[4]
                if cond == ".":
                    padrao = re.compile(".*")
                elif cmd == "PFX":
                    padrao = re.compile(f"^{cond}")
                else:
                    padrao = re.compile(f"{cond}$")
                alvo[flag][1].append((strip, add, padrao))
    return pfx, sfx, forbidden_flag


def expandir_hunspell(
    dic_linhas: list[str], aff_texto: str
) -> tuple[set[str], dict[str, int]]:
    """Expande entradas de um dicionario Hunspell aplicando PFX, SFX e PFX+SFX."""
    pfx_map, sfx_map, forbidden_flag = parse_hunspell_aff(aff_texto)
    stats: collections.Counter[str] = collections.Counter()

    proibidas_brutas: set[str] = set()
    entradas: list[tuple[str, str]] = []

    for linha in dic_linhas:
        s = linha.strip()
        if not s:
            continue
        if "/" in s:
            raiz, flags = s.split("/", 1)
        else:
            raiz, flags = s, ""
        stats["entradas_brutas"] += 1
        if forbidden_flag and forbidden_flag in flags:
            proibidas_brutas.add(raiz)
            stats["descarte_forbidden"] += 1
            continue
        entradas.append((raiz, flags))

    formas_aceitas: set[str] = set()

    for raiz, flags in entradas:
        # Regra do spec: no Hunspell, descartar entradas com inicial maiuscula
        # (ou qualquer maiuscula, o que tambem descarta siglas como ONU, CPF, AAC)
        if any(ch.isupper() for ch in raiz):
            stats["descarte_raiz_maiuscula_ou_sigla"] += 1
            continue
        if "-" in raiz or " " in raiz or "." in raiz or "'" in raiz or "’" in raiz:
            stats["descarte_raiz_composta_ou_pontuacao"] += 1
            continue
        if any(ch.isdigit() for ch in raiz):
            stats["descarte_raiz_digito"] += 1
            continue

        # Forma base
        stats["formas_geradas_total"] += 1
        norm, motivo = normalizar_palavra(raiz, rejeitar_maiusculas=True)
        if norm:
            formas_aceitas.add(norm)
        else:
            stats[f"descarte_forma_{motivo}"] += 1

        if not flags:
            continue

        # Aplica prefixos
        prefixadas_cross: list[str] = []
        for fl in flags:
            if fl in pfx_map:
                cross, regras = pfx_map[fl]
                for strip, add, padrao in regras:
                    if padrao.search(raiz):
                        if strip and not raiz.startswith(strip):
                            continue
                        nova = add + raiz[len(strip) :]
                        if nova in proibidas_brutas:
                            stats["descarte_gerada_forbidden"] += 1
                            continue
                        stats["formas_geradas_total"] += 1
                        norm, motivo = normalizar_palavra(nova, rejeitar_maiusculas=True)
                        if norm:
                            formas_aceitas.add(norm)
                        else:
                            stats[f"descarte_forma_{motivo}"] += 1
                        if cross:
                            prefixadas_cross.append(nova)

        # Aplica sufixos na raiz e, quando cross=Y, tambem nas prefixadas_cross
        for fl in flags:
            if fl in sfx_map:
                cross, regras = sfx_map[fl]
                bases = [raiz] + (prefixadas_cross if cross else [])
                for base in bases:
                    for strip, add, padrao in regras:
                        if padrao.search(base):
                            if strip and not base.endswith(strip):
                                continue
                            nova = (base[: -len(strip)] if strip else base) + add
                            if nova in proibidas_brutas:
                                stats["descarte_gerada_forbidden"] += 1
                                continue
                            stats["formas_geradas_total"] += 1
                            norm, motivo = normalizar_palavra(
                                nova, rejeitar_maiusculas=True
                            )
                            if norm:
                                formas_aceitas.add(norm)
                            else:
                                stats[f"descarte_forma_{motivo}"] += 1

    return formas_aceitas, dict(stats)


def converter_vero_libreoffice() -> dict[str, object]:
    pasta = TERCEIROS / "vero_libreoffice"
    dic_linhas = (pasta / "pt_BR.dic").read_text(encoding="utf-8-sig").splitlines()[1:]
    aff_texto = (pasta / "pt_BR.aff").read_text(encoding="utf-8-sig")
    formas, stats = expandir_hunspell(dic_linhas, aff_texto)
    arq = SAIDA_FONTES / "vero_libreoffice.txt"
    total = salvar_lista_contrato(formas, arq)
    return {
        "arquivo": str(arq.relative_to(RAIZ)),
        "total_contrato": total,
        "stats": stats,
        "amostra": sorted(formas)[:15],
    }


# ---------------------------------------------------------------------------
# 2. GNU Aspell pt_BR (prezip-bin .cwl + pt_BR_affix.dat)
# ---------------------------------------------------------------------------


def decodificar_prezip_cwl(data: bytes) -> list[str]:
    """Decodifica arquivo .cwl (prezip-bin do Aspell) sem executar binarios."""
    palavras: list[str] = []
    prev = b""
    i = 0
    n = len(data)
    while i < n:
        b = data[i]
        i += 1
        if b == 0x1F:
            if i >= n:
                break
            nxt = data[i]
            i += 1
            if nxt == 0xFF:
                break
            plen = nxt
        elif b < 32:
            plen = b
        else:
            raise ValueError(f"Byte inesperado {b} na posicao {i - 1} do .cwl")

        start = i
        while i < n and data[i] >= 32:
            i += 1
        w = prev[:plen] + data[start:i]
        if w:
            palavras.append(w.decode("latin-1"))
        prev = w
    return palavras


def converter_aspell_pt_br() -> dict[str, object]:
    tar_path = TERCEIROS / "aspell_pt_br" / "aspell6-pt_BR-20131030-12-0.tar.bz2"
    with tarfile.open(tar_path, "r:bz2") as tf:
        cwl_bytes = tf.extractfile("aspell6-pt_BR-20131030-12-0/pt_BR.cwl").read()
        aff_texto = (
            tf.extractfile("aspell6-pt_BR-20131030-12-0/pt_BR_affix.dat")
            .read()
            .decode("latin-1")
        )
    dic_linhas = decodificar_prezip_cwl(cwl_bytes)
    formas, stats = expandir_hunspell(dic_linhas, aff_texto)
    arq = SAIDA_FONTES / "aspell_pt_br.txt"
    total = salvar_lista_contrato(formas, arq)
    return {
        "arquivo": str(arq.relative_to(RAIZ)),
        "total_contrato": total,
        "stats": stats,
        "amostra": sorted(formas)[:15],
    }


# ---------------------------------------------------------------------------
# 5. fserb/pt-br (lexico + conjugacoes, e icf)
# ---------------------------------------------------------------------------


def converter_fserb() -> dict[str, object]:
    pasta = TERCEIROS / "fserb_pt_br"
    formas_lc: set[str] = set()
    stats_lc: collections.Counter[str] = collections.Counter()

    for nome in ("lexico", "conjugacoes"):
        for linha in (pasta / nome).read_text(encoding="utf-8-sig").splitlines():
            stats_lc[f"linhas_{nome}"] += 1
            norm, motivo = normalizar_palavra(linha, rejeitar_maiusculas=True)
            if norm:
                formas_lc.add(norm)
            else:
                stats_lc[f"descarte_{motivo}"] += 1

    arq_lc = SAIDA_FONTES / "fserb_pt_br.txt"
    tot_lc = salvar_lista_contrato(formas_lc, arq_lc)

    # Tambem processa icf separado para avaliacao
    formas_icf: set[str] = set()
    stats_icf: collections.Counter[str] = collections.Counter()
    for linha in (pasta / "icf").read_text(encoding="utf-8-sig").splitlines():
        stats_icf["linhas_icf"] += 1
        w = linha.split(",", 1)[0]
        norm, motivo = normalizar_palavra(w, rejeitar_maiusculas=True)
        if norm:
            formas_icf.add(norm)
        else:
            stats_icf[f"descarte_{motivo}"] += 1

    arq_icf = SAIDA_FONTES / "fserb_pt_br_icf.txt"
    tot_icf = salvar_lista_contrato(formas_icf, arq_icf)

    return {
        "arquivo": str(arq_lc.relative_to(RAIZ)),
        "arquivo_icf": str(arq_icf.relative_to(RAIZ)),
        "total_contrato": tot_lc,
        "total_contrato_icf": tot_icf,
        "stats": dict(stats_lc),
        "stats_icf": dict(stats_icf),
        "amostra": sorted(formas_lc)[:15],
    }


# ---------------------------------------------------------------------------
# 6. pythonprobr/palavras, 7. IME-USP br-utf8.txt, 8. jfoclpf/words-pt
# ---------------------------------------------------------------------------


def converter_lista_simples(
    nome: str, linhas: list[str], *, rejeitar_maiusculas: bool = True
) -> dict[str, object]:
    formas: set[str] = set()
    stats: collections.Counter[str] = collections.Counter()
    for l in linhas:
        stats["linhas_brutas"] += 1
        norm, motivo = normalizar_palavra(l, rejeitar_maiusculas=rejeitar_maiusculas)
        if norm:
            formas.add(norm)
        else:
            stats[f"descarte_{motivo}"] += 1
    arq = SAIDA_FONTES / f"{nome}.txt"
    total = salvar_lista_contrato(formas, arq)
    return {
        "arquivo": str(arq.relative_to(RAIZ)),
        "total_contrato": total,
        "stats": dict(stats),
        "amostra": sorted(formas)[:15],
    }


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    SAIDA_FONTES.mkdir(parents=True, exist_ok=True)
    resumo: dict[str, object] = {}

    etapas = [
        ("vero_libreoffice", converter_vero_libreoffice),
        ("aspell_pt_br", converter_aspell_pt_br),
        ("morphobr", converter_morphobr),
        ("fserb_pt_br", converter_fserb),
        (
            "pythonprobr_palavras",
            lambda: converter_lista_simples(
                "pythonprobr_palavras",
                (TERCEIROS / "pythonprobr_palavras/palavras.txt")
                .read_text(encoding="utf-8-sig")
                .splitlines(),
            ),
        ),
        (
            "ime_usp_br_utf8",
            lambda: converter_lista_simples(
                "ime_usp_br_utf8",
                (TERCEIROS / "ime_usp_br_utf8/br-utf8.txt")
                .read_text(encoding="utf-8-sig")
                .splitlines(),
            ),
        ),
        (
            "jfoclpf_words_pt",
            lambda: converter_lista_simples(
                "jfoclpf_words_pt",
                zipfile.ZipFile(TERCEIROS / "jfoclpf_words_pt/wordsList.zip")
                .read("wordsList")
                .decode("latin-1")
                .splitlines(),
            ),
        ),
    ]

    for nome, fn in etapas:
        t0 = time.perf_counter()
        info = fn()
        dt = time.perf_counter() - t0
        info["tempo_s"] = round(dt, 2)
        resumo[nome] = info
        print(f"[{nome}] {info['total_contrato']:,} palavras ({dt:.2f}s)")

    # Valida todos os arquivos gerados em fontes/
    print("\n=== Validacao do contrato nos arquivos por fonte ===")
    validacoes = {}
    for arq in sorted(SAIDA_FONTES.glob("*.txt")):
        v = validar_arquivo_contrato(arq)
        validacoes[arq.name] = v
        print(
            f"  [{'OK' if v['valido'] else 'ERRO'}] {arq.name}: {v['total_palavras']:,} "
            f"(ç={v['com_cedilha']:,}, len={v['min_len']}..{v['max_len']})"
        )

    resumo["_validacao"] = validacoes
    out_json = SAIDA_FONTES / "resumo_conversao.json"
    out_json.write_text(
        json.dumps(resumo, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"\nResumo salvo em: {out_json}")


if __name__ == "__main__":
    main()
