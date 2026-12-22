using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmgWordsPtBr
{
    public struct DecisaoAutoAjuste
    {
        public float Tamanho;
        public bool Reduziu;
        public bool NaoCabeNoMinimo;
    }

    /// <summary>Logica pura (sem Unity) do autoajuste de tamanho para nao quebrar palavras.</summary>
    public static class LogicaAutoAjuste
    {
        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex QuebraTag = new Regex("<br\\s*/?>", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly char[] Separadores = { ' ', '\t', '\n', '\r', '\u200B' };

        /// <summary>
        /// Palavras (sem tags de rich text) em que o TextMeshPro quebraria linha. Texto unido por hifen
        /// e tratado como uma palavra so (conservador: nunca partir uma palavra).
        /// </summary>
        public static List<string> ExtrairPalavras(string textoRico)
        {
            var palavras = new List<string>();
            if (string.IsNullOrEmpty(textoRico))
            {
                return palavras;
            }

            string t = QuebraTag.Replace(textoRico, " ");
            t = Tags.Replace(t, string.Empty);
            foreach (string p in t.Split(Separadores, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!palavras.Contains(p))
                {
                    palavras.Add(p);
                }
            }

            return palavras;
        }

        /// <summary>Passo de arredondamento do tamanho. Fonte pixel borra em tamanho fracionario.</summary>
        public static float PassoPara(float tamanhoOriginal, float passoConfigurado)
        {
            if (passoConfigurado > 0f)
            {
                return passoConfigurado;
            }

            return tamanhoOriginal >= 8f ? 1f : 0.5f;
        }

        /// <summary>
        /// Decide o novo tamanho. larguraMaiorPalavraAtual esta medida no tamanhoAtual; a largura e
        /// proporcional ao tamanho (deducao: vale para fonte vetorial/SDF e para o atlas pixel escalado).
        /// </summary>
        public static DecisaoAutoAjuste Decidir(
            float tamanhoOriginal,
            float tamanhoAtual,
            float larguraMaiorPalavraAtual,
            float larguraDisponivel,
            float razaoMinima,
            float passo)
        {
            var d = new DecisaoAutoAjuste { Tamanho = tamanhoOriginal };
            if (tamanhoOriginal <= 0f || tamanhoAtual <= 0f || larguraDisponivel <= 0f || larguraMaiorPalavraAtual <= 0f)
            {
                return d;
            }

            if (razaoMinima <= 0f || razaoMinima > 1f)
            {
                razaoMinima = 0.6f;
            }

            if (passo <= 0f)
            {
                passo = 0.5f;
            }

            float larguraNoOriginal = larguraMaiorPalavraAtual * (tamanhoOriginal / tamanhoAtual);
            if (larguraNoOriginal <= larguraDisponivel + 0.0001f)
            {
                return d;
            }

            float alvo = tamanhoOriginal * (larguraDisponivel / larguraNoOriginal);
            float tamanho = (float)Math.Floor(alvo / passo + 1e-4) * passo;
            float minimo = (float)Math.Ceiling(tamanhoOriginal * razaoMinima / passo - 1e-4) * passo;

            if (tamanho < minimo)
            {
                tamanho = minimo;
                d.NaoCabeNoMinimo = true;
            }

            if (tamanho >= tamanhoOriginal)
            {
                return d;
            }

            d.Tamanho = tamanho;
            d.Reduziu = true;
            return d;
        }

        /// <summary>Excecao por configuracao: lista separada por virgula, casa por trecho do caminho na hierarquia.</summary>
        public static bool CorrespondeExcecao(string caminho, string listaCsv)
        {
            if (string.IsNullOrWhiteSpace(caminho) || string.IsNullOrWhiteSpace(listaCsv))
            {
                return false;
            }

            foreach (string item in listaCsv.Split(','))
            {
                string t = item.Trim();
                if (t.Length > 0 && caminho.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public static class AutoAjusteMod
    {
        private sealed class Estado
        {
            public string Texto;
            public float Original;
            public float Aplicado;
            public float Largura;
        }

        private const float LarguraSemQuebra = 100000f;
        private static readonly Dictionary<int, Estado> Estados = new Dictionary<int, Estado>();
        private static readonly List<KeyValuePair<TMP_Text, int>> Pendentes = new List<KeyValuePair<TMP_Text, int>>();
        private static readonly HashSet<int> AvisadosAutosize = new HashSet<int>();
        private static int _ajustes;

        public static int TotalAjustes => _ajustes;

        public static string CaminhoHierarquia(Component c)
        {
            if (c == null)
            {
                return string.Empty;
            }

            string caminho = c.name;
            Transform t = c.transform.parent;
            int guarda = 0;
            while (t != null && guarda++ < 12)
            {
                caminho = t.name + "/" + caminho;
                t = t.parent;
            }

            return caminho;
        }

        public static void Avaliar(TMP_Text c)
        {
            AvaliarInterno(c, 0);
        }

        private static void AvaliarInterno(TMP_Text c, int tentativa)
        {
            ConfigMod cfg = Plugin.Configuracao;
            if (cfg == null || !cfg.AutoAjusteAtivo.Value || c == null || TraducaoMod.Motor == null)
            {
                return;
            }

            try
            {
                int id = c.GetInstanceID();
                string texto = c.text;
                Estados.TryGetValue(id, out Estado estado);

                bool traduzido = !string.IsNullOrEmpty(texto) && TraducaoMod.Motor.EhTextoTraduzido(texto);
                if (!traduzido)
                {
                    // Texto voltou ao original: devolve o tamanho que o jogo definiu.
                    if (estado != null && Mathf.Approximately(c.fontSize, estado.Aplicado) && !Mathf.Approximately(estado.Original, estado.Aplicado))
                    {
                        c.fontSize = estado.Original;
                    }

                    Estados.Remove(id);
                    return;
                }

                if (estado != null && string.Equals(estado.Texto, texto, StringComparison.Ordinal)
                    && Mathf.Approximately(c.fontSize, estado.Aplicado)
                    && Mathf.Approximately(c.rectTransform.rect.width, estado.Largura))
                {
                    return;
                }

                if (!c.enableWordWrapping || c.enableAutoSizing || TraducaoMod.DeveIgnorarComponente(c))
                {
                    if (c.enableAutoSizing && AvisadosAutosize.Add(id) && cfg.AutoAjusteLogar.Value)
                    {
                        Plugin.Log?.LogInfo($"[AutoAjuste] Ignorado (autosize do proprio jogo): {CaminhoHierarquia(c)}");
                    }

                    return;
                }

                ContentSizeFitter fitter = c.GetComponent<ContentSizeFitter>();
                if (fitter != null && fitter.horizontalFit != ContentSizeFitter.FitMode.Unconstrained)
                {
                    return;
                }

                string caminho = CaminhoHierarquia(c);
                if (LogicaAutoAjuste.CorrespondeExcecao(caminho, cfg.AutoAjusteExcecoes.Value))
                {
                    return;
                }

                float largura = c.rectTransform.rect.width;
                if (largura <= 0.0001f)
                {
                    // Layout ainda nao calculado (comum em UGUI logo no OnEnable): tenta de novo nos proximos quadros.
                    if (tentativa < 8)
                    {
                        Pendentes.Add(new KeyValuePair<TMP_Text, int>(c, tentativa + 1));
                    }

                    return;
                }

                float original = (estado != null && Mathf.Approximately(c.fontSize, estado.Aplicado)) ? estado.Original : c.fontSize;
                float passo = LogicaAutoAjuste.PassoPara(original, cfg.AutoAjustePasso.Value);
                float razao = cfg.AutoAjusteRazaoMinima.Value;

                List<string> palavras = LogicaAutoAjuste.ExtrairPalavras(texto);
                float atual = c.fontSize;
                float maior = MedirMaiorPalavra(c, palavras);
                DecisaoAutoAjuste decisao = LogicaAutoAjuste.Decidir(original, atual, maior, largura, razao, passo);

                // Verificacao: a largura nem sempre e exatamente proporcional (hinting, kerning).
                float minimo = (float)Math.Ceiling(original * Math.Min(Math.Max(razao, 0.05f), 1f) / passo - 1e-4) * passo;
                for (int i = 0; i < 4 && decisao.Reduziu; i++)
                {
                    c.fontSize = decisao.Tamanho;
                    float medido = MedirMaiorPalavra(c, palavras);
                    if (medido <= largura + 0.0001f || decisao.Tamanho - passo < minimo - 0.0001f)
                    {
                        break;
                    }

                    decisao.Tamanho -= passo;
                }

                if (!Mathf.Approximately(c.fontSize, decisao.Tamanho))
                {
                    c.fontSize = decisao.Tamanho;
                }

                if (decisao.Reduziu)
                {
                    _ajustes++;
                    if (cfg.AutoAjusteLogar.Value)
                    {
                        Plugin.Log?.LogInfo($"[AutoAjuste] {caminho}: {original} -> {decisao.Tamanho} (largura {largura:0.##}, maior palavra {maior:0.##})" +
                            (decisao.NaoCabeNoMinimo ? " [nao cabe nem no minimo]" : string.Empty));
                    }
                }

                if (Estados.Count > 4096)
                {
                    Estados.Clear();
                }

                Estados[id] = new Estado { Texto = texto, Original = original, Aplicado = c.fontSize, Largura = largura };
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AutoAjuste] Falha em {c.name}: {ex.Message}");
            }
        }

        private static float MedirMaiorPalavra(TMP_Text c, List<string> palavras)
        {
            float maior = 0f;
            int limite = Math.Min(palavras.Count, 24);
            for (int i = 0; i < limite; i++)
            {
                float w = c.GetPreferredValues(palavras[i], LarguraSemQuebra, LarguraSemQuebra).x;
                if (w > maior)
                {
                    maior = w;
                }
            }

            return maior;
        }

        /// <summary>Chamado por Plugin.Update: reavalia componentes cujo layout ainda nao estava pronto.</summary>
        public static void ProcessarPendentes()
        {
            if (Pendentes.Count == 0)
            {
                return;
            }

            var copia = new List<KeyValuePair<TMP_Text, int>>(Pendentes);
            Pendentes.Clear();
            foreach (KeyValuePair<TMP_Text, int> p in copia)
            {
                if (p.Key != null && p.Key.isActiveAndEnabled)
                {
                    AvaliarInterno(p.Key, p.Value);
                }
            }
        }
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
    internal static class PatchTmpTextSetterAutoAjuste
    {
        [HarmonyPostfix]
        private static void Postfix(TMP_Text __instance)
        {
            AutoAjusteMod.Avaliar(__instance);
        }
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.SetText), typeof(string), typeof(bool))]
    internal static class PatchTmpSetTextAutoAjuste
    {
        [HarmonyPostfix]
        private static void Postfix(TMP_Text __instance)
        {
            AutoAjusteMod.Avaliar(__instance);
        }
    }

    [HarmonyPatch(typeof(TextMeshPro), "OnEnable")]
    internal static class PatchTextMeshProOnEnableAutoAjuste
    {
        // Prioridade baixa: roda depois do postfix de traducao.
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(TextMeshPro __instance)
        {
            AutoAjusteMod.Avaliar(__instance);
        }
    }

    [HarmonyPatch(typeof(TextMeshProUGUI), "OnEnable")]
    internal static class PatchTextMeshProUguiOnEnableAutoAjuste
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(TextMeshProUGUI __instance)
        {
            AutoAjusteMod.Avaliar(__instance);
        }
    }
}
