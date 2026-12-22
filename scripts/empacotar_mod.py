#!/usr/bin/env python3
"""Empacota o plugin BepInEx OmgWordsPtBr, mod/dados/ e as licencas das fontes.

Uso:
  python -I scripts/empacotar_mod.py [--build] [--sem-zip] [--saida PASTA] [--zip ARQUIVO.zip] [--completo]

Saidas (padrao):
  artefatos/pacotes/OmgWordsPtBr/                  pasta pronta para BepInEx/plugins/
  artefatos/pacotes/OmgWordsPtBr-<versao>.zip      mesmo conteudo dentro da pasta OmgWordsPtBr/, caminhos com "/"

Conteudo: OmgWordsPtBr.dll, dados/ (de mod/dados), licencas/LICENCAS.md e licencas/OFL-Jersey10.txt
(a licenca OFL exige acompanhar a fonte Jersey 10 embutida na DLL) e manifesto_pacote.json.
Nunca entra DLL do jogo nem do BepInEx. A versao vem do <Version> do csproj.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path


RAIZ_PROJETO = Path(__file__).resolve().parent.parent
PASTA_PLUGIN = RAIZ_PROJETO / "mod" / "plugin"
CSPROJ_PLUGIN = PASTA_PLUGIN / "OmgWordsPtBr.csproj"
DLL_RELEASE = PASTA_PLUGIN / "bin" / "Release" / "netstandard2.1" / "OmgWordsPtBr.dll"
PASTA_DADOS_ORIGEM = RAIZ_PROJETO / "mod" / "dados"
PASTA_FONTES_ORIGEM = RAIZ_PROJETO / "mod" / "fontes"
LICENCAS_OBRIGATORIAS = ("LICENCAS.md", "OFL-Jersey10.txt")
PASTA_LICENCAS_GERAIS = RAIZ_PROJETO / "licencas"
LEIAME = RAIZ_PROJETO / "LEIA-ME-PTBR.txt"
BEPINEX_ZIP = "BepInEx_win_x64_5.4.23.6.zip"
BEPINEX_URL = f"https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/{BEPINEX_ZIP}"
BEPINEX_SHA256 = "6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755"
PASTA_PACOTES = RAIZ_PROJETO / "artefatos" / "pacotes"
PASTA_SAIDA_PADRAO = PASTA_PACOTES / "OmgWordsPtBr"
NOME_PASTA_NO_ZIP = "OmgWordsPtBr"
# Data fixa nas entradas do zip: o mesmo conteudo gera sempre o mesmo zip.
DATA_ZIP = (2026, 12, 22, 0, 0, 0)


def sha256_arquivo(caminho: Path) -> str:
    h = hashlib.sha256()
    with caminho.open("rb") as f:
        for bloco in iter(lambda: f.read(65536), b""):
            h.update(bloco)
    return h.hexdigest()


def ler_versao(csproj: Path = CSPROJ_PLUGIN) -> str:
    m = re.search(r"<Version>\s*([^<\s]+)\s*</Version>", csproj.read_text(encoding="utf-8"))
    if not m:
        raise RuntimeError(f"<Version> nao encontrada em {csproj}")
    return m.group(1)


def encontrar_dotnet() -> Path:
    if os.name == "nt":
        local_app = os.environ.get("LOCALAPPDATA", "")
        candidato = Path(local_app) / "omgwords-mod-tools" / "dotnet" / "dotnet.exe"
    else:
        candidato = Path.home() / ".local" / "share" / "omgwords-mod-tools" / "dotnet" / "dotnet"
    if candidato.is_file():
        return candidato
    no_path = shutil.which("dotnet")
    if no_path:
        return Path(no_path)
    raise FileNotFoundError(f"dotnet SDK nao encontrado em {candidato} nem no PATH.")


def compilar_plugin() -> None:
    dotnet = encontrar_dotnet()
    cmd = [str(dotnet), "build", str(CSPROJ_PLUGIN), "-c", "Release"]
    print("Compilando plugin:", " ".join(cmd))
    res = subprocess.run(cmd, cwd=str(RAIZ_PROJETO), check=False)
    if res.returncode != 0:
        raise RuntimeError(f"dotnet build falhou com codigo {res.returncode}")


def dll_desatualizada() -> bool:
    """True se algum fonte do plugin for mais novo que a DLL (evita empacotar DLL velha)."""
    if not DLL_RELEASE.is_file():
        return True
    t_dll = DLL_RELEASE.stat().st_mtime
    fontes = [CSPROJ_PLUGIN, *PASTA_PLUGIN.glob("*.cs"), *(PASTA_PLUGIN / "Fontes").glob("*.cs")]
    return any(f.stat().st_mtime > t_dll for f in fontes if f.is_file())


def copiar_dados(origem: Path, destino: Path) -> list[Path]:
    destino.mkdir(parents=True, exist_ok=True)
    copiados: list[Path] = []
    if not origem.exists():
        return copiados

    for item in sorted(origem.rglob("*")):
        if item.is_dir():
            continue
        if item.suffix.lower() == ".dll":
            raise RuntimeError(f"DLL inesperada dentro de mod/dados/: {item}")
        rel = item.relative_to(origem)
        alvo = destino / rel
        alvo.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(item, alvo)
        copiados.append(alvo)
    return copiados


def copiar_licencas(origem: Path, destino: Path) -> list[Path]:
    faltando = [n for n in LICENCAS_OBRIGATORIAS if not (origem / n).is_file()]
    if faltando:
        raise FileNotFoundError(f"Licencas obrigatorias ausentes em {origem}: {faltando}")
    destino.mkdir(parents=True, exist_ok=True)
    copiados = []
    for nome in LICENCAS_OBRIGATORIAS:
        alvo = destino / nome
        shutil.copy2(origem / nome, alvo)
        copiados.append(alvo)
    return copiados


def montar_pacote(saida: Path, compilar: bool, dll: Path | None = None) -> dict:
    dll = dll or DLL_RELEASE
    if dll == DLL_RELEASE and (compilar or dll_desatualizada()):
        compilar_plugin()

    if not dll.is_file():
        raise FileNotFoundError(f"DLL compilada nao encontrada: {dll}")

    if saida.exists():
        shutil.rmtree(saida)
    saida.mkdir(parents=True, exist_ok=True)

    shutil.copy2(dll, saida / "OmgWordsPtBr.dll")
    copiar_dados(PASTA_DADOS_ORIGEM, saida / "dados")
    copiar_licencas(PASTA_FONTES_ORIGEM, saida / "licencas")
    for arq in sorted(PASTA_LICENCAS_GERAIS.iterdir()):
        shutil.copy2(arq, saida / "licencas" / arq.name)
    shutil.copy2(RAIZ_PROJETO / "LICENSE", saida / "licencas" / "MIT plugin.txt")

    # Validacao estrita: nenhuma DLL do jogo ou do BepInEx pode entrar no pacote.
    dlls_no_pacote = sorted(p.relative_to(saida).as_posix() for p in saida.rglob("*.dll"))
    if dlls_no_pacote != ["OmgWordsPtBr.dll"]:
        raise RuntimeError(f"Pacote contem DLLs inesperadas: {dlls_no_pacote}")

    arquivos_info = []
    total_bytes = 0
    for arq in sorted(p for p in saida.rglob("*") if p.is_file()):
        tam = arq.stat().st_size
        total_bytes += tam
        arquivos_info.append(
            {"caminho": arq.relative_to(saida).as_posix(), "bytes": tam, "sha256": sha256_arquivo(arq)}
        )

    wordlist_incluida = (saida / "dados" / "wordlist_ptbr.txt").is_file()
    manifesto = {
        "plugin": "OmgWordsPtBr",
        "versao": ler_versao(),
        "destino_bepinex": "BepInEx/plugins/OmgWordsPtBr/",
        "wordlist_incluida": wordlist_incluida,
        "total_arquivos": len(arquivos_info),
        "total_bytes": total_bytes,
        "dlls": dlls_no_pacote,
        "arquivos": arquivos_info,
    }
    (saida / "manifesto_pacote.json").write_text(
        json.dumps(manifesto, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    return manifesto


def gerar_zip(pasta: Path, destino_zip: Path) -> list[str]:
    """Zip com a pasta OmgWordsPtBr/ na raiz e separador "/" (exigido por unzip no Linux)."""
    destino_zip.parent.mkdir(parents=True, exist_ok=True)
    if destino_zip.exists():
        destino_zip.unlink()
    nomes: list[str] = []
    with zipfile.ZipFile(destino_zip, "w", compression=zipfile.ZIP_DEFLATED) as z:
        for arq in sorted(p for p in pasta.rglob("*") if p.is_file()):
            nome = f"{NOME_PASTA_NO_ZIP}/{arq.relative_to(pasta).as_posix()}"
            info = zipfile.ZipInfo(nome, DATA_ZIP)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            z.writestr(info, arq.read_bytes())
            nomes.append(nome)
    return nomes


def verificar_zip(caminho_zip: Path) -> list[str]:
    """Falha se houver barra invertida, caminho absoluto, '..' ou DLL alem da do mod."""
    with zipfile.ZipFile(caminho_zip) as z:
        nomes = z.namelist()
        if z.testzip() is not None:
            raise RuntimeError("zip corrompido")
    for n in nomes:
        if "\\" in n or n.startswith("/") or ".." in n.split("/"):
            raise RuntimeError(f"Caminho invalido no zip: {n!r}")
        if not n.startswith(NOME_PASTA_NO_ZIP + "/"):
            raise RuntimeError(f"Entrada fora de {NOME_PASTA_NO_ZIP}/: {n!r}")
    dlls = [n for n in nomes if n.lower().endswith(".dll")]
    if dlls != [f"{NOME_PASTA_NO_ZIP}/OmgWordsPtBr.dll"]:
        raise RuntimeError(f"DLLs inesperadas no zip: {dlls}")
    return nomes


def obter_bepinex(local: Path | None) -> bytes:
    """Zip oficial do BepInEx (arquivo local, cache ou download), sempre conferido por SHA-256."""
    cache = local or PASTA_PACOTES / BEPINEX_ZIP
    if not cache.is_file():
        if local:
            raise FileNotFoundError(local)
        cache.parent.mkdir(parents=True, exist_ok=True)
        with urllib.request.urlopen(BEPINEX_URL, timeout=120) as r:
            cache.write_bytes(r.read())
    dados = cache.read_bytes()
    if hashlib.sha256(dados).hexdigest() != BEPINEX_SHA256:
        raise RuntimeError(f"SHA-256 do BepInEx nao confere: {cache}")
    return dados


def gerar_zip_completo(pasta: Path, destino: Path, bepinex: Path | None) -> list[str]:
    """Zip para extrair direto na pasta do jogo: BepInEx oficial sem alteracao + plugin."""
    with zipfile.ZipFile(io.BytesIO(obter_bepinex(bepinex))) as origem:
        entradas = {n: origem.read(n) for n in origem.namelist() if not n.endswith("/")}
    for arq in sorted(p for p in pasta.rglob("*") if p.is_file()):
        entradas[f"BepInEx/plugins/{NOME_PASTA_NO_ZIP}/{arq.relative_to(pasta).as_posix()}"] = arq.read_bytes()
    entradas[LEIAME.name] = LEIAME.read_bytes()
    with zipfile.ZipFile(destino, "w", compression=zipfile.ZIP_DEFLATED) as z:
        for nome, dados in sorted(entradas.items()):
            info = zipfile.ZipInfo(nome, DATA_ZIP)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            z.writestr(info, dados)
    return sorted(entradas)


def empacotar(saida: Path, compilar: bool, destino_zip: Path | None, dll: Path | None = None) -> dict:
    manifesto = montar_pacote(saida, compilar, dll)
    if destino_zip is not None:
        gerar_zip(saida, destino_zip)
        manifesto["zip"] = {
            "caminho": destino_zip.name,
            "entradas": len(verificar_zip(destino_zip)),
            "sha256": sha256_arquivo(destino_zip),
        }
    return manifesto


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Empacota o mod OMG Words PT-BR.")
    parser.add_argument("--build", action="store_true", help="Executa dotnet build -c Release antes de empacotar.")
    parser.add_argument("--saida", type=Path, default=PASTA_SAIDA_PADRAO, help="Pasta de destino do pacote.")
    parser.add_argument("--zip", type=Path, default=None, help="Caminho do zip (padrao: artefatos/pacotes/OmgWordsPtBr-<versao>.zip).")
    parser.add_argument("--sem-zip", action="store_true", help="Nao gera o zip.")
    parser.add_argument("--dll", type=Path, default=None, help="Usa esta DLL em vez da compilada em Release (para testes).")
    parser.add_argument("--completo", action="store_true", help="Gera tambem o zip com BepInEx, para extrair na pasta do jogo.")
    parser.add_argument("--bepinex", type=Path, default=None, help="Zip local do BepInEx (padrao: baixa o oficial).")
    args = parser.parse_args(argv)

    destino_zip = None
    if not args.sem_zip:
        destino_zip = args.zip or (PASTA_PACOTES / f"OmgWordsPtBr-{ler_versao()}.zip")

    manifesto = empacotar(args.saida, args.build, destino_zip, args.dll)
    print(f"Pacote gerado em: {args.saida}")
    print(f"Versao: {manifesto['versao']}")
    print(f"DLLs no pacote: {manifesto['dlls']}")
    print(f"Arquivos empacotados (sem manifesto): {manifesto['total_arquivos']} ({manifesto['total_bytes']} bytes)")
    for item in manifesto["arquivos"]:
        print(f"  - {item['caminho']} ({item['bytes']} bytes) sha256={item['sha256'][:16]}...")
    if manifesto.get("wordlist_incluida"):
        print("Dicionario: dados/wordlist_ptbr.txt incluido no pacote.")
    else:
        print(
            "AVISO: mod/dados/wordlist_ptbr.txt nao encontrado; "
            "o pacote foi gerado sem o dicionario PT-BR final."
        )
    if "zip" in manifesto:
        print(f"Zip: {destino_zip} ({manifesto['zip']['entradas']} entradas, sha256={manifesto['zip']['sha256'][:16]}...)")
    if args.completo:
        completo = PASTA_PACOTES / f"OmgWords-PTBR-Completo-{manifesto['versao']}.zip"
        nomes = gerar_zip_completo(args.saida, completo, args.bepinex)
        print(f"Zip completo: {completo} ({len(nomes)} entradas, sha256={sha256_arquivo(completo)})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
