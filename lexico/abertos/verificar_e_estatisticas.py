"""Gera estatisticas_letras.json e verifica a lista de controle.

Uso: python -I verificar_e_estatisticas.py (dentro de lexico/abertos/)
Estatisticas sobre o NUCLEO e sobre NUCLEO+COMPLEMENTO.
"""
import collections
import hashlib
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from normalizar import validar_arquivo_contrato

AQUI = pathlib.Path(__file__).resolve().parent

# Lista de controle (formato do contrato: sem acento, c-cedilha preservado)
CONTROLE = """casa casas fazer fiz fizemos fizeram faco fazemos fazia fazendo feito coracao coracoes pao paes voce ele ela
nos eles elas e a o ou ja ha de do da em um uma uns umas com sem por para como mas se que mais muito pouco tudo nada
algo alguem ninguem cada todo toda todos todas agua fogo terra ar vento chuva sol lua estrela ceu mar rio montanha
arvore flor fruta maca banana laranja uva abacaxi carro rua cidade pais mundo vida morte amor odio amigo amiga
familia mae pai filho filha irmao irma avo menino menina homem mulher crianca criancas pessoa pessoas gente
tempo dia noite hora semana mes ano ontem hoje amanha agora sempre nunca nao sim talvez obrigado obrigada
bom boa bons boas mau ruim grande pequeno pequena novo velho alto baixo longo curto forte fraco rapido lento
comer comeu comemos beber dormir acordar andar correr pular falar falou falamos ler escrever escreveu estudar
trabalhar jogar jogamos brincar cantar dancar amar gostar querer quero queremos poder posso podemos saber sei
sabemos ir vou vamos fui foram ser sou somos era foi seremos estar estou estamos esta estao tinha tenho temos
ter ver vi vimos viu dar dei demos dizer disse dissemos vir vim vieram pôr pus pusemos trazer trouxe
livro livros palavra palavras letra letras jogo jogos escola professor professora aluno aluna
cabeca mao maos pe pes olho olhos boca nariz orelha braco perna coracao
cachorro gato passaro peixe cavalo vaca porco galinha leao tigre macaco elefante
verde azul vermelho amarelo preto branco rosa roxo cinza
cafe leite arroz feijao carne queijo pizza bolo doce sal acucar
trabalho dinheiro preco loja mercado banco
alegria tristeza medo raiva saudade esperanca
aviao onibus trem barco bicicleta
quatro cinco seis sete oito nove dez cem mil""".split()
# Observacao: "pôr" acima vira "por" depois da normalizacao
NOMES = """maria brasil joao jose pedro paulo ana carlos sao paulo rio brasilia portugal lisboa
europa africa asia google amazon microsoft deus jesus santos silva souza pereira""".split()
# 'rio','paulo' etc podem ser palavras comuns; so interessa o resultado por nome
NOMES_PRECISAM_AUSENTES = ['maria', 'brasil', 'joao', 'jose', 'pedro', 'ana', 'carlos', 'brasilia', 'portugal', 'lisboa',
                           'europa', 'google', 'amazon', 'microsoft', 'jesus', 'silva', 'souza', 'pereira']


def norm(w):
    return w.replace('ô', 'o')


def carregar(nome):
    return (AQUI / nome).read_text(encoding='utf-8').split('\n')[:-1]


def estat(palavras):
    por_palavra = collections.Counter()   # em quantas palavras a letra aparece
    por_ocorr = collections.Counter()     # total de ocorrencias
    inicial = collections.Counter()
    final = collections.Counter()
    comp = collections.Counter()
    for w in palavras:
        comp[len(w)] += 1
        por_ocorr.update(w)
        por_palavra.update(set(w))
        inicial[w[0]] += 1
        final[w[-1]] += 1
    total_ocorr = sum(por_ocorr.values())
    letras = sorted(por_ocorr, key=lambda x: (x == 'ç', x))
    tab = {}
    for l in letras:
        tab[l] = {
            'ocorrencias': por_ocorr[l],
            'pct_ocorrencias': round(100 * por_ocorr[l] / total_ocorr, 4),
            'palavras_com_a_letra': por_palavra[l],
            'pct_palavras': round(100 * por_palavra[l] / len(palavras), 4),
            'como_inicial': inicial[l],
            'como_final': final[l],
        }
    # proporcao por 100 pecas baseada nas ocorrencias
    sugestao = {l.upper(): round(100 * por_ocorr[l] / total_ocorr, 2) for l in letras}
    return {
        'total_palavras': len(palavras),
        'total_letras': total_ocorr,
        'letras': tab,
        'percentual_por_ocorrencia_maiusculas': sugestao,
        'distribuicao_comprimento': {str(k): comp[k] for k in sorted(comp)},
        'comprimento_medio': round(total_ocorr / len(palavras), 4),
        'palavras_2_letras_total': comp[2],
        'palavras_3_letras_total': comp[3],
    }


def main():
    nuc = carregar('nucleo.txt')
    comp = carregar('complemento.txt')
    conj_nuc = set(nuc)
    conj_all = conj_nuc | set(comp)
    saida = {
        'versao': 1,
        'fonte': 'lexico/abertos/nucleo.txt e complemento.txt (docs/05)',
        'obs': 'Todas as palavras ja sem acento (ç preservado). Contagens por script.',
        'nucleo': estat(nuc),
        'nucleo_mais_complemento': estat(sorted(conj_all)),
    }
    # listas de 2 e 3 letras (nucleo); 2 e 3 letras (complemento separado)
    saida['nucleo']['palavras_2_letras'] = [w for w in nuc if len(w) == 2]
    saida['nucleo']['palavras_3_letras_amostra_100_primeiras'] = [w for w in nuc if len(w) == 3][:100]
    saida['complemento_2_letras'] = [w for w in comp if len(w) == 2]
    # vogais: fracao do nucleo
    (AQUI / 'estatisticas_letras.json').write_text(
        json.dumps(saida, ensure_ascii=False, indent=1), encoding='utf-8', newline='\n')

    # lista de controle
    corr = {'coracao': 'coraçao', 'coracoes': 'coraçoes', 'crianca': 'criança', 'criancas': 'crianças', 'dancar': 'dançar',
            'esperanca': 'esperança', 'faco': 'faço', 'preco': 'preço', 'acucar': 'açucar', 'cabeca': 'cabeça'}
    ctrl = sorted({corr.get(norm(w), norm(w)) for w in CONTROLE if len(w) > 1})
    falta_nuc = [w for w in ctrl if w not in conj_nuc]
    falta_all = [w for w in ctrl if w not in conj_all]
    print('controle: total', len(ctrl), 'ausentes do nucleo', len(falta_nuc), falta_nuc,
          '| ausentes de nucleo+complemento', len(falta_all), falta_all)
    pres = {w: ('nucleo' if w in conj_nuc else 'complemento' if w in conj_all else 'ausente') for w in NOMES_PRECISAM_AUSENTES}
    print('nomes proprios', pres)
    print('nomes proprios presentes:', [w for w, v in pres.items() if v != 'ausente'])
    print('2 letras nucleo', len(saida['nucleo']['palavras_2_letras']), saida['nucleo']['palavras_2_letras'])
    print('2 letras complemento', len(saida['complemento_2_letras']), saida['complemento_2_letras'])
    print('3 letras nucleo', saida['nucleo']['palavras_3_letras_total'], '| nucleo+compl', saida['nucleo_mais_complemento']['palavras_3_letras_total'])
    print('comprimento nucleo', saida['nucleo']['distribuicao_comprimento'])
    print('pct ocorrencias nucleo', {k.upper(): v['pct_ocorrencias'] for k, v in saida['nucleo']['letras'].items()})
    print('pct palavras nucleo', {k.upper(): v['pct_palavras'] for k, v in saida['nucleo']['letras'].items()})
    for nome in ('nucleo.txt', 'complemento.txt'):
        r = validar_arquivo_contrato(AQUI / nome)
        print(nome, 'valido' if r['valido'] else 'INVALIDO', r)
    print('sha256 estatisticas', hashlib.sha256((AQUI / 'estatisticas_letras.json').read_bytes()).hexdigest())


if __name__ == '__main__':
    main()
