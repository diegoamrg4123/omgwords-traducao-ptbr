# OMG Words em português do Brasil

Tradução não oficial de [OMG Words](https://store.steampowered.com/app/2884080/OMG_Words/) que também adapta o jogo de palavras: você joga com palavras em português.

![Menu do jogo em português](docs/menu.png)

## O que muda

- Menus, itens, desafios e descrições em português
- Dicionário com 464.268 palavras
- Peça Ç, sem K, W e Y, com pontos e quantidade de letras ajustados
- Acentos são ignorados: AVIÃO se escreve AVIAO. O Ç vale como letra própria
- Peças duplas adaptadas (LH, NH, CH, RR, QU e outras) e tutorial em português
- Cópia automática dos saves ao abrir o jogo

## Instalar

1. Baixe **`OmgWords-PTBR-Completo-0.3.2.zip`** na [página de downloads](https://github.com/diegoamrg4123/omgwords-traducao-ptbr/releases/latest).
2. Com o jogo fechado, abra a pasta dele: na Steam, botão direito em OMG Words > **Gerenciar > Explorar arquivos locais**.
3. Extraia todo o conteúdo do zip nessa pasta, ao lado de `OMG Words.exe`.
4. Abra o jogo pela Steam.

Nenhum arquivo original é substituído. O zip já traz o [BepInEx](https://github.com/BepInEx/BepInEx), que carrega o mod.

**Linux e Steam Deck (Proton):** faça o mesmo e cole em Propriedades > Geral > Opções de inicialização:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

**Já usa BepInEx 5?** Baixe `OmgWordsPtBr-0.3.2.zip` e extraia em `BepInEx/plugins`.

**Atualizar:** extraia o zip novo por cima. **Desinstalar:** apague a pasta `BepInEx` e os arquivos `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` e `LEIA-ME-PTBR.txt`. Se usa outros mods, apague só `BepInEx/plugins/OmgWordsPtBr`.

## Antes de instalar

- Termine a partida em andamento: letras e dicionário mudam.
- Feito para a versão 1.14 do jogo (build 18172606). Uma atualização do jogo pode exigir uma versão nova do mod.
- O dicionário junta listas abertas e pode ter palavras estranhas ou faltando. Avise em [Issues](https://github.com/diegoamrg4123/omgwords-traducao-ptbr/issues).

## Uso de IA

A maior parte do código e da tradução foi feita com ferramentas de IA, com direção e testes no jogo por mim.

## Compilar

Requer o jogo instalado, .NET SDK 10, Python 3 e os arquivos do BepInEx 5.

```
dotnet build mod/plugin -c Release -p:BepInExCoreDir=<pasta BepInEx/core> -p:OmgWordsManagedDir=<pasta OMG Words_Data/Managed>
python scripts/empacotar_mod.py --completo
```

## Licenças

Código: [MIT](LICENSE). Dicionário: GPL v3, com [créditos das fontes](licencas/DICIONARIO.md). Fonte Jersey 10: SIL OFL 1.1. Componentes incluídos no zip: [lista](licencas/COMPONENTES.md).

OMG Words pertence ao seu desenvolvedor. Este projeto não é oficial, não tem vínculo com ele e não inclui os arquivos do jogo.

---

**English:** unofficial Brazilian Portuguese translation of OMG Words, including a Portuguese dictionary and letter set. Extract the full zip into the game folder and launch the game.
