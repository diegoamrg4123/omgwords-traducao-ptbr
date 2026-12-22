using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OmgWordsPtBr
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.diego.omgwords.ptbr";
        public const string PluginName = "OMG Words PT-BR";
        public const string PluginVersion = "0.3.1";

        public static ManualLogSource Log { get; private set; }
        public static ConfigMod Configuracao { get; private set; }
        public static string DiretorioPlugin { get; private set; }
        public static string PastaDados { get; private set; }
        public static Harmony InstanciaHarmony { get; private set; }

        private void Awake()
        {
            Log = Logger;
            Configuracao = new ConfigMod(Config);
            DiretorioPlugin = Path.GetDirectoryName(Info.Location) ?? Paths.PluginPath;
            PastaDados = Configuracao.ResolverPastaDados(DiretorioPlugin);

            Log.LogInfo($"{PluginName} v{PluginVersion} inicializando. Pasta de dados: {PastaDados}");

            // Antes de qualquer outro modulo: copia de seguranca dos saves.
            BackupSaves.ExecutarNaInicializacao();

            if (Configuracao.AtivarDicionario.Value)
            {
                DicionarioMod.Carregar(PastaDados);
            }
            else
            {
                Log.LogInfo("[Dicionario] Desativado por configuracao.");
            }

            if (Configuracao.AtivarLetras.Value)
            {
                LetrasMod.Carregar(PastaDados);
            }
            else
            {
                Log.LogInfo("[Letras] Desativado por configuracao.");
            }

            if (Configuracao.AtivarTraducao.Value)
            {
                string caminhoLog = Configuracao.ResolverCaminhoLogNaoTraduzidos(DiretorioPlugin);
                TraducaoMod.Carregar(PastaDados, caminhoLog, Configuracao.LogarTextosNaoTraduzidos.Value);
            }
            else
            {
                Log.LogInfo("[Traducao] Desativado por configuracao.");
            }

            InstanciaHarmony = new Harmony(PluginGuid);

            try
            {
                InstanciaHarmony.PatchAll(typeof(Plugin).Assembly);
                Log.LogInfo($"Harmony aplicado com sucesso ({PluginGuid}).");
            }
            catch (Exception ex)
            {
                Log.LogError($"Erro ao aplicar patches Harmony: {ex}");
            }

            if (Configuracao.AtivarFontes.Value)
            {
                FontesIntegracao.Inicializar(InstanciaHarmony, PastaDados, Log);
                FontesIntegracao.Aplicar(InstanciaHarmony, PastaDados, Log);
            }
            else
            {
                Log.LogInfo("[Fontes] Desativado por configuracao.");
            }

            SceneManager.sceneLoaded += AoCarregarCena;
        }

        private void Update()
        {
            TecladoDepuracao.Atualizar();
            AutoAjusteMod.ProcessarPendentes();
            CoberturaMod.Tick(Time.unscaledTime);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= AoCarregarCena;
        }

        private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
        {
            if (Configuracao != null && Configuracao.AtivarLetras.Value && LetrasMod.EstaCarregado)
            {
                LetrasMod.AplicarScriptableObjectsEmMemoria();
            }

            if (Configuracao != null && Configuracao.AtivarTraducao.Value)
            {
                TraducaoMod.AplicarRefsEmMemoria();
                SpritesEspacosMod.AplicarEmCena(Log);
            }

            if (Configuracao != null && Configuracao.AtivarFontes.Value)
            {
                FontesIntegracao.NotificarCenaCarregada(cena, modo, Log);
            }
        }
    }
}
