using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace OmgWordsPtBr
{
    /// <summary>
    /// Ponto de extensao para o modulo de fontes (mod/plugin/Fontes/).
    /// Permite acoplar a carga de fontes TMP com acentos e sprites de pecas (C cedilha)
    /// sem editar outros arquivos.
    /// </summary>
    public static class FontesIntegracao
    {
        /// <summary>
        /// Delegate opcional que o modulo de fontes pode registrar durante a inicializacao.
        /// </summary>
        public static Action<Harmony, string, ManualLogSource> AoInicializar;

        /// <summary>
        /// Delegate opcional chamado quando recursos e cenas sao carregados.
        /// </summary>
        public static Action<string, ManualLogSource> AoAplicar;

        /// <summary>
        /// Delegate opcional chamado a cada cena carregada.
        /// </summary>
        public static Action<Scene, LoadSceneMode> AoCarregarCena;

        private static bool _inicializado;

        public static void Inicializar(Harmony harmony, string pastaDados, ManualLogSource log)
        {
            if (_inicializado)
            {
                return;
            }

            _inicializado = true;

            try
            {
                if (AoInicializar != null)
                {
                    AoInicializar(harmony, pastaDados, log);
                    return;
                }

                TentarInvocarMetodoModuloFontes("Inicializar", harmony, pastaDados, log);
            }
            catch (Exception ex)
            {
                log?.LogError($"[Fontes] Erro ao inicializar modulo de fontes: {ex}");
            }
        }

        public static void Aplicar(Harmony harmony, string pastaDados, ManualLogSource log)
        {
            try
            {
                if (AoAplicar != null)
                {
                    AoAplicar(pastaDados, log);
                    return;
                }

                bool invocado = TentarInvocarMetodoModuloFontes("Aplicar", harmony, pastaDados, log);
                if (!invocado)
                {
                    log?.LogInfo("[Fontes] Modulo de fontes ainda nao conectado; ponto de extensao pronto.");
                }
            }
            catch (Exception ex)
            {
                log?.LogError($"[Fontes] Erro ao aplicar modulo de fontes: {ex}");
            }
        }

        public static void NotificarCenaCarregada(Scene cena, LoadSceneMode modo, ManualLogSource log)
        {
            try
            {
                AoCarregarCena?.Invoke(cena, modo);
            }
            catch (Exception ex)
            {
                log?.LogError($"[Fontes] Erro ao processar troca de cena no modulo de fontes: {ex}");
            }
        }

        private static bool TentarInvocarMetodoModuloFontes(string nomeMetodo, Harmony harmony, string pastaDados, ManualLogSource log)
        {
            Assembly asm = typeof(FontesIntegracao).Assembly;
            string[] nomesCandidatos =
            {
                "OmgWordsPtBr.Fontes.Fontes",
                "OmgWordsPtBr.Fontes",
                "OmgWordsPtBr.Fontes.FontesMod",
                "OmgWordsPtBr.FontesMod",
                "OmgWordsPtBr.Fontes.CarregadorFontes"
            };

            for (int i = 0; i < nomesCandidatos.Length; i++)
            {
                Type tipo = asm.GetType(nomesCandidatos[i], throwOnError: false);
                if (tipo == null)
                {
                    continue;
                }

                MethodInfo metodo = tipo.GetMethod(
                    nomeMetodo,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

                if (metodo == null)
                {
                    continue;
                }

                ParameterInfo[] parametros = metodo.GetParameters();
                object[] args = ResolverArgumentos(parametros, harmony, pastaDados, log);
                if (args == null)
                {
                    continue;
                }

                metodo.Invoke(null, args);
                log?.LogInfo($"[Fontes] Invocado {tipo.FullName}.{nomeMetodo}().");
                return true;
            }

            return false;
        }

        private static object[] ResolverArgumentos(ParameterInfo[] parametros, Harmony harmony, string pastaDados, ManualLogSource log)
        {
            object[] valores = new object[parametros.Length];
            for (int i = 0; i < parametros.Length; i++)
            {
                Type tipo = parametros[i].ParameterType;
                if (tipo == typeof(string))
                {
                    valores[i] = pastaDados;
                }
                else if (tipo == typeof(ManualLogSource))
                {
                    valores[i] = log;
                }
                else if (tipo == typeof(Harmony))
                {
                    valores[i] = harmony;
                }
                else
                {
                    return null;
                }
            }

            return valores;
        }
    }
}
