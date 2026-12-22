# Licenças das fontes e imagens do mod

Registro de origem, versão, hash SHA-256 e licença de todos os arquivos de fonte e imagem usados em `mod/fontes/`. Nenhum arquivo extraído do jogo OMG Words é incluído nesta pasta.

## 1. Jersey 10 Regular (fonte pixel para acentos PT-BR)

| Campo | Valor |
|---|---|
| Arquivo | `mod/fontes/Jersey10-Regular.ttf` |
| Autoria | Sarah Cadigan-Fried / The Soft Type Project Authors |
| Versão (tabela `name` do TTF) | `Version 1.001; ttfautohint (v1.8.4.7-5d5b)` |
| Licença | SIL Open Font License, Version 1.1 (`mod/fontes/OFL-Jersey10.txt`) |
| Repositório oficial (upstream) | `https://github.com/scfried/soft-type-jersey` |
| Fonte do download | `https://raw.githubusercontent.com/google/fonts/main/ofl/jersey10/Jersey10-Regular.ttf` |
| Texto da licença baixado de | `https://raw.githubusercontent.com/google/fonts/main/ofl/jersey10/OFL.txt` |
| SHA-256 (`Jersey10-Regular.ttf`) | `DB9CBD091617048A145D249DAA2B815FE7083BE6AB66AC26626E21A4E01C3E82` |
| SHA-256 (`OFL-Jersey10.txt`) | `436D5836064CEC796C7DDDE6FB4FAEABDB6F2F17443A24A30D0C38B75D13F922` |
| Derivados gerados pelo mod | `mod/fontes/fallback_pixel_ptbr.png` e `mod/fontes/fallback_pixel_ptbr.json` (atlas bitmap 1-bit rasterizado por `mod/fontes/scripts/gerar_fontes.py`, mantendo a licença SIL OFL 1.1 e sem usar nome reservado) |

## 2. Peça Ç em pixel art (`peca_C_cedilha.png`)

| Campo | Valor |
|---|---|
| Arquivo | `mod/fontes/peca_C_cedilha.png` |
| Origem | Desenho original em pixel art 32x32 gerado proceduralmente pelo script `mod/fontes/scripts/gerar_fontes.py` deste projeto (nenhum pixel copiado dos assets do jogo; apenas proporções geométricas compatíveis com o estilo do tabuleiro) |
| Versão | 1.0 (2026-12-18) |
| Licença | CC0 1.0 Universal (domínio público) |

## 3. Fontes avaliadas e descartadas (não distribuídas)

Todas baixadas de `github.com/google/fonts` ou `github.com/eifetx/Pixelify-Sans` sob licença SIL OFL 1.1 apenas para comparação visual:

- **VT323 Regular** (`https://github.com/google/fonts/tree/main/ofl/vt323`, SIL OFL 1.1): traço de 1 px fino demais em comparação com os 2 px da `VCRosdNEUE`.
- **Jersey 15 Regular** (`https://github.com/google/fonts/tree/main/ofl/jersey15`, SIL OFL 1.1): bom encaixe, mas minúsculas 1 px mais baixas e mais estreitas que `Jersey 10` em 20 px.
- **Pixelify Sans Regular / Medium / Bold** (`https://github.com/eifetx/Pixelify-Sans`, SIL OFL 1.1): traço mais fino nos pesos Regular/Medium e til achatado no peso Bold.
