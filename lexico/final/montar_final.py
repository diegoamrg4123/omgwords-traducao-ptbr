# -*- coding: utf-8 -*-
"""
Monta o lexico final do mod PT-BR de OMG Words de forma deterministica e reprodutivel.

Entradas:
  - lexico/abertos/nucleo.txt
  - lexico/abertos/complemento.txt
  - lexico/traducao/candidatas_alta.txt
  - lexico/traducao/candidatas_baixa.txt
  - lexico/final/excecoes_incluir.txt
  - lexico/final/excecoes_excluir.txt
  - lexico/abertos/fontes/*.txt (somente leitura, para rastrear origem das palavras de 2 letras)

Regra de combinacao:
  final = (nucleo | candidatas_alta | (candidatas_baixa & complemento) | excecoes_incluir) - excecoes_excluir

Saidas:
  - mod/dados/wordlist_ptbr.txt (UTF-8 sem BOM, LF, ordenado, sem duplicatas, ^[a-zç]{2,}$)
  - lexico/final/manifesto.json (contagens, hashes SHA-256, estatisticas de letras e comprimentos)
  - lexico/final/palavras_2_letras.tsv (lista completa das palavras de 2 letras no final com fontes)
"""

import hashlib
import json
import os
import re
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ABERTOS_DIR = ROOT / "lexico" / "abertos"
FONTES_DIR = ABERTOS_DIR / "fontes"
TRAD_DIR = ROOT / "lexico" / "traducao"
FINAL_DIR = ROOT / "lexico" / "final"
MOD_DADOS_DIR = ROOT / "mod" / "dados"

NUCLEO_PATH = ABERTOS_DIR / "nucleo.txt"
COMP_PATH = ABERTOS_DIR / "complemento.txt"
ALTA_PATH = TRAD_DIR / "candidatas_alta.txt"
BAIXA_PATH = TRAD_DIR / "candidatas_baixa.txt"
INC_PATH = FINAL_DIR / "excecoes_incluir.txt"
EXC_PATH = FINAL_DIR / "excecoes_excluir.txt"

OUT_WORDLIST = MOD_DADOS_DIR / "wordlist_ptbr.txt"
OUT_MANIFESTO = FINAL_DIR / "manifesto.json"
OUT_2LETRAS = FINAL_DIR / "palavras_2_letras.tsv"

VALID_RE = re.compile(r"^[a-zç]{2,}$")

FONTES_CURTAS = [
    ("vero_libreoffice", "VERO"),
    ("aspell_pt_br", "Aspell"),
    ("pythonprobr_palavras", "pythonprobr"),
    ("ime_usp_br_utf8", "IME-USP"),
    ("morphobr_sem_dim", "MorphoBr"),
    ("fserb_pt_br", "fserb"),
    ("jfoclpf_words_pt", "jfoclpf"),
]


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def load_wordlist(path: Path) -> set[str]:
    words = set()
    with path.open("r", encoding="utf-8") as f:
        for line in f:
            w = line.strip()
            if w:
                words.add(w)
    return words


def load_excecoes(path: Path) -> tuple[set[str], list[str]]:
    words = set()
    invalid = []
    if not path.exists():
        return words, invalid
    with path.open("r", encoding="utf-8") as f:
        for raw in f:
            # Remove comentarios (# ate o fim da linha)
            line = raw.split("#", 1)[0].strip().lower()
            if not line:
                continue
            if VALID_RE.match(line):
                words.add(line)
            else:
                invalid.append(line)
    return words, invalid


def calc_letter_stats(words: list[str], max_len: int | None = None) -> dict:
    subset = words if max_len is None else [w for w in words if len(w) <= max_len]
    occ = Counter()
    in_word = Counter()
    total_chars = 0
    for w in subset:
        total_chars += len(w)
        occ.update(w)
        in_word.update(set(w))
    letras = {}
    for ch in "abcdefghijklmnopqrstuvwxyzç":
        c = occ.get(ch, 0)
        nw = in_word.get(ch, 0)
        letras[ch] = {
            "ocorrencias": c,
            "pct_ocorrencias": round(100.0 * c / total_chars, 4) if total_chars else 0.0,
            "palavras": nw,
            "pct_palavras": round(100.0 * nw / len(subset), 4) if subset else 0.0,
        }
    return {
        "total_palavras": len(subset),
        "total_letras": total_chars,
        "comprimento_medio": round(total_chars / len(subset), 4) if subset else 0.0,
        "letras": letras,
    }


def main() -> None:
    nucleo = load_wordlist(NUCLEO_PATH)
    comp = load_wordlist(COMP_PATH)
    alta = load_wordlist(ALTA_PATH)
    baixa = load_wordlist(BAIXA_PATH)

    ex_inc, inv_inc = load_excecoes(INC_PATH)
    ex_exc, inv_exc = load_excecoes(EXC_PATH)
    if inv_inc or inv_exc:
        raise ValueError(f"Excecoes fora do formato do contrato: incluir={inv_inc}, excluir={inv_exc}")

    # Regra de combinacao
    baixa_aceitas = baixa & comp
    baixa_ja_no_nucleo = baixa & nucleo
    alta_novas = alta - nucleo
    alta_em_comp = alta_novas & comp
    baixa_novas = baixa_aceitas - nucleo - alta

    combinado = (nucleo | alta | baixa_aceitas | ex_inc) - ex_exc
    inval = [w for w in combinado if not VALID_RE.match(w)]
    if inval:
        raise ValueError(f"Palavras fora do contrato: {inval[:10]}")

    final_sorted = sorted(combinado)

    MOD_DADOS_DIR.mkdir(parents=True, exist_ok=True)
    OUT_WORDLIST.write_bytes(("\n".join(final_sorted) + "\n").encode("utf-8"))

    # Rastrear fontes das palavras de 2 letras
    fontes_2 = {}
    for key, label in FONTES_CURTAS:
        fp = FONTES_DIR / f"{key}.txt"
        if fp.exists():
            fontes_2[label] = {w for w in load_wordlist(fp) if len(w) == 2}

    palavras_2 = [w for w in final_sorted if len(w) == 2]
    linhas_2 = ["palavra\tem_nucleo\tem_complemento\tem_frente01_alta\tqtd_fontes_abertas\tfontes_abertas"]
    for w in palavras_2:
        em_n = "sim" if w in nucleo else "nao"
        em_c = "sim" if w in comp else "nao"
        em_a = "sim" if w in alta else "nao"
        presentes = [label for _, label in FONTES_CURTAS if label in fontes_2 and w in fontes_2[label]]
        linhas_2.append(f"{w}\t{em_n}\t{em_c}\t{em_a}\t{len(presentes)}\t{', '.join(presentes)}")
    OUT_2LETRAS.write_bytes(("\n".join(linhas_2) + "\n").encode("utf-8"))

    len_dist = Counter(len(w) for w in final_sorted)
    com_cedilha = sum(1 for w in final_sorted if "ç" in w)
    com_kwy = sum(1 for w in final_sorted if any(c in w for c in "kwy"))

    manifesto = {
        "gerado_em_utc": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "regra": "(nucleo | candidatas_alta | (candidatas_baixa & complemento) | excecoes_incluir) - excecoes_excluir",
        "entradas": {
            "nucleo": {"caminho": "lexico/abertos/nucleo.txt", "contagem": len(nucleo), "sha256": sha256_file(NUCLEO_PATH)},
            "complemento": {"caminho": "lexico/abertos/complemento.txt", "contagem": len(comp), "sha256": sha256_file(COMP_PATH)},
            "candidatas_alta": {"caminho": "lexico/traducao/candidatas_alta.txt", "contagem": len(alta), "sha256": sha256_file(ALTA_PATH)},
            "candidatas_baixa": {"caminho": "lexico/traducao/candidatas_baixa.txt", "contagem": len(baixa), "sha256": sha256_file(BAIXA_PATH)},
            "excecoes_incluir": {"caminho": "lexico/final/excecoes_incluir.txt", "contagem": len(ex_inc), "palavras": sorted(ex_inc), "sha256": sha256_file(INC_PATH)},
            "excecoes_excluir": {"caminho": "lexico/final/excecoes_excluir.txt", "contagem": len(ex_exc), "palavras": sorted(ex_exc), "sha256": sha256_file(EXC_PATH)},
        },
        "contribuicoes": {
            "base_nucleo": len(nucleo),
            "adicionadas_por_candidatas_alta": len(alta_novas),
            "adicionadas_por_candidatas_alta_em_complemento": len(alta_em_comp),
            "adicionadas_por_candidatas_baixa_em_complemento": len(baixa_novas),
            "baixa_ja_no_nucleo": len(baixa_ja_no_nucleo),
            "baixa_descartadas_menos_de_2_linhagens": len(baixa - nucleo - comp),
            "adicionadas_por_excecoes_incluir": len(ex_inc - (nucleo | alta | baixa_aceitas)),
            "removidas_por_excecoes_excluir": len(ex_exc & (nucleo | alta | baixa_aceitas | ex_inc)),
        },
        "saida": {
            "caminho": "mod/dados/wordlist_ptbr.txt",
            "contagem": len(final_sorted),
            "sha256": sha256_file(OUT_WORDLIST),
            "tamanho_bytes": OUT_WORDLIST.stat().st_size,
            "min_len": min(len_dist),
            "max_len": max(len_dist),
            "com_cedilha": com_cedilha,
            "com_kwy": com_kwy,
            "palavras_2_letras": len(palavras_2),
            "distribuicao_comprimento": {str(k): len_dist[k] for k in sorted(len_dist)},
        },
        "estatisticas_letras_total": calc_letter_stats(final_sorted, max_len=None),
        "estatisticas_letras_2_a_8": calc_letter_stats(final_sorted, max_len=8),
    }

    OUT_MANIFESTO.write_bytes((json.dumps(manifesto, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))

    print("=== MONTAGEM DO LEXICO FINAL ===")
    print(f"Nucleo (3+ linhagens):                  {len(nucleo)}")
    print(f"+ Candidatas alta novas:                +{len(alta_novas)} (sendo {len(alta_em_comp)} tambem no complemento)")
    print(f"+ Candidatas baixa & complemento novas: +{len(baixa_novas)}")
    print(f"+ Excecoes incluir novas:               +{manifesto['contribuicoes']['adicionadas_por_excecoes_incluir']} {sorted(ex_inc)}")
    print(f"- Excecoes excluir efetivas:            -{manifesto['contribuicoes']['removidas_por_excecoes_excluir']} {sorted(ex_exc)}")
    print(f"= Total final (wordlist_ptbr.txt):      {len(final_sorted)}")
    print(f"  SHA-256: {manifesto['saida']['sha256']}")
    print(f"  Palavras de 2 letras: {len(palavras_2)} (detalhes em lexico/final/palavras_2_letras.tsv)")
    print(f"  Com ç: {com_cedilha} | Com k/w/y: {com_kwy} | min/max: {min(len_dist)}/{max(len_dist)}")


if __name__ == "__main__":
    main()
