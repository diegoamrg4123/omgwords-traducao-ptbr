using System;
using System.Globalization;
using HarmonyLib;

namespace OmgWordsPtBr
{
    /// <summary>
    /// Logica pura de formatacao numerica PT-BR para substituir StringExtension.BigNumberFormat:
    /// usa ponto (.) como separador de milhar e virgula (,) como separador decimal,
    /// mantendo os sufixos em ingles (" Million", " Billion", " Trillion", "Infinity")
    /// para que os padroes de traducao existentes (padroes.json / exatos.json) continuem casando.
    /// </summary>
    public static class LogicaNumeros
    {
        public static string FormatarGrande(int valor)
        {
            if (valor < 10000000)
            {
                int b = valor;
                string texto = string.Empty;
                while (b > 999)
                {
                    int num = (b / 1000) * 1000;
                    texto = "<mspace=0.6em>" + (b - num).ToString("000", CultureInfo.InvariantCulture) + texto;
                    texto = "<mspace=0.3em>." + texto;
                    b = num / 1000;
                }
                return "<mspace=0.6em>" + b.ToString(CultureInfo.InvariantCulture) + texto;
            }

            if (valor < 1000000000)
            {
                return ((float)valor / 1000000f).ToString("0", CultureInfo.InvariantCulture) + " Million";
            }

            return FormatarDecimalPtBr((float)valor / 1000000000f, "G3") + " Billion";
        }

        public static string FormatarGrande(float valor)
        {
            if (float.IsInfinity(valor) || float.IsNaN(valor))
            {
                return "Infinity";
            }

            if (valor < 10000000f)
            {
                float b = valor;
                string texto = string.Empty;
                while (b > 999f)
                {
                    int num = (int)Math.Floor(b / 1000f) * 1000;
                    texto = "<mspace=0.6em>" + (b - (float)num).ToString("000", CultureInfo.InvariantCulture) + texto;
                    texto = "<mspace=0.3em>." + texto;
                    b = num / 1000;
                }
                return "<mspace=0.6em>" + FormatarDecimalPtBr(b, null) + texto;
            }

            if (valor < 1E+09f)
            {
                return FormatarDecimalPtBr(valor / 1000000f, "G3") + " Million";
            }

            if (valor < 1E+12f)
            {
                return FormatarDecimalPtBr(valor / 1E+09f, "G3") + " Billion";
            }

            if (valor < 1E+15f)
            {
                return FormatarDecimalPtBr(valor / 1E+12f, "G3") + " Trillion";
            }

            return FormatarDecimalPtBr(valor, null);
        }

        private static string FormatarDecimalPtBr(float valor, string formato)
        {
            string s = string.IsNullOrEmpty(formato)
                ? valor.ToString(CultureInfo.InvariantCulture)
                : valor.ToString(formato, CultureInfo.InvariantCulture);
            return s.Replace('.', ',');
        }
    }

    [HarmonyPatch(typeof(StringExtension), nameof(StringExtension.BigNumberFormat), new[] { typeof(int) })]
    internal static class PatchBigNumberFormatInt
    {
        private static bool Prefix(int b, ref string __result)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return true;
            }

            __result = LogicaNumeros.FormatarGrande(b);
            return false;
        }
    }

    [HarmonyPatch(typeof(StringExtension), nameof(StringExtension.BigNumberFormat), new[] { typeof(float) })]
    internal static class PatchBigNumberFormatFloat
    {
        private static bool Prefix(float b, ref string __result)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return true;
            }

            __result = LogicaNumeros.FormatarGrande(b);
            return false;
        }
    }
}
