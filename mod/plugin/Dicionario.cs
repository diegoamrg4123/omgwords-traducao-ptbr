using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HarmonyLib;

namespace OmgWordsPtBr
{
    public sealed class ResultadoCargaDicionario
    {
        public HashSet<string> Palavras { get; set; }
        public int TotalLinhas { get; set; }
        public int PalavrasValidas { get; set; }
        public int LinhasIgnoradas { get; set; }
        public int Duplicatas { get; set; }
    }

    /// <summary>
    /// Comparador de palavras PT-BR para HashSet do jogo.
    /// Normaliza acentos (mantendo c cedilha) e converte para minusculas de forma independente de cultura.
    /// </summary>
    public sealed class ComparadorPalavraPtBr : IEqualityComparer<string>
    {
        public static readonly ComparadorPalavraPtBr Instancia = new ComparadorPalavraPtBr();

        private ComparadorPalavraPtBr()
        {
        }

        public bool Equals(string x, string y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x == null || y == null)
            {
                return false;
            }

            return string.Equals(
                LogicaDicionario.NormalizarPalavra(x),
                LogicaDicionario.NormalizarPalavra(y),
                StringComparison.Ordinal);
        }

        public int GetHashCode(string obj)
        {
            if (obj == null)
            {
                return 0;
            }

            return StringComparer.Ordinal.GetHashCode(LogicaDicionario.NormalizarPalavra(obj));
        }
    }

    public static class LogicaDicionario
    {
        /// <summary>
        /// Normaliza uma palavra segundo a regra do Scrabble em portugues:
        /// minusculas, acentos removidos e c cedilha preservado.
        /// Caminho rapido sem alocacao quando a string ja esta normalizada.
        /// </summary>
        public static string NormalizarPalavra(string texto)
        {
            if (string.IsNullOrEmpty(texto))
            {
                return string.Empty;
            }

            if (JaEstaNormalizada(texto))
            {
                return texto;
            }

            string aparado = texto.Trim();
            if (aparado.Length == 0)
            {
                return string.Empty;
            }

            // Preserva c cedilha antes de decompor em FormD (onde U+00E7 vira 'c' + U+0327).
            StringBuilder pre = new StringBuilder(aparado.Length);
            for (int i = 0; i < aparado.Length; i++)
            {
                char ch = aparado[i];
                if (ch == '\u00E7' || ch == '\u00C7')
                {
                    pre.Append('\uE001');
                    continue;
                }

                // Caso chegue em forma decomposta: 'c'/'C' seguido de cedilha combinante (U+0327).
                if ((ch == 'c' || ch == 'C') && i + 1 < aparado.Length && aparado[i + 1] == '\u0327')
                {
                    pre.Append('\uE001');
                    i++;
                    continue;
                }

                pre.Append(ch);
            }

            string decomposto = pre.ToString().Normalize(NormalizationForm.FormD);
            StringBuilder resultado = new StringBuilder(decomposto.Length);

            for (int i = 0; i < decomposto.Length; i++)
            {
                char ch = decomposto[i];
                if (ch == '\uE001')
                {
                    resultado.Append('\u00E7');
                    continue;
                }

                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                resultado.Append(char.ToLowerInvariant(ch));
            }

            return resultado.ToString();
        }

        public static bool EhPalavraValidaParaDicionario(string normalizada)
        {
            if (string.IsNullOrEmpty(normalizada) || normalizada.Length < 2)
            {
                return false;
            }

            for (int i = 0; i < normalizada.Length; i++)
            {
                char ch = normalizada[i];
                bool permitida = (ch >= 'a' && ch <= 'z') || ch == '\u00E7';
                if (!permitida)
                {
                    return false;
                }
            }

            return true;
        }

        public static ResultadoCargaDicionario CarregarDeArquivo(string caminhoArquivo)
        {
            if (string.IsNullOrWhiteSpace(caminhoArquivo) || !File.Exists(caminhoArquivo))
            {
                return null;
            }

            return CarregarDeLinhas(File.ReadLines(caminhoArquivo, Encoding.UTF8));
        }

        public static ResultadoCargaDicionario CarregarDeLinhas(IEnumerable<string> linhas)
        {
            HashSet<string> conjunto = new HashSet<string>(ComparadorPalavraPtBr.Instancia);
            int totalLinhas = 0;
            int ignoradas = 0;
            int duplicatas = 0;

            if (linhas != null)
            {
                foreach (string linha in linhas)
                {
                    totalLinhas++;
                    if (string.IsNullOrWhiteSpace(linha))
                    {
                        ignoradas++;
                        continue;
                    }

                    string norm = NormalizarPalavra(linha);
                    if (!EhPalavraValidaParaDicionario(norm))
                    {
                        ignoradas++;
                        continue;
                    }

                    if (!conjunto.Add(norm))
                    {
                        duplicatas++;
                    }
                }
            }

            return new ResultadoCargaDicionario
            {
                Palavras = conjunto,
                TotalLinhas = totalLinhas,
                PalavrasValidas = conjunto.Count,
                LinhasIgnoradas = ignoradas,
                Duplicatas = duplicatas
            };
        }

        private static bool JaEstaNormalizada(string texto)
        {
            for (int i = 0; i < texto.Length; i++)
            {
                char ch = texto[i];
                if (!((ch >= 'a' && ch <= 'z') || ch == '\u00E7'))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public static class DicionarioMod
    {
        public static HashSet<string> DicionarioCarregado { get; private set; }
        public static ResultadoCargaDicionario UltimoResultado { get; private set; }

        public static bool Carregar(string pastaDados)
        {
            string caminho = Path.Combine(pastaDados, "wordlist_ptbr.txt");
            if (!File.Exists(caminho))
            {
                Plugin.Log?.LogWarning($"[Dicionario] Arquivo nao encontrado: {caminho}. Mantendo dicionario original do jogo.");
                DicionarioCarregado = null;
                UltimoResultado = null;
                return false;
            }

            try
            {
                ResultadoCargaDicionario resultado = LogicaDicionario.CarregarDeArquivo(caminho);
                if (resultado == null || resultado.PalavrasValidas == 0)
                {
                    Plugin.Log?.LogWarning($"[Dicionario] Arquivo vazio ou sem palavras validas: {caminho}. Mantendo dicionario original.");
                    DicionarioCarregado = null;
                    UltimoResultado = resultado;
                    return false;
                }

                DicionarioCarregado = resultado.Palavras;
                UltimoResultado = resultado;
                Plugin.Log?.LogInfo($"[Dicionario] Carregadas {resultado.PalavrasValidas} palavras de {caminho} (ignoradas: {resultado.LinhasIgnoradas}, duplicatas: {resultado.Duplicatas}).");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Dicionario] Falha ao carregar {caminho}: {ex}");
                DicionarioCarregado = null;
                return false;
            }
        }

        public static bool EstaCarregado => DicionarioCarregado != null && DicionarioCarregado.Count > 0;
    }

    [HarmonyPatch(typeof(LookupManager), "Awake")]
    internal static class PatchLookupManagerDicionario
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.High)]
        private static void Postfix(LookupManager __instance)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarDicionario.Value)
            {
                return;
            }

            if (__instance == null || !DicionarioMod.EstaCarregado)
            {
                return;
            }

            // So aplica na instancia singleton ativa (Awake destroi duplicatas antes de atribuir Dictionary).
            if (__instance.Dictionary == null)
            {
                return;
            }

            __instance.Dictionary = DicionarioMod.DicionarioCarregado;
            Plugin.Log?.LogInfo($"[Dicionario] LookupManager.Dictionary substituido ({__instance.Dictionary.Count} palavras PT-BR).");
        }
    }
}
