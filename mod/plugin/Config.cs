using System;
using System.IO;
using BepInEx.Configuration;

namespace OmgWordsPtBr
{
    public enum ModoPecasRemovidas
    {
        ZerarPontos,
        ConverterParaCuringa,
        Manter
    }

    public sealed class ConfigMod
    {
        public ConfigEntry<bool> AtivarDicionario { get; }
        public ConfigEntry<bool> AtivarLetras { get; }
        public ConfigEntry<bool> AtivarTraducao { get; }
        public ConfigEntry<bool> AtivarFontes { get; }
        public ConfigEntry<bool> AtivarCompatibilidadeSaves { get; }
        public ConfigEntry<bool> AtivarPatchTutorial { get; }
        public ConfigEntry<ModoPecasRemovidas> ModoSavePecasRemovidas { get; }
        public ConfigEntry<bool> LogarTextosNaoTraduzidos { get; }
        public ConfigEntry<string> ArquivoLogNaoTraduzidos { get; }
        public ConfigEntry<string> PastaDadosOverride { get; }
        public ConfigEntry<string> TutorialPalavra1 { get; }
        public ConfigEntry<string> TutorialPalavra2 { get; }

        public ConfigEntry<bool> BackupSavesAtivo { get; }
        public ConfigEntry<int> BackupSavesManter { get; }
        public ConfigEntry<bool> AutoAjusteAtivo { get; }
        public ConfigEntry<float> AutoAjusteRazaoMinima { get; }
        public ConfigEntry<float> AutoAjustePasso { get; }
        public ConfigEntry<string> AutoAjusteExcecoes { get; }
        public ConfigEntry<bool> AutoAjusteLogar { get; }
        public ConfigEntry<bool> VarreduraAtiva { get; }
        public ConfigEntry<float> VarreduraIntervalo { get; }
        public ConfigEntry<bool> VarreduraLogar { get; }
        public ConfigEntry<bool> DepurarTeclado { get; }
        public ConfigEntry<bool> PontoVirgulaComoCedilha { get; }

        public ConfigMod(ConfigFile config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            AtivarDicionario = config.Bind(
                "Modulos",
                "AtivarDicionario",
                true,
                "Substitui o dicionario do jogo por wordlist_ptbr.txt e normaliza acentos e cedilha.");

            AtivarLetras = config.Bind(
                "Modulos",
                "AtivarLetras",
                true,
                "Aplica letras.json (pontos, frequencias de saco, alfabeto, vogais, teclado com C cedilha).");

            AtivarTraducao = config.Bind(
                "Modulos",
                "AtivarTraducao",
                true,
                "Aplica traducoes de ScriptableObjects (refs.json) e textos TextMeshPro (exatos.json e padroes.json).");

            AtivarFontes = config.Bind(
                "Modulos",
                "AtivarFontes",
                true,
                "Ativa o ponto de integracao de fontes e sprites com acentos/C cedilha.");

            AtivarCompatibilidadeSaves = config.Bind(
                "Modulos",
                "AtivarCompatibilidadeSaves",
                true,
                "Trata pecas desconhecidas (ex.: K, W, Y) e contadores ao carregar saves existentes, sem apagar arquivos.");

            AtivarPatchTutorial = config.Bind(
                "Modulos",
                "AtivarPatchTutorial",
                true,
                "Adapta o tutorial da rodada 1 (originalmente BOOK/WORDS) para palavras em portugues compativeis com o saco PT-BR.");

            ModoSavePecasRemovidas = config.Bind(
                "Saves",
                "ModoPecasRemovidas",
                ModoPecasRemovidas.ZerarPontos,
                "Como tratar pecas de saves antigos cuja letra nao existe no saco PT-BR: ZerarPontos, ConverterParaCuringa ou Manter.");

            LogarTextosNaoTraduzidos = config.Bind(
                "Depuracao",
                "LogarTextosNaoTraduzidos",
                false,
                "Registra em arquivo textos de UI que passaram pelo tradutor sem correspondencia em exatos.json ou padroes.json.");

            ArquivoLogNaoTraduzidos = config.Bind(
                "Depuracao",
                "ArquivoLogNaoTraduzidos",
                "nao_traduzidos.txt",
                "Caminho relativo a pasta do plugin (ou absoluto) para salvar textos nao traduzidos quando o log estiver ativo.");

            BackupSavesAtivo = config.Bind(
                "Saves",
                "BackupAutomatico",
                true,
                "Ao iniciar o jogo, copia TournamentDataDemo e LifeTimeDataDemo para backups_mod_ptbr/<data hora>/ ao lado dos saves.");

            BackupSavesManter = config.Bind(
                "Saves",
                "BackupCopiasMantidas",
                20,
                new ConfigDescription(
                    "Quantas copias de backup manter (as mais antigas feitas pelo proprio mod sao apagadas).",
                    new AcceptableValueRange<int>(1, 500)));

            AutoAjusteAtivo = config.Bind(
                "AutoAjuste",
                "Ativar",
                true,
                "Reduz o tamanho da fonte de um texto traduzido quando alguma palavra nao cabe na largura do componente (evita quebrar palavras no meio).");

            AutoAjusteRazaoMinima = config.Bind(
                "AutoAjuste",
                "RazaoMinima",
                0.6f,
                new ConfigDescription(
                    "Menor tamanho permitido como fracao do tamanho original (0.6 = 60%).",
                    new AcceptableValueRange<float>(0.2f, 1f)));

            AutoAjustePasso = config.Bind(
                "AutoAjuste",
                "PassoDoTamanho",
                0f,
                "Passo de arredondamento do tamanho da fonte (0 = automatico: 1 para tamanho 8 ou maior, 0.5 abaixo disso). Fontes pixel borram em tamanhos fracionarios.");

            AutoAjusteExcecoes = config.Bind(
                "AutoAjuste",
                "Excecoes",
                string.Empty,
                "Lista separada por virgula de trechos do caminho do objeto na hierarquia (ex.: 'ResignButton,Tooltip') que nao devem ser ajustados.");

            AutoAjusteLogar = config.Bind(
                "AutoAjuste",
                "Logar",
                false,
                "Registra no log cada ajuste de tamanho (caminho do objeto, tamanho antigo e novo).");

            VarreduraAtiva = config.Bind(
                "Cobertura",
                "VarreduraAtiva",
                true,
                "Varre periodicamente os componentes de texto ativos e traduz textos conhecidos que escaparam dos hooks.");

            VarreduraIntervalo = config.Bind(
                "Cobertura",
                "VarreduraIntervaloSegundos",
                1.0f,
                "Intervalo entre varreduras (minimo 0.25).");

            VarreduraLogar = config.Bind(
                "Cobertura",
                "Logar",
                false,
                "Registra o que a varredura traduziu (mostra por qual caminho o texto escapou) e os textos visiveis sem traducao, com o caminho do objeto.");

            DepurarTeclado = config.Bind(
                "Depuracao",
                "DepurarTeclado",
                false,
                "Registra no log as teclas recebidas (inputString, KeyCodes, decisao do mod). Use para testar o C cedilha no teclado.");

            PontoVirgulaComoCedilha = config.Bind(
                "Teclado",
                "PontoVirgulaComoCedilha",
                true,
                "Aceita a tecla KeyCode.Semicolon como C cedilha quando o sistema nao enviar o caractere (ex.: layout sem Ç).");

            PastaDadosOverride = config.Bind(
                "Avancado",
                "PastaDadosOverride",
                string.Empty,
                "Opcional: caminho alternativo para a pasta de dados (padrao: subpasta 'dados' ao lado da DLL do plugin).");

            TutorialPalavra1 = config.Bind(
                "Tutorial",
                "Palavra1",
                "CASA",
                "Palavra de 4 letras da rodada 1 do tutorial (formara um plural/extensao de 5 letras com a ultima letra da Palavra2).");

            TutorialPalavra2 = config.Bind(
                "Tutorial",
                "Palavra2",
                "NOTAS",
                "Palavra de 5 letras da rodada 1 do tutorial (a ultima letra completa a Palavra1 horizontalmente).");
        }

        public string ResolverPastaDados(string diretorioPlugin)
        {
            if (!string.IsNullOrWhiteSpace(PastaDadosOverride.Value))
            {
                return PastaDadosOverride.Value.Trim();
            }

            return Path.Combine(diretorioPlugin, "dados");
        }

        public string ResolverCaminhoLogNaoTraduzidos(string diretorioPlugin)
        {
            string valor = ArquivoLogNaoTraduzidos.Value;
            if (string.IsNullOrWhiteSpace(valor))
            {
                valor = "nao_traduzidos.txt";
            }

            return Path.IsPathRooted(valor) ? valor : Path.Combine(diretorioPlugin, valor);
        }
    }
}
