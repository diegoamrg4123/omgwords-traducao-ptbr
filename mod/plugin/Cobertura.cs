using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OmgWordsPtBr
{
    /// <summary>
    /// Cobre caminhos de texto que o hook de TMP_Text.text nao pega: componentes UnityEngine.UI.Text e
    /// TextMesh (setters) e uma varredura periodica leve de todo componente ativo, que traduz qualquer
    /// texto conhecido que tenha sido atribuido por outro caminho (campo serializado, SetCharArray,
    /// overloads de SetText, prefab ativado antes do plugin etc.).
    /// </summary>
    public static class CoberturaMod
    {
        private static readonly Dictionary<int, string> VistoPorId = new Dictionary<int, string>();
        private static float _proximaVarredura;
        private static int _traduzidosPelaVarredura;

        public static int TraduzidosPelaVarredura => _traduzidosPelaVarredura;

        public static void Tick(float agora)
        {
            ConfigMod cfg = Plugin.Configuracao;
            if (cfg == null || !cfg.AtivarTraducao.Value || !cfg.VarreduraAtiva.Value || TraducaoMod.Motor == null)
            {
                return;
            }

            if (agora < _proximaVarredura)
            {
                return;
            }

            _proximaVarredura = agora + Math.Max(0.25f, cfg.VarreduraIntervalo.Value);

            try
            {
                TMP_Text[] tmps = UnityEngine.Object.FindObjectsOfType<TMP_Text>();
                for (int i = 0; i < tmps.Length; i++)
                {
                    VarrerTmp(tmps[i], cfg);
                }

                Text[] uis = UnityEngine.Object.FindObjectsOfType<Text>();
                for (int i = 0; i < uis.Length; i++)
                {
                    VarrerTextoUi(uis[i], cfg);
                }

                TextMesh[] meshes = UnityEngine.Object.FindObjectsOfType<TextMesh>();
                for (int i = 0; i < meshes.Length; i++)
                {
                    VarrerTextMesh(meshes[i], cfg);
                }

                if (VistoPorId.Count > 8192)
                {
                    VistoPorId.Clear();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Cobertura] Falha na varredura: {ex.Message}");
            }
        }

        private static bool JaVisto(int id, string texto)
        {
            return VistoPorId.TryGetValue(id, out string anterior) && string.Equals(anterior, texto, StringComparison.Ordinal);
        }

        private static void VarrerTmp(TMP_Text c, ConfigMod cfg)
        {
            if (c == null || TraducaoMod.DeveIgnorarComponente(c))
            {
                return;
            }

            int id = c.GetInstanceID();
            string atual = c.text;
            if (JaVisto(id, atual))
            {
                return;
            }

            string novo = TraducaoMod.TraduzirComGuarda(atual, c);
            if (!string.Equals(novo, atual, StringComparison.Ordinal))
            {
                if (cfg.VarreduraLogar.Value)
                {
                    Plugin.Log?.LogInfo($"[Cobertura] Varredura traduziu {c.GetType().Name} '{Resumo(atual)}' em {AutoAjusteMod.CaminhoHierarquia(c)}");
                }

                _traduzidosPelaVarredura++;
                c.text = novo;
                atual = c.text;
            }
            else if (cfg.VarreduraLogar.Value && !string.IsNullOrWhiteSpace(atual) && !TraducaoMod.Motor.EhTextoTraduzido(atual) && !MotorTraducao.EhNaoTraduzivel(atual))
            {
                Plugin.Log?.LogInfo($"[Cobertura] Sem traducao: {c.GetType().Name} '{Resumo(atual)}' em {AutoAjusteMod.CaminhoHierarquia(c)}");
            }

            VistoPorId[id] = atual;
            AutoAjusteMod.Avaliar(c);
        }

        private static void VarrerTextoUi(Text c, ConfigMod cfg)
        {
            if (c == null || c.GetComponentInParent<InputField>() != null || c.GetComponentInParent<TMP_InputField>() != null)
            {
                return;
            }

            int id = c.GetInstanceID();
            string atual = c.text;
            if (JaVisto(id, atual))
            {
                return;
            }

            string novo = TraducaoMod.TraduzirComGuarda(atual);
            if (!string.Equals(novo, atual, StringComparison.Ordinal))
            {
                if (cfg.VarreduraLogar.Value)
                {
                    Plugin.Log?.LogInfo($"[Cobertura] Varredura traduziu UI.Text '{Resumo(atual)}' em {AutoAjusteMod.CaminhoHierarquia(c)}");
                }

                _traduzidosPelaVarredura++;
                c.text = novo;
                atual = c.text;
            }

            VistoPorId[id] = atual;
        }

        private static void VarrerTextMesh(TextMesh c, ConfigMod cfg)
        {
            if (c == null)
            {
                return;
            }

            int id = c.GetInstanceID();
            string atual = c.text;
            if (JaVisto(id, atual))
            {
                return;
            }

            string novo = TraducaoMod.TraduzirComGuarda(atual);
            if (!string.Equals(novo, atual, StringComparison.Ordinal))
            {
                if (cfg.VarreduraLogar.Value)
                {
                    Plugin.Log?.LogInfo($"[Cobertura] Varredura traduziu TextMesh '{Resumo(atual)}' em {AutoAjusteMod.CaminhoHierarquia(c)}");
                }

                _traduzidosPelaVarredura++;
                c.text = novo;
                atual = c.text;
            }

            VistoPorId[id] = atual;
        }

        public static string Resumo(string texto)
        {
            if (texto == null)
            {
                return string.Empty;
            }

            string t = texto.Replace("\r", "\\r").Replace("\n", "\\n");
            return t.Length <= 80 ? t : t.Substring(0, 80) + "...";
        }
    }

    [HarmonyPatch(typeof(Text), nameof(Text.text), MethodType.Setter)]
    internal static class PatchUiTextSetter
    {
        [HarmonyPrefix]
        private static void Prefix(Text __instance, ref string value)
        {
            if (__instance != null && (__instance.GetComponentInParent<InputField>() != null || __instance.GetComponentInParent<TMP_InputField>() != null))
            {
                return;
            }

            value = TraducaoMod.TraduzirComGuarda(value);
        }
    }

    [HarmonyPatch(typeof(TextMesh), nameof(TextMesh.text), MethodType.Setter)]
    internal static class PatchTextMeshSetter
    {
        [HarmonyPrefix]
        private static void Prefix(ref string value)
        {
            value = TraducaoMod.TraduzirComGuarda(value);
        }
    }
}
