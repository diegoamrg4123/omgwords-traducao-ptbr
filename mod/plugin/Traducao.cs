using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Febucci.UI.Core;
using HarmonyLib;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;

namespace OmgWordsPtBr
{
    public sealed class EntradaPadraoJson
    {
        [JsonProperty("en")]
        public string En { get; set; }

        [JsonProperty("pt")]
        public string Pt { get; set; }

        [JsonProperty("contexto")]
        public string Contexto { get; set; }
    }

    public sealed class RegraPadraoCompilada
    {
        public string PadraoEn { get; set; }
        public string SubstituicaoPt { get; set; }
        public string Contexto { get; set; }
        public Regex Regex { get; set; }
        public string PrefixoLiteral { get; set; }
        public string AncoraLiteral { get; set; }

        public bool PassaFiltroRapido(string texto)
        {
            if (!string.IsNullOrEmpty(PrefixoLiteral) && !texto.StartsWith(PrefixoLiteral, StringComparison.Ordinal))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(AncoraLiteral) && texto.IndexOf(AncoraLiteral, StringComparison.Ordinal) < 0)
            {
                return false;
            }

            return true;
        }
    }

    public sealed class MotorTraducao
    {
        private const int LimiteCache = 16384;
        private static readonly TimeSpan TimeoutRegex = TimeSpan.FromMilliseconds(50);

        private readonly Dictionary<string, Dictionary<string, string>> _refs;
        private readonly Dictionary<string, string> _exatos;
        private readonly List<RegraPadraoCompilada> _padroes;
        private readonly RegraPadraoCompilada[][] _padroesPorCharAscii;
        private readonly Dictionary<char, RegraPadraoCompilada[]> _padroesPorCharExtra;
        private readonly RegraPadraoCompilada[] _padroesSemPrefixo;
        private readonly HashSet<string> _jaTraduzidos;
        private readonly Dictionary<string, string> _exatosSemCaixa;
        private readonly Dictionary<string, string> _cache;
        private readonly HashSet<string> _naoTraduzidosRegistrados;
        private readonly Action<string> _aoRegistrarNaoTraduzido;
        private readonly object _trava = new object();

        public int TotalRefs => _refs.Count;
        public int TotalExatos => _exatos.Count;
        public int TotalPadroes => _padroes.Count;
        public int PadroesComPrefixo { get; }
        public int PadroesComAncora { get; }
        public int PadroesInvalidos { get; }

        public MotorTraducao(
            Dictionary<string, Dictionary<string, string>> refs,
            Dictionary<string, string> exatos,
            IEnumerable<EntradaPadraoJson> padroes,
            Action<string> aoRegistrarNaoTraduzido = null,
            Action<string> aoAvisar = null)
        {
            _refs = refs ?? new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            _exatos = exatos != null
                ? new Dictionary<string, string>(exatos, StringComparer.Ordinal)
                : new Dictionary<string, string>(StringComparer.Ordinal);
            _padroes = new List<RegraPadraoCompilada>();
            _jaTraduzidos = new HashSet<string>(StringComparer.Ordinal);
            _exatosSemCaixa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in _exatos)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Key.Length <= 40 && !_exatosSemCaixa.ContainsKey(kv.Key))
                {
                    _exatosSemCaixa[kv.Key] = kv.Value;
                }
            }

            _cache = new Dictionary<string, string>(StringComparer.Ordinal);
            _naoTraduzidosRegistrados = new HashSet<string>(StringComparer.Ordinal);
            _aoRegistrarNaoTraduzido = aoRegistrarNaoTraduzido;

            foreach (string trad in _exatos.Values)
            {
                if (!string.IsNullOrEmpty(trad))
                {
                    _jaTraduzidos.Add(trad);
                }
            }

            foreach (Dictionary<string, string> campos in _refs.Values)
            {
                if (campos == null)
                {
                    continue;
                }

                foreach (string trad in campos.Values)
                {
                    if (!string.IsNullOrEmpty(trad))
                    {
                        _jaTraduzidos.Add(trad);
                    }
                }
            }

            int invalidos = 0;
            int comPrefixo = 0;
            int comAncora = 0;
            if (padroes != null)
            {
                foreach (EntradaPadraoJson item in padroes)
                {
                    if (item == null || string.IsNullOrEmpty(item.En) || item.Pt == null)
                    {
                        continue;
                    }

                    try
                    {
                        Regex rx = new Regex(
                            item.En,
                            RegexOptions.CultureInvariant | RegexOptions.Singleline,
                            TimeoutRegex);

                        ExtrairFiltroLiteral(item.En, out string prefixo, out string ancora);
                        if (prefixo.Length > 0)
                        {
                            comPrefixo++;
                        }
                        if (ancora.Length > 0)
                        {
                            comAncora++;
                        }

                        _padroes.Add(new RegraPadraoCompilada
                        {
                            PadraoEn = item.En,
                            SubstituicaoPt = item.Pt,
                            Contexto = item.Contexto ?? string.Empty,
                            Regex = rx,
                            PrefixoLiteral = prefixo,
                            AncoraLiteral = ancora
                        });
                    }
                    catch (ArgumentException ex)
                    {
                        invalidos++;
                        aoAvisar?.Invoke($"[Traducao] Regex invalida ignorada ({item.Contexto}): '{item.En}' -> {ex.Message}");
                    }
                }
            }

            PadroesInvalidos = invalidos;
            PadroesComPrefixo = comPrefixo;
            PadroesComAncora = comAncora;

            // Indexa regras por primeiro caractere do prefixo literal, preservando a ordem exata do arquivo.
            var charsPresentes = new HashSet<char>();
            var semPrefixoLista = new List<RegraPadraoCompilada>();
            for (int i = 0; i < _padroes.Count; i++)
            {
                RegraPadraoCompilada r = _padroes[i];
                if (r.PrefixoLiteral.Length > 0)
                {
                    charsPresentes.Add(r.PrefixoLiteral[0]);
                }
                else
                {
                    semPrefixoLista.Add(r);
                }
            }

            _padroesSemPrefixo = semPrefixoLista.ToArray();
            _padroesPorCharAscii = new RegraPadraoCompilada[128][];
            _padroesPorCharExtra = new Dictionary<char, RegraPadraoCompilada[]>();

            foreach (char ch in charsPresentes)
            {
                var lista = new List<RegraPadraoCompilada>();
                for (int i = 0; i < _padroes.Count; i++)
                {
                    RegraPadraoCompilada r = _padroes[i];
                    if (r.PrefixoLiteral.Length == 0 || r.PrefixoLiteral[0] == ch)
                    {
                        lista.Add(r);
                    }
                }

                RegraPadraoCompilada[] arr = lista.ToArray();
                if (ch < 128)
                {
                    _padroesPorCharAscii[ch] = arr;
                }
                else
                {
                    _padroesPorCharExtra[ch] = arr;
                }
            }
        }

        public static MotorTraducao CarregarDePasta(
            string pastaTraducoes,
            Action<string> aoRegistrarNaoTraduzido = null,
            Action<string> aoAvisar = null)
        {
            Dictionary<string, Dictionary<string, string>> refs = null;
            Dictionary<string, string> exatos = null;
            List<EntradaPadraoJson> padroes = null;

            string arqRefs = Path.Combine(pastaTraducoes, "refs.json");
            if (File.Exists(arqRefs))
            {
                refs = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, string>>>(
                    File.ReadAllText(arqRefs, Encoding.UTF8));
            }

            string arqExatos = Path.Combine(pastaTraducoes, "exatos.json");
            if (File.Exists(arqExatos))
            {
                exatos = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                    File.ReadAllText(arqExatos, Encoding.UTF8));
            }

            string arqPadroes = Path.Combine(pastaTraducoes, "padroes.json");
            if (File.Exists(arqPadroes))
            {
                padroes = JsonConvert.DeserializeObject<List<EntradaPadraoJson>>(
                    File.ReadAllText(arqPadroes, Encoding.UTF8));
            }

            return new MotorTraducao(refs, exatos, padroes, aoRegistrarNaoTraduzido, aoAvisar);
        }

        public bool TentarObterCamposRef(string mName, out Dictionary<string, string> campos)
        {
            if (string.IsNullOrEmpty(mName))
            {
                campos = null;
                return false;
            }

            return _refs.TryGetValue(mName, out campos) && campos != null;
        }

        /// <summary>
        /// Protege campos de identificador interno que o codigo do jogo compara por string fixa
        /// (GlobalsManager.GetStat usa RefGlobalDefinition.Name; RefLookup.GetRefSquare usa RefSticker.Name).
        /// </summary>
        public static bool PodeAplicarCampoRef(string nomeTipo, string nomeCampo)
        {
            if (string.IsNullOrEmpty(nomeTipo) || string.IsNullOrEmpty(nomeCampo))
            {
                return false;
            }

            if (nomeCampo == "Name")
            {
                if (nomeTipo == "RefGlobalDefinition" || nomeTipo == "RefSticker")
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True se o texto e (ou veio de) uma traducao conhecida; usado pelo autoajuste de fonte.</summary>
        public bool EhTextoTraduzido(string texto)
        {
            if (string.IsNullOrEmpty(texto))
            {
                return false;
            }

            lock (_trava)
            {
                return _jaTraduzidos.Contains(texto);
            }
        }

        public void MarcarComoTraduzido(string texto)
        {
            if (string.IsNullOrEmpty(texto))
            {
                return;
            }

            lock (_trava)
            {
                _jaTraduzidos.Add(texto);
            }
        }

        public string Traduzir(string texto)
        {
            if (string.IsNullOrEmpty(texto))
            {
                return texto;
            }

            lock (_trava)
            {
                if (_jaTraduzidos.Contains(texto))
                {
                    return texto;
                }

                if (_cache.TryGetValue(texto, out string emCache))
                {
                    return emCache;
                }
            }

            string resultado = TraduzirSemCache(texto, out bool traduzido);

            lock (_trava)
            {
                if (_cache.Count >= LimiteCache)
                {
                    _cache.Clear();
                }

                _cache[texto] = resultado;
                if (traduzido && !string.IsNullOrEmpty(resultado))
                {
                    _jaTraduzidos.Add(resultado);
                }
                else if (!traduzido && _aoRegistrarNaoTraduzido != null && !EhNaoTraduzivel(texto))
                {
                    if (_naoTraduzidosRegistrados.Add(texto))
                    {
                        _aoRegistrarNaoTraduzido(texto);
                    }
                }
            }

            return resultado;
        }

        private string TraduzirSemCache(string texto, out bool traduzido)
        {
            // 1. Tentativa por correspondencia exata.
            if (_exatos.TryGetValue(texto, out string exato))
            {
                traduzido = true;
                return exato;
            }

            string normalizadoQuebras = null;
            if (texto.IndexOf('\r') >= 0)
            {
                normalizadoQuebras = NormalizarQuebrasLinha(texto);
                if (_exatos.TryGetValue(normalizadoQuebras, out string exatoNorm))
                {
                    traduzido = true;
                    return exatoNorm;
                }
            }

            if (EhNaoTraduzivel(texto))
            {
                traduzido = false;
                return texto;
            }

            // 2. Tentativa por padroes regex na ordem do arquivo, usando indice de primeiro caractere e filtro literal.
            if (normalizadoQuebras == null || (texto.Length > 0 && normalizadoQuebras.Length > 0 && texto[0] == normalizadoQuebras[0]))
            {
                RegraPadraoCompilada[] candidatos = ObterCandidatos(texto[0]);
                for (int i = 0; i < candidatos.Length; i++)
                {
                    RegraPadraoCompilada regra = candidatos[i];
                    try
                    {
                        if (regra.PassaFiltroRapido(texto))
                        {
                            Match m = regra.Regex.Match(texto);
                            if (m.Success)
                            {
                                traduzido = true;
                                return AplicarSubstituicaoMatch(texto, regra, m);
                            }
                        }

                        if (normalizadoQuebras != null && regra.PassaFiltroRapido(normalizadoQuebras))
                        {
                            Match m2 = regra.Regex.Match(normalizadoQuebras);
                            if (m2.Success)
                            {
                                traduzido = true;
                                return AplicarSubstituicaoMatch(normalizadoQuebras, regra, m2);
                            }
                        }
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        // Ignora padrao que exceder o tempo limite para nao travar o frame.
                    }
                }
            }
            else
            {
                for (int i = 0; i < _padroes.Count; i++)
                {
                    RegraPadraoCompilada regra = _padroes[i];
                    try
                    {
                        if (regra.PassaFiltroRapido(texto))
                        {
                            Match m = regra.Regex.Match(texto);
                            if (m.Success)
                            {
                                traduzido = true;
                                return AplicarSubstituicaoMatch(texto, regra, m);
                            }
                        }

                        if (regra.PassaFiltroRapido(normalizadoQuebras))
                        {
                            Match m2 = regra.Regex.Match(normalizadoQuebras);
                            if (m2.Success)
                            {
                                traduzido = true;
                                return AplicarSubstituicaoMatch(normalizadoQuebras, regra, m2);
                            }
                        }
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        // Ignora padrao que exceder o tempo limite para nao travar o frame.
                    }
                }
            }

            return TraduzirTolerante(texto, out traduzido);
        }

        private RegraPadraoCompilada[] ObterCandidatos(char primeiro)
        {
            if (primeiro < 128)
            {
                return _padroesPorCharAscii[primeiro] ?? _padroesSemPrefixo;
            }

            return _padroesPorCharExtra.TryGetValue(primeiro, out RegraPadraoCompilada[] lista)
                ? lista
                : _padroesSemPrefixo;
        }

        private static string AplicarSubstituicaoMatch(string texto, RegraPadraoCompilada regra, Match m)
        {
            if (m.Index == 0 && m.Length == texto.Length)
            {
                return m.Result(regra.SubstituicaoPt);
            }

            return regra.Regex.Replace(texto, regra.SubstituicaoPt);
        }

        /// <summary>
        /// Extrai um prefixo literal obrigatorio (quando o padrao e ancorado em ^) e a maior
        /// ancora literal obrigatoria de nivel 0 (fora de grupos, classes e alternancias).
        /// Conservador: nunca produz falso negativo.
        /// </summary>
        public static void ExtrairFiltroLiteral(string padrao, out string prefixo, out string ancora)
        {
            prefixo = string.Empty;
            ancora = string.Empty;
            if (string.IsNullOrEmpty(padrao))
            {
                return;
            }

            // Verifica se existe alternancia '|' no nivel 0 (se houver, nenhum literal e obrigatorio).
            int profParen = 0;
            bool emClasse = false;
            for (int i = 0; i < padrao.Length; i++)
            {
                char c = padrao[i];
                if (c == '\\')
                {
                    i++;
                    continue;
                }
                if (emClasse)
                {
                    if (c == ']')
                    {
                        emClasse = false;
                    }
                    continue;
                }
                if (c == '[')
                {
                    emClasse = true;
                }
                else if (c == '(')
                {
                    profParen++;
                }
                else if (c == ')' && profParen > 0)
                {
                    profParen--;
                }
                else if (c == '|' && profParen == 0)
                {
                    return;
                }
            }

            bool ancoradoInicio = padrao[0] == '^';
            int inicio = ancoradoInicio ? 1 : 0;
            bool aindaNoPrefixo = ancoradoInicio;

            var sbPrefixo = new StringBuilder();
            var sbAtual = new StringBuilder();
            string melhorAncora = string.Empty;

            profParen = 0;
            emClasse = false;

            for (int i = inicio; i < padrao.Length; i++)
            {
                char c = padrao[i];

                if (emClasse)
                {
                    if (c == '\\')
                    {
                        i++;
                    }
                    else if (c == ']')
                    {
                        emClasse = false;
                    }
                    continue;
                }

                if (profParen > 0)
                {
                    if (c == '\\')
                    {
                        i++;
                    }
                    else if (c == '[')
                    {
                        emClasse = true;
                    }
                    else if (c == '(')
                    {
                        profParen++;
                    }
                    else if (c == ')')
                    {
                        profParen--;
                    }
                    continue;
                }

                if (c == '[')
                {
                    FecharRun(sbAtual, ref melhorAncora);
                    aindaNoPrefixo = false;
                    emClasse = true;
                    continue;
                }

                if (c == '(')
                {
                    FecharRun(sbAtual, ref melhorAncora);
                    aindaNoPrefixo = false;
                    profParen = 1;
                    continue;
                }

                if (c == '.' || c == '+' || c == '*' || c == '?' || c == '{' || c == '}' || c == '^' || c == '$')
                {
                    FecharRun(sbAtual, ref melhorAncora);
                    aindaNoPrefixo = false;
                    continue;
                }

                char literal;
                int proxIdx;
                if (c == '\\')
                {
                    if (i + 1 >= padrao.Length)
                    {
                        break;
                    }

                    char esc = padrao[i + 1];
                    proxIdx = i + 2;
                    if (esc == 'n')
                    {
                        literal = '\n';
                    }
                    else if (esc == 'r')
                    {
                        literal = '\r';
                    }
                    else if (esc == 't')
                    {
                        literal = '\t';
                    }
                    else if (esc == '.' || esc == '+' || esc == '*' || esc == '?' || esc == '(' || esc == ')' ||
                             esc == '[' || esc == ']' || esc == '{' || esc == '}' || esc == '|' || esc == '^' ||
                             esc == '$' || esc == '\\' || esc == '/' || esc == '-')
                    {
                        literal = esc;
                    }
                    else
                    {
                        // Classe de escape como \d, \s, \w, \S, \b etc.
                        FecharRun(sbAtual, ref melhorAncora);
                        aindaNoPrefixo = false;
                        i = proxIdx - 1;
                        continue;
                    }
                }
                else
                {
                    literal = c;
                    proxIdx = i + 1;
                }

                // Se o token literal e seguido por quantificador opcional (?, *, {0,...}), nao e obrigatorio.
                bool opcional = false;
                if (proxIdx < padrao.Length)
                {
                    char q = padrao[proxIdx];
                    if (q == '?' || q == '*' || (q == '{' && proxIdx + 1 < padrao.Length && padrao[proxIdx + 1] == '0'))
                    {
                        opcional = true;
                    }
                }

                if (opcional)
                {
                    FecharRun(sbAtual, ref melhorAncora);
                    aindaNoPrefixo = false;
                }
                else
                {
                    if (aindaNoPrefixo)
                    {
                        sbPrefixo.Append(literal);
                    }
                    sbAtual.Append(literal);
                }

                i = proxIdx - 1;
            }

            FecharRun(sbAtual, ref melhorAncora);

            prefixo = sbPrefixo.ToString();
            // So guarda ancora se ela trouxer informacao alem do proprio prefixo.
            if (melhorAncora.Length > 0 && (prefixo.Length == 0 || !prefixo.Contains(melhorAncora)))
            {
                ancora = melhorAncora;
            }
        }

        private static void FecharRun(StringBuilder sbAtual, ref string melhor)
        {
            if (sbAtual.Length > melhor.Length)
            {
                melhor = sbAtual.ToString();
            }
            sbAtual.Clear();
        }

        /// <summary>
        /// Ultimo recurso para textos que escapam por pouco: espacos/quebras nas pontas
        /// ("Relic " ou "\nBoon") e variacao de caixa ("Boon" x "BOON") contra exatos.json.
        /// </summary>
        private string TraduzirTolerante(string texto, out bool traduzido)
        {
            string miolo = texto.Trim(' ', '\t', '\r', '\n');
            if (miolo.Length > 0 && miolo.Length != texto.Length)
            {
                int ini = texto.IndexOf(miolo, StringComparison.Ordinal);
                if (_exatos.TryGetValue(miolo, out string t1))
                {
                    traduzido = true;
                    return texto.Substring(0, ini) + t1 + texto.Substring(ini + miolo.Length);
                }

                if (_exatosSemCaixa.TryGetValue(miolo, out string t1b))
                {
                    traduzido = true;
                    return texto.Substring(0, ini) + AdaptarCaixa(miolo, t1b) + texto.Substring(ini + miolo.Length);
                }
            }

            if (_exatosSemCaixa.TryGetValue(texto, out string t2))
            {
                traduzido = true;
                return AdaptarCaixa(texto, t2);
            }

            traduzido = false;
            return texto;
        }

        private static string AdaptarCaixa(string original, string traducao)
        {
            if (string.Equals(original, original.ToUpperInvariant(), StringComparison.Ordinal))
            {
                return traducao.ToUpperInvariant();
            }

            if (string.Equals(original, original.ToLowerInvariant(), StringComparison.Ordinal))
            {
                return traducao.ToLowerInvariant();
            }

            return traducao;
        }

        public static string NormalizarQuebrasLinha(string texto)
        {
            if (string.IsNullOrEmpty(texto) || texto.IndexOf('\r') < 0)
            {
                return texto;
            }

            // O codigo do jogo usa "\n\r" em varias strings (ex.: TournamentFactory, RefRelicWig).
            return texto.Replace("\r\n", "\n").Replace("\n\r", "\n").Replace("\r", "\n");
        }

        public static bool EhNaoTraduzivel(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
            {
                return true;
            }

            int letras = 0;
            int visiveis = 0;
            for (int i = 0; i < texto.Length; i++)
            {
                char ch = texto[i];
                // Ignora tags de rich text TMP (ex.: <mspace=0.6em>, <color=#fff>, </size>) ao contar letras.
                if (ch == '<')
                {
                    int fecha = texto.IndexOf('>', i + 1);
                    if (fecha > i)
                    {
                        i = fecha;
                        continue;
                    }
                }

                if (!char.IsWhiteSpace(ch))
                {
                    visiveis++;
                }

                if (char.IsLetter(ch))
                {
                    letras++;
                }
            }

            // Numeros puros (mesmo com tags <mspace=...>), simbolos ($10, +5, !, ?) ou uma unica letra de peca (A, X, Ç).
            if (letras == 0)
            {
                return true;
            }

            if (letras == 1 && visiveis <= 3)
            {
                return true;
            }

            return false;
        }
    }

    public static class TraducaoMod
    {
        [ThreadStatic]
        private static bool _emTraducao;

        private static readonly HashSet<int> _refsAplicadosIds = new HashSet<int>();
        private static readonly object _travaLog = new object();
        private static string _caminhoLogNaoTraduzidos;

        public static MotorTraducao Motor { get; private set; }
        public static bool EstaCarregado => Motor != null && (Motor.TotalRefs > 0 || Motor.TotalExatos > 0 || Motor.TotalPadroes > 0);

        public static bool Carregar(string pastaDados, string caminhoLogNaoTraduzidos, bool ativarLogNaoTraduzidos)
        {
            string pastaTrad = Path.Combine(pastaDados, "traducoes");
            _caminhoLogNaoTraduzidos = ativarLogNaoTraduzidos ? caminhoLogNaoTraduzidos : null;

            if (!Directory.Exists(pastaTrad))
            {
                Plugin.Log?.LogWarning($"[Traducao] Pasta nao encontrada: {pastaTrad}. Traducao em espera.");
                Motor = new MotorTraducao(null, null, null, ativarLogNaoTraduzidos ? RegistrarNaoTraduzido : (Action<string>)null);
                return false;
            }

            try
            {
                Motor = MotorTraducao.CarregarDePasta(
                    pastaTrad,
                    ativarLogNaoTraduzidos ? RegistrarNaoTraduzido : (Action<string>)null,
                    msg => Plugin.Log?.LogWarning(msg));

                Plugin.Log?.LogInfo(
                    $"[Traducao] Carregado de {pastaTrad}: {Motor.TotalRefs} refs, " +
                    $"{Motor.TotalExatos} exatos, {Motor.TotalPadroes} padroes (invalidos: {Motor.PadroesInvalidos}).");
                return EstaCarregado;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Traducao] Falha ao carregar traducoes de {pastaTrad}: {ex}");
                Motor = null;
                return false;
            }
        }

        private static void RegistrarNaoTraduzido(string texto)
        {
            if (string.IsNullOrEmpty(_caminhoLogNaoTraduzidos))
            {
                return;
            }

            try
            {
                lock (_travaLog)
                {
                    string escapado = texto.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");
                    File.AppendAllText(_caminhoLogNaoTraduzidos, escapado + "\n", Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Traducao] Falha ao gravar nao traduzido em {_caminhoLogNaoTraduzidos}: {ex.Message}");
            }
        }

        public static void AplicarRefsEmMemoria()
        {
            if (Motor == null || Motor.TotalRefs == 0)
            {
                return;
            }

            ScriptableObject[] todos = Resources.FindObjectsOfTypeAll<ScriptableObject>();
            int objetosAlterados = 0;
            int camposAlterados = 0;

            for (int i = 0; i < todos.Length; i++)
            {
                ScriptableObject obj = todos[i];
                if (obj == null || string.IsNullOrEmpty(obj.name))
                {
                    continue;
                }

                int instanceId = obj.GetInstanceID();
                if (_refsAplicadosIds.Contains(instanceId))
                {
                    continue;
                }

                if (!Motor.TentarObterCamposRef(obj.name, out Dictionary<string, string> campos))
                {
                    continue;
                }

                Type tipo = obj.GetType();
                bool alterouEste = false;

                foreach (KeyValuePair<string, string> kv in campos)
                {
                    if (kv.Value == null)
                    {
                        continue;
                    }

                    if (!MotorTraducao.PodeAplicarCampoRef(tipo.Name, kv.Key))
                    {
                        // Nao muta identificador interno; registra traducao caso venha a ser exibido.
                        continue;
                    }

                    if (DefinirCampoOuPropriedadeString(obj, tipo, kv.Key, kv.Value))
                    {
                        Motor.MarcarComoTraduzido(kv.Value);
                        camposAlterados++;
                        alterouEste = true;
                    }
                }

                if (alterouEste)
                {
                    _refsAplicadosIds.Add(instanceId);
                    objetosAlterados++;
                }
            }

            if (objetosAlterados > 0)
            {
                Plugin.Log?.LogInfo($"[Traducao] refs.json aplicado em memoria: {objetosAlterados} objetos, {camposAlterados} campos.");
            }
        }

        private static bool DefinirCampoOuPropriedadeString(object instancia, Type tipo, string nomeCampo, string valor)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            Type atual = tipo;
            while (atual != null && atual != typeof(object))
            {
                FieldInfo field = atual.GetField(nomeCampo, flags | BindingFlags.DeclaredOnly);
                if (field != null && field.FieldType == typeof(string))
                {
                    field.SetValue(instancia, valor);
                    return true;
                }

                PropertyInfo prop = atual.GetProperty(nomeCampo, flags | BindingFlags.DeclaredOnly);
                if (prop != null && prop.CanWrite && prop.PropertyType == typeof(string))
                {
                    prop.SetValue(instancia, valor, null);
                    return true;
                }

                atual = atual.BaseType;
            }

            return false;
        }

        public static bool DeveIgnorarComponente(TMP_Text componente)
        {
            if (componente == null)
            {
                return true;
            }

            // Nunca traduzir campos de entrada editaveis pelo jogador.
            if (componente.GetComponentInParent<TMP_InputField>() != null)
            {
                return true;
            }

            return false;
        }

        public static string TraduzirComGuarda(string texto, TMP_Text componente = null)
        {
            if (_emTraducao || Motor == null || string.IsNullOrEmpty(texto))
            {
                return texto;
            }

            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return texto;
            }

            if (componente != null && DeveIgnorarComponente(componente))
            {
                return texto;
            }

            try
            {
                _emTraducao = true;
                return Motor.Traduzir(texto);
            }
            finally
            {
                _emTraducao = false;
            }
        }

        public static void TraduzirComponenteExistente(TMP_Text componente)
        {
            if (_emTraducao || componente == null || Motor == null)
            {
                return;
            }

            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return;
            }

            if (DeveIgnorarComponente(componente))
            {
                return;
            }

            string atual = componente.text;
            if (string.IsNullOrEmpty(atual))
            {
                return;
            }

            try
            {
                _emTraducao = true;
                string traduzido = Motor.Traduzir(atual);
                if (!string.Equals(traduzido, atual, StringComparison.Ordinal))
                {
                    componente.text = traduzido;
                }
            }
            finally
            {
                _emTraducao = false;
            }
        }
    }

    [HarmonyPatch(typeof(Orchestrator), "Awake")]
    internal static class PatchOrchestratorTraducaoRefs
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            if (Plugin.Configuracao != null && Plugin.Configuracao.AtivarTraducao.Value)
            {
                TraducaoMod.AplicarRefsEmMemoria();
            }
        }
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
    internal static class PatchTmpTextSetter
    {
        [HarmonyPrefix]
        private static void Prefix(TMP_Text __instance, ref string value)
        {
            value = TraducaoMod.TraduzirComGuarda(value, __instance);
        }
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.SetText), typeof(string), typeof(bool))]
    internal static class PatchTmpSetText
    {
        [HarmonyPrefix]
        private static void Prefix(TMP_Text __instance, ref string sourceText)
        {
            sourceText = TraducaoMod.TraduzirComGuarda(sourceText, __instance);
        }
    }

    [HarmonyPatch(typeof(TextMeshPro), "OnEnable")]
    internal static class PatchTextMeshProOnEnable
    {
        [HarmonyPostfix]
        private static void Postfix(TextMeshPro __instance)
        {
            TraducaoMod.TraduzirComponenteExistente(__instance);
        }
    }

    [HarmonyPatch(typeof(TextMeshProUGUI), "OnEnable")]
    internal static class PatchTextMeshProUguiOnEnable
    {
        [HarmonyPostfix]
        private static void Postfix(TextMeshProUGUI __instance)
        {
            TraducaoMod.TraduzirComponenteExistente(__instance);
        }
    }

    [HarmonyPatch(typeof(TypewriterCore), nameof(TypewriterCore.ShowText), typeof(string))]
    internal static class PatchTypewriterShowText
    {
        [HarmonyPrefix]
        private static void Prefix(ref string text)
        {
            text = TraducaoMod.TraduzirComGuarda(text);
        }
    }

    [HarmonyPatch(typeof(TAnimCore), nameof(TAnimCore.SetText), typeof(string), typeof(bool))]
    internal static class PatchTAnimCoreSetText
    {
        [HarmonyPrefix]
        private static void Prefix(ref string text)
        {
            text = TraducaoMod.TraduzirComGuarda(text);
        }
    }
}
