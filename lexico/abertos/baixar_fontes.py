"""Baixa fontes abertas de vocabulario PT-BR para dados/terceiros/<fonte>/.

Trata todos os arquivos baixados como dados nao confiaveis: nunca executa nada.
Registra URL, versao/commit, data de acesso e SHA-256 em
dados/terceiros/manifesto_downloads.json.
"""

from __future__ import annotations

import datetime
import hashlib
import json
import pathlib
import urllib.parse
import urllib.request

RAIZ = pathlib.Path(__file__).resolve().parents[2]
DESTINO = RAIZ / "dados" / "terceiros"

FONTES = {
    "vero_libreoffice": {
        "origem": "https://github.com/LibreOffice/dictionaries/tree/master/pt_BR",
        "versao_ou_commit": "3.3.0 (commit 1e848fbddd7fd8e03fb696ecc03ee1068fab141c em pt_BR)",
        "arquivos": [
            (
                "pt_BR.dic",
                "https://raw.githubusercontent.com/LibreOffice/dictionaries/1e848fbddd7fd8e03fb696ecc03ee1068fab141c/pt_BR/pt_BR.dic",
            ),
            (
                "pt_BR.aff",
                "https://raw.githubusercontent.com/LibreOffice/dictionaries/1e848fbddd7fd8e03fb696ecc03ee1068fab141c/pt_BR/pt_BR.aff",
            ),
            (
                "README_pt_BR.txt",
                "https://raw.githubusercontent.com/LibreOffice/dictionaries/1e848fbddd7fd8e03fb696ecc03ee1068fab141c/pt_BR/README_pt_BR.txt",
            ),
            (
                "README_en.txt",
                "https://raw.githubusercontent.com/LibreOffice/dictionaries/1e848fbddd7fd8e03fb696ecc03ee1068fab141c/pt_BR/README_en.txt",
            ),
            (
                "description.xml",
                "https://raw.githubusercontent.com/LibreOffice/dictionaries/1e848fbddd7fd8e03fb696ecc03ee1068fab141c/pt_BR/description.xml",
            ),
        ],
    },
    "fserb_pt_br": {
        "origem": "https://github.com/fserb/pt-br",
        "versao_ou_commit": "commit 93ba2a6f3b2f85262fba72df09d448c6bb2fa50a (2025-08-08)",
        "arquivos": [
            (
                "LICENSE",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/LICENSE",
            ),
            (
                "README.md",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/README.md",
            ),
            (
                "lexico",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/lexico",
            ),
            (
                "conjugacoes",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/"
                + urllib.parse.quote("conjugações"),
            ),
            (
                "icf",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/icf",
            ),
            (
                "listas_verbos",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/verbos",
            ),
            (
                "listas_negativas",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/negativas",
            ),
            (
                "listas_estados_br",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/estados-br",
            ),
            (
                "listas_municipios_br",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/municipios-br",
            ),
            (
                "listas_paises",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/paises",
            ),
            (
                "listas_continentes",
                "https://raw.githubusercontent.com/fserb/pt-br/93ba2a6f3b2f85262fba72df09d448c6bb2fa50a/listas/continentes",
            ),
        ],
    },
    "pythonprobr_palavras": {
        "origem": "https://github.com/pythonprobr/palavras",
        "versao_ou_commit": "commit 775e1c656d5a5654788d096042905e23c527a3f2 (2019-07-16)",
        "arquivos": [
            (
                "LICENSE",
                "https://raw.githubusercontent.com/pythonprobr/palavras/775e1c656d5a5654788d096042905e23c527a3f2/LICENSE",
            ),
            (
                "README.md",
                "https://raw.githubusercontent.com/pythonprobr/palavras/775e1c656d5a5654788d096042905e23c527a3f2/README.md",
            ),
            (
                "palavras.txt",
                "https://raw.githubusercontent.com/pythonprobr/palavras/775e1c656d5a5654788d096042905e23c527a3f2/palavras.txt",
            ),
        ],
    },
    "ime_usp_br_utf8": {
        "origem": "https://www.ime.usp.br/~pf/dicios/",
        "versao_ou_commit": "br-utf8.txt (pagina IME-USP acessada em 2026-12-18)",
        "arquivos": [
            ("index.html", "https://www.ime.usp.br/~pf/dicios/index.html"),
            ("br-utf8.txt", "https://www.ime.usp.br/~pf/dicios/br-utf8.txt"),
        ],
    },
    "aspell_pt_br": {
        "origem": "https://ftp.gnu.org/gnu/aspell/dict/pt_BR/",
        "versao_ou_commit": "aspell6-pt_BR-20131030-12-0",
        "arquivos": [
            (
                "aspell6-pt_BR-20131030-12-0.tar.bz2",
                "https://ftp.gnu.org/gnu/aspell/dict/pt_BR/aspell6-pt_BR-20131030-12-0.tar.bz2",
            ),
        ],
    },
    "morphobr": {
        "origem": "https://github.com/LR-POR/MorphoBr",
        "versao_ou_commit": "release v2026.11 (commit ccd83dbaf6e10c572a085394086388581da0561f)",
        "arquivos": [
            (
                "LICENSE",
                "https://raw.githubusercontent.com/LR-POR/MorphoBr/ccd83dbaf6e10c572a085394086388581da0561f/LICENSE",
            ),
            (
                "README.md",
                "https://raw.githubusercontent.com/LR-POR/MorphoBr/ccd83dbaf6e10c572a085394086388581da0561f/README.md",
            ),
            (
                "TAGSET.org",
                "https://raw.githubusercontent.com/LR-POR/MorphoBr/ccd83dbaf6e10c572a085394086388581da0561f/TAGSET.org",
            ),
            (
                "morphobr.tsv.gz",
                "https://github.com/LR-POR/MorphoBr/releases/download/v2026.11/morphobr.tsv.gz",
            ),
        ],
    },
    "jfoclpf_words_pt": {
        "origem": "https://github.com/jfoclpf/words-pt",
        "versao_ou_commit": "1.0.24 (commit cced78e688777b6a6dfe074edc96735f11ea2098)",
        "arquivos": [
            (
                "LICENSE",
                "https://raw.githubusercontent.com/jfoclpf/words-pt/cced78e688777b6a6dfe074edc96735f11ea2098/LICENSE",
            ),
            (
                "readme.md",
                "https://raw.githubusercontent.com/jfoclpf/words-pt/cced78e688777b6a6dfe074edc96735f11ea2098/readme.md",
            ),
            (
                "wordsList.zip",
                "https://raw.githubusercontent.com/jfoclpf/words-pt/cced78e688777b6a6dfe074edc96735f11ea2098/wordsList.zip",
            ),
        ],
    },
}


def baixar(url: str, destino: pathlib.Path) -> tuple[int, str]:
    destino.parent.mkdir(parents=True, exist_ok=True)
    req = urllib.request.Request(
        url,
        headers={"User-Agent": "omgwords-mod-ptbr/1.0 (pesquisa lexicografica)"},
    )
    h = hashlib.sha256()
    tamanho = 0
    with urllib.request.urlopen(req, timeout=120) as resp, open(destino, "wb") as out:
        while True:
            bloco = resp.read(1024 * 64)
            if not bloco:
                break
            out.write(bloco)
            h.update(bloco)
            tamanho += len(bloco)
    return tamanho, h.hexdigest()


def main() -> None:
    DESTINO.mkdir(parents=True, exist_ok=True)
    manifesto: dict[str, object] = {
        "data_acesso_iso": datetime.datetime.now(datetime.timezone.utc)
        .astimezone()
        .isoformat(timespec="seconds"),
        "fontes": {},
    }

    for nome_fonte, cfg in FONTES.items():
        pasta = DESTINO / nome_fonte
        pasta.mkdir(parents=True, exist_ok=True)
        reg_fonte = {
            "origem": cfg["origem"],
            "versao_ou_commit": cfg["versao_ou_commit"],
            "arquivos": {},
        }
        print(f"=== Baixando {nome_fonte} ===")
        for nome_arq, url in cfg["arquivos"]:
            alvo = pasta / nome_arq
            if alvo.exists() and alvo.stat().st_size > 0:
                dados = alvo.read_bytes()
                tam = len(dados)
                sha = hashlib.sha256(dados).hexdigest()
                print(f"  [cache] {nome_arq} ({tam:,} bytes)")
            else:
                tam, sha = baixar(url, alvo)
                print(f"  [ok]    {nome_arq} ({tam:,} bytes)")
            reg_fonte["arquivos"][nome_arq] = {
                "url": url,
                "tamanho_bytes": tam,
                "sha256": sha,
            }
        manifesto["fontes"][nome_fonte] = reg_fonte

    arq_manifesto = DESTINO / "manifesto_downloads.json"
    arq_manifesto.write_text(
        json.dumps(manifesto, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"\nManifesto salvo em: {arq_manifesto}")


if __name__ == "__main__":
    main()
