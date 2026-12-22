"""Normalizacao e validacao de listas de palavras conforme o contrato do mod.

Formato do contrato (specs/00 Contrato comum.md):
- UTF-8 sem BOM, quebras de linha LF.
- Uma palavra por linha, minusculas, ordenada, sem duplicatas.
- Alfabeto permitido: a-z e ç. Acentos removidos, ç preservado.
- Comprimento minimo 2.
- Sem hifen, apostrofo, espaco, pontuacao ou digitos.
"""

from __future__ import annotations

import argparse
import pathlib
import re
import sys
from typing import Iterable

TABELA_ACENTOS = str.maketrans(
    {
        "á": "a",
        "à": "a",
        "â": "a",
        "ã": "a",
        "é": "e",
        "è": "e",
        "ê": "e",
        "í": "i",
        "ì": "i",
        "î": "i",
        "ó": "o",
        "ò": "o",
        "ô": "o",
        "õ": "o",
        "ú": "u",
        "ù": "u",
        "û": "u",
        "ü": "u",
        "ç": "ç",
    }
)

RE_VALIDA = re.compile(r"^[a-zç]{2,}$")
RE_ALFABETO_BASICO = re.compile(r"^[a-zç]+$")


def remover_acentos_preservando_cedilha(texto: str) -> str:
    return texto.lower().translate(TABELA_ACENTOS)


def normalizar_palavra(
    bruta: str, *, rejeitar_maiusculas: bool = True
) -> tuple[str | None, str]:
    """Normaliza uma forma bruta para o formato do contrato.

    Retorna (palavra_normalizada, motivo). Quando aceita, motivo == 'ok'.
    """
    s = bruta.strip()
    if not s:
        return None, "vazia"
    if any(ch.isspace() for ch in s):
        return None, "espaco"
    if "-" in s:
        return None, "hifen"
    if "'" in s or "’" in s:
        return None, "apostrofo"
    if any(ch.isdigit() for ch in s):
        return None, "digito"
    if "." in s:
        return None, "ponto"
    if rejeitar_maiusculas and any(ch.isupper() for ch in s):
        return None, "maiuscula_ou_sigla"

    norm = remover_acentos_preservando_cedilha(s)
    if not RE_ALFABETO_BASICO.match(norm):
        return None, "caractere_invalido"
    if len(norm) < 2:
        return None, "menor_que_2"
    return norm, "ok"


def salvar_lista_contrato(palavras: Iterable[str], destino: pathlib.Path) -> int:
    ordenadas = sorted(set(palavras))
    destino.parent.mkdir(parents=True, exist_ok=True)
    conteudo = "\n".join(ordenadas) + ("\n" if ordenadas else "")
    destino.write_bytes(conteudo.encode("utf-8"))
    return len(ordenadas)


def validar_arquivo_contrato(caminho: pathlib.Path) -> dict[str, object]:
    """Executa todas as checagens do contrato sobre um arquivo de wordlist."""
    erros: list[str] = []
    if not caminho.exists():
        return {"arquivo": str(caminho), "valido": False, "erros": ["arquivo inexistente"]}

    raw = caminho.read_bytes()
    tem_bom = raw.startswith(b"\xef\xbb\xbf")
    if tem_bom:
        erros.append("contem BOM UTF-8")

    tem_cr = b"\r" in raw
    if tem_cr:
        erros.append("contem quebras CR/CRLF (esperado LF)")

    try:
        texto = raw.decode("utf-8")
    except UnicodeDecodeError as exc:
        return {
            "arquivo": str(caminho),
            "valido": False,
            "erros": [f"UTF-8 invalido: {exc}"],
        }

    if texto and not texto.endswith("\n"):
        erros.append("nao termina com LF")

    linhas = texto.splitlines()
    total = len(linhas)

    invalidas: list[str] = []
    menor_2 = 0
    for w in linhas:
        if not RE_VALIDA.match(w):
            if len(w) < 2:
                menor_2 += 1
            if len(invalidas) < 20:
                invalidas.append(w)

    if invalidas:
        erros.append(
            f"linhas fora do padrao ^[a-zç]{{2,}}$ (exemplos: {invalidas[:10]}; <2 letras: {menor_2})"
        )

    unicas = len(set(linhas))
    duplicatas = total - unicas
    if duplicatas > 0:
        erros.append(f"{duplicatas} duplicatas encontradas")

    ordenada = all(linhas[i] < linhas[i + 1] for i in range(len(linhas) - 1))
    if not ordenada and duplicatas == 0:
        erros.append("nao esta em ordem lexicografica estrita (UTF-8/Unicode)")

    return {
        "arquivo": str(caminho),
        "valido": len(erros) == 0,
        "total_palavras": total,
        "unicas": unicas,
        "duplicatas": duplicatas,
        "tem_bom": tem_bom,
        "tem_cr": tem_cr,
        "ordenada": ordenada,
        "min_len": min((len(w) for w in linhas), default=0),
        "max_len": max((len(w) for w in linhas), default=0),
        "com_cedilha": sum(1 for w in linhas if "ç" in w),
        "erros": erros,
    }


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="Validador do contrato de wordlist PT-BR.")
    parser.add_argument("arquivos", nargs="+", type=pathlib.Path)
    args = parser.parse_args()

    ok_geral = True
    for arq in args.arquivos:
        res = validar_arquivo_contrato(arq)
        status = "OK" if res["valido"] else "FALHOU"
        print(
            f"[{status}] {arq.name}: {res.get('total_palavras', 0):,} palavras "
            f"(min={res.get('min_len', 0)}, max={res.get('max_len', 0)}, "
            f"com_ç={res.get('com_cedilha', 0):,}, bom={res.get('tem_bom')}, "
            f"cr={res.get('tem_cr')}, dup={res.get('duplicatas')}, ord={res.get('ordenada')})"
        )
        for err in res.get("erros", []):
            print(f"   ERRO: {err}")
        if not res["valido"]:
            ok_geral = False
    return 0 if ok_geral else 1


if __name__ == "__main__":
    raise SystemExit(main())
