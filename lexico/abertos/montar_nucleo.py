"""Combina as fontes abertas em nucleo.txt e complemento.txt.

Uso: python -I montar_nucleo.py   (executar dentro de lexico/abertos/)

Regras (decisoes nossas, ver docs/05):
- 5 linhagens independentes. Fontes derivadas da mesma base contam uma vez:
  L1 = LibreOffice/Vero + Aspell + pythonprobr (mesma base Hunspell/Vero)
  L2 = IME-USP
  L3 = MorphoBr sem diminutivos, mais os diminutivos que tambem estao em L2, L4 ou L5
  L4 = fserb lexico (sem ICF e sem conjugacoes geradas)
  L5 = jfoclpf words-pt (base da Univ. do Minho, mistura PT-PT)
- Filtros previos: formas "-mo" espurias (ver filtro_mo), sem vogal,
  tres letras iguais seguidas, comprimento maximo 20.
- Exclusoes manuais (EXCLUIR_MANUAL): "brasil" (nome proprio que existe em minuscula
  como substantivo raro) e 2 letras que sao abreviaturas ou prefixos, nao palavras.
- nucleo = presente em >= 3 linhagens. complemento = exatamente 2 linhagens.
  Palavras presentes em uma unica linhagem sao descartadas.
"""
import collections
import hashlib
import json
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from normalizar import salvar_lista_contrato, validar_arquivo_contrato

AQUI = pathlib.Path(__file__).resolve().parent
F = AQUI / 'fontes'
RE_SEM_VOGAL = re.compile(r'^[^aeiou]+$')
RE_TRIPLA = re.compile(r'(.)\1\1')
MAX_LEN = 20
EXCLUIR_MANUAL = {'brasil', 'id', 'in', 'is', 'es', 'ex', 'oc', 'ue'}


def ler(nome):
    return set((F / (nome + '.txt')).read_text(encoding='utf-8').split('\n')) - {''}


def main():
    lin = {
        'L1': ler('vero_libreoffice') | ler('aspell_pt_br') | ler('pythonprobr_palavras'),
        'L2': ler('ime_usp_br_utf8'),
        'L3': ler('morphobr_sem_dim'),
        'L4': ler('fserb_pt_br'),
        'L5': ler('jfoclpf_words_pt'),
    }
    # Diminutivos do MorphoBr so contam se uma lista curada tambem os traz.
    lin['L3'] |= ler('morphobr_completo') & (lin['L2'] | lin['L4'] | lin['L5'])
    uniao = set().union(*lin.values())
    stats = collections.OrderedDict()
    stats['uniao_bruta'] = len(uniao)
    stats['por_linhagem'] = {k: len(v) for k, v in lin.items()}

    descarte = collections.Counter()
    manter = set()
    for w in uniao:
        if w in EXCLUIR_MANUAL:
            descarte['exclusao_manual'] += 1
            continue
        if len(w) > MAX_LEN:
            descarte['mais_de_%d_letras' % MAX_LEN] += 1
            continue
        if RE_SEM_VOGAL.match(w):
            descarte['sem_vogal'] += 1
            continue
        if RE_TRIPLA.search(w):
            descarte['tres_letras_iguais'] += 1
            continue
        # filtro_mo: formas verbais "-mos" sem o s (vem de "-mos-" + clitico)
        if w.endswith('mo') and (w + 's') in uniao:
            ok = (w in lin['L4']) or (w in lin['L5']) or (
                w.endswith(('ismo', 'issimo')) and sum(w in s for s in lin.values()) >= 2)
            if not ok:
                descarte['forma_mo_espuria'] += 1
                continue
        manter.add(w)
    stats['descartes_previos'] = dict(descarte)
    stats['apos_filtros'] = len(manter)

    nucleo, compl = [], []
    pares = collections.Counter()
    for w in manter:
        k = tuple(n for n, s in lin.items() if w in s)
        if len(k) >= 3:
            nucleo.append(w)
        elif len(k) == 2:
            compl.append(w)
            pares['+'.join(k)] += 1
    stats['nucleo'] = len(nucleo)
    stats['complemento'] = len(compl)
    stats['complemento_por_par'] = dict(pares)
    stats['linhagem_unica_ignorada'] = len([w for w in manter if sum(w in s for s in lin.values()) == 1])

    n = salvar_lista_contrato(nucleo, AQUI / 'nucleo.txt')
    c = salvar_lista_contrato(compl, AQUI / 'complemento.txt')
    assert (n, c) == (len(nucleo), len(compl))
    # linhagens por palavra do nucleo (para auditoria)
    cont = collections.Counter(sum(w in s for s in lin.values()) for w in nucleo)
    stats['nucleo_por_numero_de_linhagens'] = dict(cont)
    for nome in ('nucleo', 'complemento'):
        b = (AQUI / (nome + '.txt')).read_bytes()
        stats['sha256_' + nome] = hashlib.sha256(b).hexdigest()
        stats['validacao_' + nome] = validar_arquivo_contrato(AQUI / (nome + '.txt'))
    (AQUI / 'resumo_montagem.json').write_text(
        json.dumps(stats, ensure_ascii=False, indent=2), encoding='utf-8', newline='\n')
    print(json.dumps({k: v for k, v in stats.items() if not k.startswith('validacao')}, ensure_ascii=False, indent=1))


if __name__ == '__main__':
    main()
