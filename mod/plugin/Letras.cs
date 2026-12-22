using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace OmgWordsPtBr
{
    public sealed class EntradaFrequencia
    {
        [JsonProperty("letter")]
        public string Letter { get; set; }

        [JsonProperty("frequency")]
        public int Frequency { get; set; }
    }

    public sealed class PosicaoLetraTutorial
    {
        [JsonProperty("x")]
        public int X { get; set; }

        [JsonProperty("y")]
        public int Y { get; set; }

        [JsonProperty("letter")]
        public string Letter { get; set; }
    }

    public sealed class EntradaOrdemTutorial
    {
        [JsonProperty("letter")]
        public string Letter { get; set; }

        [JsonProperty("occurrence")]
        public int Occurrence { get; set; }

        [JsonProperty("sort_order")]
        public float SortOrder { get; set; }
    }

    public sealed class DadosTutorialLetras
    {
        [JsonProperty("palavra1")]
        public string Palavra1 { get; set; }

        [JsonProperty("palavra2")]
        public string Palavra2 { get; set; }

        [JsonProperty("palavra_cruzada")]
        public string PalavraCruzada { get; set; }

        [JsonProperty("posicoes_palavra1")]
        public List<PosicaoLetraTutorial> PosicoesPalavra1 { get; set; }

        [JsonProperty("posicoes_palavra2")]
        public List<PosicaoLetraTutorial> PosicoesPalavra2 { get; set; }

        [JsonProperty("sort_order")]
        public List<EntradaOrdemTutorial> SortOrder { get; set; }
    }

    public sealed class DadosLetras
    {
        [JsonProperty("versao")]
        public int Versao { get; set; }

        [JsonProperty("pontos")]
        public Dictionary<string, int> Pontos { get; set; }

        [JsonProperty("frequencias")]
        public Dictionary<string, List<EntradaFrequencia>> Frequencias { get; set; }

        [JsonProperty("alfabeto")]
        public List<string> Alfabeto { get; set; }

        [JsonProperty("vogais")]
        public List<string> Vogais { get; set; }

        [JsonProperty("remover_letras")]
        public List<string> RemoverLetras { get; set; }

        // Campos extras presentes em letras.json
        [JsonProperty("multiletras")]
        public List<string> Multiletras { get; set; }

        [JsonProperty("bigramas")]
        public List<string> Bigramas { get; set; }

        [JsonProperty("the_mask_sufixos")]
        public List<string> TheMaskSufixos { get; set; }

        [JsonProperty("sufixos_the_mask")]
        public List<string> SufixosTheMask { get; set; }

        [JsonProperty("tutorial")]
        public DadosTutorialLetras Tutorial { get; set; }

        [JsonProperty("reliquias_letras")]
        public Dictionary<string, List<string>> ReliquiasLetras { get; set; }

        [JsonProperty("chefes_letras")]
        public Dictionary<string, List<string>> ChefesLetras { get; set; }
    }

    public static class LogicaLetras
    {
        public static DadosLetras CarregarDeArquivo(string caminhoArquivo)
        {
            if (string.IsNullOrWhiteSpace(caminhoArquivo) || !File.Exists(caminhoArquivo))
            {
                return null;
            }

            string json = File.ReadAllText(caminhoArquivo, Encoding.UTF8);
            return CarregarDeJson(json);
        }

        public static DadosLetras CarregarDeJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            DadosLetras dados = JsonConvert.DeserializeObject<DadosLetras>(json);
            if (dados == null)
            {
                return null;
            }

            dados.Pontos = dados.Pontos ?? new Dictionary<string, int>(StringComparer.Ordinal);
            dados.Frequencias = dados.Frequencias ?? new Dictionary<string, List<EntradaFrequencia>>(StringComparer.Ordinal);
            dados.Alfabeto = dados.Alfabeto ?? new List<string>();
            dados.Vogais = dados.Vogais ?? new List<string>();
            dados.RemoverLetras = dados.RemoverLetras ?? new List<string>();
            return dados;
        }

        public static int ObterPontosSeguro(IDictionary<string, int> pontos, string letra)
        {
            if (pontos == null || string.IsNullOrEmpty(letra))
            {
                return 0;
            }

            if (pontos.TryGetValue(letra, out int valor))
            {
                return valor;
            }

            return 0;
        }

        public static bool EhVogal(string letra, ICollection<string> vogais)
        {
            if (string.IsNullOrEmpty(letra) || vogais == null || vogais.Count == 0)
            {
                return false;
            }

            if (vogais.Contains(letra))
            {
                return true;
            }

            string maiuscula = letra.ToUpperInvariant();
            return vogais.Contains(maiuscula);
        }

        public static List<string> ObterBigramas(DadosLetras dados)
        {
            if (dados == null)
            {
                return new List<string>();
            }

            if (dados.Multiletras != null && dados.Multiletras.Count > 0)
            {
                return new List<string>(dados.Multiletras);
            }

            if (dados.Bigramas != null && dados.Bigramas.Count > 0)
            {
                return new List<string>(dados.Bigramas);
            }

            List<string> encontrados = new List<string>();
            HashSet<string> vistos = new HashSet<string>(StringComparer.Ordinal);

            if (dados.Frequencias != null && dados.Frequencias.TryGetValue("LinguistFrequency", out List<EntradaFrequencia> linguist))
            {
                for (int i = 0; i < linguist.Count; i++)
                {
                    string letra = linguist[i]?.Letter;
                    if (!string.IsNullOrEmpty(letra) && letra.Length > 1 && vistos.Add(letra))
                    {
                        encontrados.Add(letra);
                    }
                }
            }

            if (encontrados.Count == 0 && dados.Pontos != null)
            {
                foreach (string chave in dados.Pontos.Keys)
                {
                    if (!string.IsNullOrEmpty(chave) && chave.Length > 1 && vistos.Add(chave))
                    {
                        encontrados.Add(chave);
                    }
                }
            }

            return encontrados;
        }

        public static List<string> ObterSufixosTheMask(DadosLetras dados)
        {
            if (dados == null)
            {
                return null;
            }

            if (dados.TheMaskSufixos != null && dados.TheMaskSufixos.Count > 0)
            {
                return dados.TheMaskSufixos;
            }

            if (dados.SufixosTheMask != null && dados.SufixosTheMask.Count > 0)
            {
                return dados.SufixosTheMask;
            }

            return null;
        }

        public static bool PalavraCompativelComAlfabeto(string palavra, ICollection<string> alfabeto)
        {
            if (string.IsNullOrEmpty(palavra) || alfabeto == null || alfabeto.Count == 0)
            {
                return false;
            }

            string norm = LogicaDicionario.NormalizarPalavra(palavra);
            if (norm.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < norm.Length; i++)
            {
                char ch = norm[i];
                string maiuscula = ch == '\u00E7' ? "\u00C7" : char.ToUpperInvariant(ch).ToString();
                if (!alfabeto.Contains(maiuscula))
                {
                    return false;
                }
            }

            return true;
        }

        public static string FormatarListaSufixos(IList<string> sufixos, string conjuncao = "ou")
        {
            if (sufixos == null || sufixos.Count == 0)
            {
                return string.Empty;
            }

            List<string> limpos = new List<string>(sufixos.Count);
            for (int i = 0; i < sufixos.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(sufixos[i]))
                {
                    limpos.Add(sufixos[i].Trim().ToLowerInvariant());
                }
            }

            if (limpos.Count == 0)
            {
                return string.Empty;
            }

            if (limpos.Count == 1)
            {
                return limpos[0];
            }

            return string.Join(", ", limpos.Take(limpos.Count - 1)) + " " + conjuncao + " " + limpos[limpos.Count - 1];
        }

        /// <summary>
        /// Mapeia caracteres digitados (Input.inputString) para uma letra valida do alfabeto PT-BR.
        /// Suporta c cedilha (ABNT2 / US-Int) e remove acentos acidentais (ex.: a agudo -> A).
        /// </summary>
        public static string MapearEntradaTeclado(string inputString, ICollection<string> alfabetoPermitido)
        {
            if (string.IsNullOrEmpty(inputString) || alfabetoPermitido == null || alfabetoPermitido.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < inputString.Length; i++)
            {
                char ch = inputString[i];
                if (char.IsControl(ch) || char.IsWhiteSpace(ch))
                {
                    continue;
                }

                string normalizada = LogicaDicionario.NormalizarPalavra(ch.ToString());
                if (normalizada.Length != 1)
                {
                    continue;
                }

                string maiuscula = normalizada == "\u00E7" ? "\u00C7" : normalizada.ToUpperInvariant();
                if (alfabetoPermitido.Contains(maiuscula))
                {
                    return maiuscula;
                }
            }

            return null;
        }
    }

    public static class LetrasMod
    {
        private static readonly HashSet<int> _frequenciasAplicadasIds = new HashSet<int>();
        private static readonly HashSet<int> _alfabetoSoupAplicadosIds = new HashSet<int>();
        private static readonly HashSet<int> _refsLetrasAplicadosIds = new HashSet<int>();

        public static DadosLetras Dados { get; private set; }
        public static HashSet<string> VogaisSet { get; private set; }
        public static HashSet<string> AlfabetoSet { get; private set; }
        public static List<string> BigramasResolvidos { get; private set; }

        public static bool EstaCarregado => Dados != null && Dados.Pontos != null && Dados.Pontos.Count > 0;

        public static bool Carregar(string pastaDados)
        {
            string caminho = Path.Combine(pastaDados, "letras.json");
            if (!File.Exists(caminho))
            {
                Plugin.Log?.LogWarning($"[Letras] Arquivo nao encontrado: {caminho}. Mantendo letras e frequencias originais.");
                Dados = null;
                return false;
            }

            try
            {
                DadosLetras dados = LogicaLetras.CarregarDeArquivo(caminho);
                if (dados == null)
                {
                    Plugin.Log?.LogWarning($"[Letras] Arquivo invalido ou vazio: {caminho}.");
                    Dados = null;
                    return false;
                }

                Dados = dados;
                VogaisSet = new HashSet<string>(dados.Vogais ?? new List<string>(), StringComparer.Ordinal);
                AlfabetoSet = new HashSet<string>(dados.Alfabeto ?? new List<string>(), StringComparer.Ordinal);
                BigramasResolvidos = LogicaLetras.ObterBigramas(dados);

                Plugin.Log?.LogInfo(
                    $"[Letras] Carregado {caminho}: {dados.Pontos.Count} pontos, " +
                    $"{dados.Frequencias.Count} frequencias, {dados.Alfabeto.Count} letras no alfabeto, " +
                    $"{dados.Vogais.Count} vogais, {BigramasResolvidos.Count} bigramas.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Letras] Falha ao carregar {caminho}: {ex}");
                Dados = null;
                return false;
            }
        }

        public static int ObterPontosSeguro(string letra)
        {
            if (LookupManager.I != null && LookupManager.I.LetterPoints != null)
            {
                return LogicaLetras.ObterPontosSeguro(LookupManager.I.LetterPoints, letra);
            }

            return LogicaLetras.ObterPontosSeguro(Dados?.Pontos, letra);
        }

        public static bool GarantirFrequenciaAtualizada(RefTileFrequency obj)
        {
            if (!EstaCarregado || obj == null || string.IsNullOrEmpty(obj.name))
            {
                return false;
            }

            int id = obj.GetInstanceID();
            if (_frequenciasAplicadasIds.Contains(id))
            {
                return false;
            }

            if (Dados.Frequencias.TryGetValue(obj.name, out List<EntradaFrequencia> entradas) && entradas != null)
            {
                List<LetterFreqPoints> novaLista = new List<LetterFreqPoints>(entradas.Count);
                for (int j = 0; j < entradas.Count; j++)
                {
                    EntradaFrequencia e = entradas[j];
                    if (e == null || string.IsNullOrEmpty(e.Letter) || e.Frequency <= 0)
                    {
                        continue;
                    }

                    novaLista.Add(new LetterFreqPoints
                    {
                        letter = e.Letter,
                        frequency = e.Frequency
                    });
                }

                obj.TileFrequency = novaLista;
                _frequenciasAplicadasIds.Add(id);
                return true;
            }

            return false;
        }

        public static void AplicarScriptableObjectsEmMemoria()
        {
            if (!EstaCarregado)
            {
                return;
            }

            // Garante que todos os RefTileFrequency em Resources estejam carregados em memoria.
            Resources.LoadAll<RefTileFrequency>(string.Empty);
            RefTileFrequency[] frequencias = Resources.FindObjectsOfTypeAll<RefTileFrequency>();
            int aplicadasFreq = 0;

            for (int i = 0; i < frequencias.Length; i++)
            {
                if (GarantirFrequenciaAtualizada(frequencias[i]))
                {
                    aplicadasFreq++;
                }
            }

            // Atualiza o alfabeto interno de RefRelicAlphabetSoup.
            int aplicadasSoup = 0;
            if (Dados.Alfabeto != null && Dados.Alfabeto.Count > 0)
            {
                var fieldAlphabet = AccessTools.Field(typeof(RefRelicAlphabetSoup), "Alphabet");
                if (fieldAlphabet != null)
                {
                    RefRelicAlphabetSoup[] sopas = Resources.FindObjectsOfTypeAll<RefRelicAlphabetSoup>();
                    for (int i = 0; i < sopas.Length; i++)
                    {
                        RefRelicAlphabetSoup sopa = sopas[i];
                        if (sopa != null && _alfabetoSoupAplicadosIds.Add(sopa.GetInstanceID()))
                        {
                            fieldAlphabet.SetValue(sopa, new List<string>(Dados.Alfabeto));
                            aplicadasSoup++;
                        }
                    }
                }
            }

            // Atualiza TriggerLetters / DisabledLetters fornecidos em letras.json.
            int aplicadasExtras = AplicarListasLetrasEmRefs();

            if (aplicadasFreq > 0 || aplicadasSoup > 0 || aplicadasExtras > 0)
            {
                Plugin.Log?.LogInfo(
                    $"[Letras] ScriptableObjects atualizados: {aplicadasFreq}/{frequencias.Length} RefTileFrequency, " +
                    $"{aplicadasSoup} RefRelicAlphabetSoup, {aplicadasExtras} ajustes de letras em reliquias/chefes.");
            }
        }

        private static int AplicarListasLetrasEmRefs()
        {
            int total = 0;
            bool temReliquias = Dados.ReliquiasLetras != null && Dados.ReliquiasLetras.Count > 0;
            bool temChefes = Dados.ChefesLetras != null && Dados.ChefesLetras.Count > 0;

            if (!temReliquias && !temChefes)
            {
                return 0;
            }

            ScriptableObject[] todos = Resources.FindObjectsOfTypeAll<ScriptableObject>();
            for (int i = 0; i < todos.Length; i++)
            {
                ScriptableObject obj = todos[i];
                if (obj == null || string.IsNullOrEmpty(obj.name))
                {
                    continue;
                }

                int id = obj.GetInstanceID();
                if (_refsLetrasAplicadosIds.Contains(id))
                {
                    continue;
                }

                bool aplicou = false;

                if (temReliquias && Dados.ReliquiasLetras.TryGetValue(obj.name, out List<string> triggerLetters))
                {
                    var field = AccessTools.Field(obj.GetType(), "TriggerLetters");
                    if (field != null && field.FieldType == typeof(List<string>))
                    {
                        field.SetValue(obj, new List<string>(triggerLetters));
                        aplicou = true;
                    }
                }

                if (temChefes && Dados.ChefesLetras.TryGetValue(obj.name, out List<string> disabledLetters))
                {
                    var field = AccessTools.Field(obj.GetType(), "DisabledLetters");
                    if (field != null && field.FieldType == typeof(List<string>))
                    {
                        field.SetValue(obj, new List<string>(disabledLetters));
                        aplicou = true;
                    }
                }

                if (aplicou)
                {
                    _refsLetrasAplicadosIds.Add(id);
                    total++;
                }
            }

            return total;
        }

        public static void ResolverPalavrasTutorial(out string palavra1, out string palavra2)
        {
            palavra1 = Dados?.Tutorial?.Palavra1;
            palavra2 = Dados?.Tutorial?.Palavra2;

            if (string.IsNullOrWhiteSpace(palavra1) && Plugin.Configuracao != null)
            {
                palavra1 = Plugin.Configuracao.TutorialPalavra1.Value;
            }

            if (string.IsNullOrWhiteSpace(palavra2) && Plugin.Configuracao != null)
            {
                palavra2 = Plugin.Configuracao.TutorialPalavra2.Value;
            }

            palavra1 = string.IsNullOrWhiteSpace(palavra1) ? "CASA" : palavra1.Trim().ToUpperInvariant();
            palavra2 = string.IsNullOrWhiteSpace(palavra2) ? "NOTAS" : palavra2.Trim().ToUpperInvariant();

            if (palavra1.Length != 4)
            {
                palavra1 = "CASA";
            }

            if (palavra2.Length != 5)
            {
                palavra2 = "NOTAS";
            }
        }
    }

    [HarmonyPatch(typeof(LookupManager), "Awake")]
    internal static class PatchLookupManagerLetras
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.High)]
        private static void Postfix(LookupManager __instance)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return;
            }

            if (__instance == null || !LetrasMod.EstaCarregado || __instance.Dictionary == null)
            {
                return;
            }

            Dictionary<string, int> novosPontos = new Dictionary<string, int>(LetrasMod.Dados.Pontos, StringComparer.Ordinal);
            __instance.LetterPoints = novosPontos;
            Plugin.Log?.LogInfo($"[Letras] LookupManager.LetterPoints substituido ({novosPontos.Count} entradas).");
        }
    }

    [HarmonyPatch(typeof(Orchestrator), "Awake")]
    internal static class PatchOrchestratorLetras
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            if (Plugin.Configuracao != null && Plugin.Configuracao.AtivarLetras.Value && LetrasMod.EstaCarregado)
            {
                LetrasMod.AplicarScriptableObjectsEmMemoria();
            }
        }
    }

    [HarmonyPatch(typeof(Tile), nameof(Tile.IsVowel), MethodType.Getter)]
    internal static class PatchTileIsVowel
    {
        [HarmonyPrefix]
        private static bool Prefix(Tile __instance, ref bool __result)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.VogaisSet == null || LetrasMod.VogaisSet.Count == 0)
            {
                return true;
            }

            __result = LogicaLetras.EhVogal(__instance.Letter, LetrasMod.VogaisSet);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIWildChooser), nameof(UIWildChooser.Initialise), typeof(Tile))]
    internal static class PatchUIWildChooserInitialise
    {
        private static readonly AccessTools.FieldRef<UIWildChooser, UITile> FieldUITilePrefab =
            AccessTools.FieldRefAccess<UIWildChooser, UITile>("_UITilePrefab");

        private static readonly AccessTools.FieldRef<UIWildChooser, Transform> FieldGrid =
            AccessTools.FieldRefAccess<UIWildChooser, Transform>("_Grid");

        private static readonly AccessTools.FieldRef<UIWildChooser, Tile> FieldTile =
            AccessTools.FieldRefAccess<UIWildChooser, Tile>("_Tile");

        [HarmonyPrefix]
        private static bool Prefix(UIWildChooser __instance, Tile tile)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.Dados.Alfabeto == null || LetrasMod.Dados.Alfabeto.Count == 0)
            {
                return true;
            }

            FieldTile(__instance) = tile;
            __instance.transform.SetParent(CanvassController.I.transform, worldPositionStays: false);
            LeanTween.color(SceneController.SC.FadeOut.gameObject, new Color(1f, 1f, 1f, 0.8f), 0.5f);
            Orchestrator.I.InteractionLayer = DisplayLayer.FadeOut;

            UITile prefab = FieldUITilePrefab(__instance);
            Transform grid = FieldGrid(__instance);
            List<string> alfabeto = LetrasMod.Dados.Alfabeto;

            for (int i = 0; i < alfabeto.Count; i++)
            {
                InfoTile infoTile = new InfoTile(alfabeto[i]);
                UITile uITile = UnityEngine.Object.Instantiate(prefab);
                uITile.InfoTile = infoTile;
                uITile.transform.SetParent(grid, worldPositionStays: false);
                uITile.ClickEvent.AddListener(__instance.TileSelected);
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(UIWildChooser), nameof(UIWildChooser.Update))]
    internal static class PatchUIWildChooserUpdate
    {
        [HarmonyPrefix]
        private static bool Prefix(UIWildChooser __instance)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.AlfabetoSet == null || LetrasMod.AlfabetoSet.Count == 0)
            {
                return true;
            }

            if (!SaveManager.I.StatsLifeTime.KeyboardEntry.Value || !Input.anyKeyDown)
            {
                return false;
            }

            string letra = LogicaLetras.MapearEntradaTeclado(Input.inputString, LetrasMod.AlfabetoSet);
            if (string.IsNullOrEmpty(letra))
            {
                letra = LerKeyCodeAlfabeto(LetrasMod.AlfabetoSet);
            }

            TecladoDepuracao.Log($"curinga: inputString='{LogicaTeclado.Escapar(Input.inputString)}' letra escolhida='{letra ?? "nenhuma"}'");
            if (!string.IsNullOrEmpty(letra))
            {
                __instance.TileSelected(letra);
            }

            return false;
        }

        private static string LerKeyCodeAlfabeto(HashSet<string> alfabetoPermitido)
        {
            if (Input.GetKeyDown(KeyCode.Semicolon)
                && Plugin.Configuracao.PontoVirgulaComoCedilha.Value
                && alfabetoPermitido.Contains("\u00C7"))
            {
                return "\u00C7";
            }

            for (KeyCode kc = KeyCode.A; kc <= KeyCode.Z; kc++)
            {
                if (Input.GetKeyDown(kc))
                {
                    string letra = ((char)('A' + (kc - KeyCode.A))).ToString();
                    if (alfabetoPermitido.Contains(letra))
                    {
                        return letra;
                    }
                }
            }

            return null;
        }
    }

    [HarmonyPatch(typeof(MatchStatePlay), nameof(MatchStatePlay.UpdateState))]
    internal static class PatchMatchStatePlayTecladoPtBr
    {
        [HarmonyPostfix]
        private static void Postfix(MatchStatePlay __instance)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.AlfabetoSet == null)
            {
                return;
            }

            if (!SaveManager.I.StatsLifeTime.KeyboardEntry.Value || !Input.anyKeyDown)
            {
                return;
            }

            if (Orchestrator.I.InteractionLayer != DisplayLayer.Board && Orchestrator.I.InteractionLayer != DisplayLayer.Background)
            {
                return;
            }

            DecisaoTeclado decisao = LogicaTeclado.Decidir(
                Input.inputString,
                Input.GetKeyDown(KeyCode.Semicolon),
                Input.GetKeyDown(KeyCode.Slash),
                Input.GetKeyDown(KeyCode.Alpha1),
                LetrasMod.AlfabetoSet,
                Plugin.Configuracao.PontoVirgulaComoCedilha.Value);
            string letra = decisao.Letra;

            if (string.IsNullOrEmpty(letra))
            {
                return;
            }

            TecladoDepuracao.Log($"decisao do mod: letra '{letra}' (origem: {decisao.Origem})");

            Square square = null;
            if (MatchController.M.LastSquare == null)
            {
                List<I_RayCastTarget> source = InputExtension.ObjectsUnderMouse();
                Square sobMouse = source.OfType<Square>().FirstOrDefault();
                if (sobMouse != null && sobMouse.TileState == null)
                {
                    square = sobMouse;
                }
            }
            else
            {
                square = __instance.GetNextSquare();
            }

            if (square == null || square.TileState != null)
            {
                TecladoDepuracao.Log("sem casa de destino: o jogo exige o cursor de digitacao (clique numa casa vazia) ou o mouse sobre uma casa vazia");
                return;
            }

            Tile tile = MatchController.M.RackTiles
                .Where(x => x.RefStamp == null || (!(x.RefStamp is RefStampHand) && !(x.RefStamp is RefStampFist)))
                .FirstOrDefault(x => x.OriginalLetter == letra);

            if (tile == null)
            {
                TecladoDepuracao.Log($"nenhuma peca '{letra}' livre no rack");
            }

            if (tile != null)
            {
                tile.State = new TileStatePlayedCurrent(tile, square);
                if (tile.Letter == "?")
                {
                    tile.WildChoice();
                }
            }
        }
    }

    [HarmonyPatch(typeof(ActionTileBoxChooser), nameof(ActionTileBoxChooser.Initialise))]
    internal static class PatchActionTileBoxChooserInitialise
    {
        private static readonly AccessTools.FieldRef<ActionTileBoxChooser, List<InfoTile>> FieldInfoTiles =
            AccessTools.FieldRefAccess<ActionTileBoxChooser, List<InfoTile>>("_InfoTiles");

        private static readonly AccessTools.FieldRef<ActionTileBoxChooser, List<StampChance>> FieldStampChances =
            AccessTools.FieldRefAccess<ActionTileBoxChooser, List<StampChance>>("_StampChances");

        private static readonly AccessTools.FieldRef<GameAction, bool> FieldInitialised =
            AccessTools.FieldRefAccess<GameAction, bool>("_Initialised");

        [HarmonyPrefix]
        private static bool Prefix(ActionTileBoxChooser __instance)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.Dados.Alfabeto == null || LetrasMod.Dados.Alfabeto.Count == 0)
            {
                return true;
            }

            List<InfoTile> infoTiles = new List<InfoTile>();
            FieldInfoTiles(__instance) = infoTiles;

            List<string> alfabeto = LetrasMod.Dados.Alfabeto;
            List<string> bigramas = LetrasMod.BigramasResolvidos;
            List<string> pontuacao = new List<string> { "?", "!" };
            List<StampChance> stampChances = FieldStampChances(__instance);

            for (int i = 0; i < GlobalsManager.TileBoxesTileChooseFrom; i++)
            {
                string text = alfabeto.RandomElement();
                float num = UnityEngine.Random.Range(0f, 100f);
                if (num < (float)GlobalsManager.TileBoxesBigramChance && bigramas != null && bigramas.Count > 0)
                {
                    text = bigramas.RandomElement();
                }
                else
                {
                    num -= (float)GlobalsManager.TileBoxesBigramChance;
                    if (num < (float)GlobalsManager.TileBoxesPunctuationChance)
                    {
                        text = pontuacao.RandomElement();
                    }
                }

                int pontos = LetrasMod.ObterPontosSeguro(text);
                float num3 = UnityEngine.Random.Range(0f, 100f);
                if (num3 < (float)GlobalsManager.TileBoxesLargePointsBonusChance)
                {
                    pontos = 2 * pontos;
                }
                else
                {
                    num3 -= (float)GlobalsManager.TileBoxesLargePointsBonusChance;
                    if (num3 < (float)GlobalsManager.TileBoxesSmallPointsBonusChance)
                    {
                        pontos = 2 + pontos;
                    }
                }

                RefStamp refStamp = null;
                float num4 = UnityEngine.Random.Range(0f, 100f);
                if (stampChances != null)
                {
                    foreach (StampChance stampChance in stampChances)
                    {
                        if (num4 < stampChance.Chance)
                        {
                            refStamp = stampChance.Stamp;
                            break;
                        }
                        num4 -= stampChance.Chance;
                    }
                }

                InfoTile infoTile = new InfoTile(text, pontos);
                if (refStamp != null)
                {
                    infoTile.RefStamp = refStamp;
                }
                infoTiles.Add(infoTile);
            }

            FieldInitialised(__instance) = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(RefCharacterRandomDisable), nameof(RefCharacterRandomDisable.OnMatchStart), typeof(int))]
    internal static class PatchRefCharacterRandomDisable
    {
        [HarmonyPrefix]
        private static bool Prefix(RefCharacterRandomDisable __instance, int round)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.Dados.Alfabeto == null || LetrasMod.Dados.Alfabeto.Count == 0)
            {
                return true;
            }

            List<string> alfabeto = LetrasMod.Dados.Alfabeto;
            List<string> sorteadas = new List<string>();
            int quantidade = __instance.InitialLetters + round * __instance.LettersPerRound;
            for (int i = 0; i < quantidade; i++)
            {
                sorteadas.Add(alfabeto.RandomElement());
            }

            foreach (Tile tile in MatchController.M.Tiles)
            {
                if (sorteadas.Contains(tile.Letter))
                {
                    tile.Disabled = true;
                }
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(RefRelicAlphabetSoup), nameof(RefRelicAlphabetSoup.OnLetterAction), typeof(I_TileGridState), typeof(Item), typeof(List<I_TriggerObject>))]
    internal static class PatchRefRelicAlphabetSoupOnLetter
    {
        private static readonly AccessTools.FieldRef<RefRelicAlphabetSoup, List<string>> FieldAlphabet =
            AccessTools.FieldRefAccess<RefRelicAlphabetSoup, List<string>>("Alphabet");

        [HarmonyPrefix]
        private static bool Prefix(RefRelicAlphabetSoup __instance, I_TileGridState tile, Item item, List<I_TriggerObject> triggerStack, ref GameAction __result)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            List<string> alfabeto = FieldAlphabet(__instance);
            if (alfabeto == null || alfabeto.Count == 0)
            {
                return true;
            }

            item.Counter1 = LogicaSaves.AjustarIndiceAlfabeto(item.Counter1, alfabeto.Count);
            int idx = (int)item.Counter1;

            if (tile.Letter == alfabeto[idx])
            {
                ActionBehaviourTileScoreWithTrigger actionBehaviour =
                    new ActionBehaviourTileScoreWithTrigger(tile.Tile, item.Counter2, __instance.BonusType, item.DisplayObject);
                ActionControllable actionControllable = UnityEngine.Object.Instantiate(LookupManager.I.ActionControllablePrefab);
                actionControllable.Initialise(actionBehaviour);

                if (idx < alfabeto.Count - 1)
                {
                    item.Counter1 = idx + 1;
                }
                else
                {
                    item.Counter1 = 0f;
                }

                item.Counter2 += __instance.BonusSize;
                __result = actionControllable;
                return false;
            }

            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(RefRelicAlphabetSoup), nameof(RefRelicAlphabetSoup.GetToolTipText), typeof(Item))]
    internal static class PatchRefRelicAlphabetSoupToolTip
    {
        private static readonly AccessTools.FieldRef<RefRelicAlphabetSoup, List<string>> FieldAlphabet =
            AccessTools.FieldRefAccess<RefRelicAlphabetSoup, List<string>>("Alphabet");

        [HarmonyPrefix]
        private static void Prefix(RefRelicAlphabetSoup __instance, Item relic)
        {
            if (relic == null)
            {
                return;
            }

            List<string> alfabeto = FieldAlphabet(__instance);
            if (alfabeto != null && alfabeto.Count > 0)
            {
                relic.Counter1 = LogicaSaves.AjustarIndiceAlfabeto(relic.Counter1, alfabeto.Count);
            }
        }
    }

    [HarmonyPatch(typeof(RefRelicTheMask), nameof(RefRelicTheMask.OnWordAction), typeof(List<I_TileGridState>), typeof(Item), typeof(List<I_TriggerObject>))]
    internal static class PatchRefRelicTheMask
    {
        [HarmonyPrefix]
        private static bool Prefix(RefRelicTheMask __instance, List<I_TileGridState> word, Item relic, List<I_TriggerObject> triggerStack, ref GameAction __result)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            List<string> sufixos = LogicaLetras.ObterSufixosTheMask(LetrasMod.Dados);
            if (sufixos == null || sufixos.Count == 0)
            {
                return true;
            }

            string text = "";
            foreach (I_TileGridState item in word)
            {
                text += item.Letter;
            }

            bool corresponde = false;
            for (int i = 0; i < sufixos.Count; i++)
            {
                string suf = sufixos[i];
                if (!string.IsNullOrEmpty(suf) && text.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    corresponde = true;
                    break;
                }
            }

            if (corresponde)
            {
                ActionBehaviourWordScoreWithTrigger actionBehaviour =
                    new ActionBehaviourWordScoreWithTrigger(word, relic.DisplayObject, __instance.BonusSize, __instance.BonusType);
                ActionControllable actionControllable = UnityEngine.Object.Instantiate(LookupManager.I.ActionControllablePrefab);
                actionControllable.Initialise(actionBehaviour);
                __result = actionControllable;
                return false;
            }

            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(RefRelicTheMask), nameof(RefRelicTheMask.GetToolTipText), typeof(Item))]
    internal static class PatchRefRelicTheMaskToolTip
    {
        [HarmonyPostfix]
        private static void Postfix(ref string __result)
        {
            if (string.IsNullOrEmpty(__result))
            {
                return;
            }

            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return;
            }

            List<string> sufixos = LogicaLetras.ObterSufixosTheMask(LetrasMod.Dados);
            if (sufixos == null || sufixos.Count == 0)
            {
                return;
            }

            bool traduzir = Plugin.Configuracao.AtivarTraducao.Value && TraducaoMod.Motor != null;
            string texto = traduzir ? TraducaoMod.Motor.Traduzir(__result) : __result;
            string listaPt = LogicaLetras.FormatarListaSufixos(sufixos, traduzir ? "ou" : "or");

            texto = texto
                .Replace("ing, ed, ish ou er", listaPt)
                .Replace("ing, ed, ish or er", listaPt);

            if (traduzir)
            {
                TraducaoMod.Motor.MarcarComoTraduzido(texto);
            }

            __result = texto;
        }
    }

    [HarmonyPatch(typeof(RefRelicChecklist), "NewWord")]
    internal static class PatchRefRelicChecklistNewWord
    {
        [HarmonyPrefix]
        private static bool Prefix(ref string __result)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (!LetrasMod.EstaCarregado || LetrasMod.AlfabetoSet == null || LetrasMod.AlfabetoSet.Count == 0)
            {
                return true;
            }

            if (LookupManager.I == null || LookupManager.I.Dictionary == null)
            {
                return true;
            }

            List<string> candidatas = LookupManager.I.Dictionary
                .Where(x => x.Length == 4 && LogicaLetras.PalavraCompativelComAlfabeto(x, LetrasMod.AlfabetoSet))
                .ToList();

            if (candidatas.Count == 0)
            {
                return true;
            }

            __result = candidatas.RandomElement();
            return false;
        }
    }

    [HarmonyPatch(typeof(TournamentFactory), "InitialBag", typeof(RefTileFrequency))]
    internal static class PatchTournamentFactoryInitialBag
    {
        [HarmonyPrefix]
        private static bool Prefix(RefTileFrequency initialTileFrequency, ref List<InfoTile> __result)
        {
            if (Plugin.Configuracao == null || (!Plugin.Configuracao.AtivarLetras.Value && !Plugin.Configuracao.AtivarCompatibilidadeSaves.Value))
            {
                return true;
            }

            if (Plugin.Configuracao.AtivarLetras.Value)
            {
                LetrasMod.GarantirFrequenciaAtualizada(initialTileFrequency);
            }

            List<InfoTile> list = new List<InfoTile>();
            if (initialTileFrequency != null && initialTileFrequency.TileFrequency != null)
            {
                foreach (LetterFreqPoints entry in initialTileFrequency.TileFrequency)
                {
                    int pontos = LetrasMod.ObterPontosSeguro(entry.letter);
                    for (int i = 0; i < entry.frequency; i++)
                    {
                        list.Add(new InfoTile(entry.letter, pontos));
                    }
                }
            }

            __result = list;
            return false;
        }
    }

    [HarmonyPatch(typeof(RefMatchBehaviour), nameof(RefMatchBehaviour.OnMatchStart), typeof(MatchController))]
    internal static class PatchRefMatchBehaviourOnMatchStart
    {
        [HarmonyPrefix]
        private static bool Prefix(RefMatchBehaviour __instance, MatchController match)
        {
            if (Plugin.Configuracao == null || (!Plugin.Configuracao.AtivarLetras.Value && !Plugin.Configuracao.AtivarCompatibilidadeSaves.Value))
            {
                return true;
            }

            if (__instance.tilePositions == null)
            {
                return false;
            }

            foreach (TilePosition tp in __instance.tilePositions)
            {
                InfoTile infoTile = ((!(tp.RefStamp != null)) ? new InfoTile() : new InfoTile(tp.RefStamp));
                infoTile.OriginalLetter = tp.Letter;
                infoTile.Points = LetrasMod.ObterPontosSeguro(tp.Letter);
                Square square = match.Board.Squares.Single(x => x.GridPosition == tp.Position);
                Tile tile = match.InstantiateTile();
                tile.Initialise(infoTile, new TileStatePlayedPrevious(tile, square));
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(RefCharacterTutorRound1), nameof(RefCharacterTutorRound1.OnMatchStart), typeof(int))]
    internal static class PatchTutorRound1OnMatchStart
    {
        [HarmonyPrefix]
        private static bool Prefix(RefCharacterTutorRound1 __instance, int round)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarPatchTutorial.Value || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (round != 1)
            {
                return false;
            }

            LetrasMod.ResolverPalavrasTutorial(out string palavra1, out string palavra2);

            GameController.G.TutorialObjects = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                TutorialLetter tl = UnityEngine.Object.Instantiate(__instance.TutorialLetterPrefab);
                tl.SetPosition(5 + i, 5, palavra1[i].ToString());
                GameController.G.TutorialObjects.Add(tl.gameObject);
            }

            GameObject tip = UnityEngine.Object.Instantiate(__instance.TTipFirstWordPrefab);
            tip.transform.SetParent(MatchController.M.transform);
            AtualizarPalavrasEmPrefabTutorial(tip, "BOOK", palavra1);
            GameController.G.TutorialObjects.Add(tip);

            List<EntradaOrdemTutorial> sortOrderJson = LetrasMod.Dados?.Tutorial?.SortOrder;
            if (sortOrderJson != null && sortOrderJson.Count > 0)
            {
                foreach (EntradaOrdemTutorial entrada in sortOrderJson)
                {
                    if (entrada == null || string.IsNullOrEmpty(entrada.Letter))
                    {
                        continue;
                    }

                    List<Tile> candidatas = MatchController.M.BagTiles.Where(x => x.Letter == entrada.Letter).ToList();
                    if (entrada.Occurrence >= 0 && entrada.Occurrence < candidatas.Count)
                    {
                        candidatas[entrada.Occurrence]._SortOrder = entrada.SortOrder;
                    }
                    else
                    {
                        Plugin.Log?.LogWarning(
                            $"[Tutorial] Letra '{entrada.Letter}' (ocorrencia {entrada.Occurrence}) nao encontrada no saco durante RefCharacterTutorRound1.OnMatchStart.");
                    }
                }
            }
            else
            {
                HashSet<Tile> reservadas = new HashSet<Tile>();
                float ordem = -10f;

                string sequencia = palavra1 + palavra2;
                for (int i = 0; i < sequencia.Length; i++)
                {
                    string letra = sequencia[i].ToString();
                    Tile peca = MatchController.M.BagTiles.FirstOrDefault(x => x.Letter == letra && !reservadas.Contains(x));
                    if (peca != null)
                    {
                        peca._SortOrder = ordem;
                        ordem += 1f;
                        reservadas.Add(peca);
                    }
                    else
                    {
                        Plugin.Log?.LogWarning($"[Tutorial] Letra '{letra}' nao encontrada no saco durante RefCharacterTutorRound1.OnMatchStart.");
                    }
                }
            }

            return false;
        }

        internal static void AtualizarPalavrasEmPrefabTutorial(GameObject raiz, string originalEn, string novaPalavra)
        {
            if (raiz == null || string.IsNullOrEmpty(originalEn) || string.IsNullOrEmpty(novaPalavra))
            {
                return;
            }

            TMPro.TMP_Text[] textos = raiz.GetComponentsInChildren<TMPro.TMP_Text>(includeInactive: true);
            for (int i = 0; i < textos.Length; i++)
            {
                TMPro.TMP_Text comp = textos[i];
                if (comp == null || string.IsNullOrEmpty(comp.text))
                {
                    continue;
                }

                string atual = TraducaoMod.TraduzirComGuarda(comp.text, comp);
                if (atual.IndexOf(originalEn, StringComparison.Ordinal) >= 0)
                {
                    string substituido = atual.Replace(originalEn, novaPalavra);
                    TraducaoMod.Motor?.MarcarComoTraduzido(substituido);
                    comp.text = substituido;
                }

                AutoAjusteMod.Avaliar(comp);
            }
        }
    }

    [HarmonyPatch(typeof(RefCharacterTutorRound1), nameof(RefCharacterTutorRound1.OnTurnStart), typeof(Character))]
    internal static class PatchTutorRound1OnTurnStart
    {
        [HarmonyPrefix]
        private static bool Prefix(RefCharacterTutorRound1 __instance, Character character)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarPatchTutorial.Value || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            if (MatchController.M.TurnsElapsed != 1f)
            {
                return true;
            }

            LetrasMod.ResolverPalavrasTutorial(out _, out string palavra2);

            foreach (GameObject tutorialObject in GameController.G.TutorialObjects)
            {
                UnityEngine.Object.Destroy(tutorialObject);
            }

            GameController.G.TutorialObjects = new List<GameObject>();
            for (int i = 0; i < 5; i++)
            {
                TutorialLetter tl = UnityEngine.Object.Instantiate(__instance.TutorialLetterPrefab);
                tl.SetPosition(9, 1 + i, palavra2[i].ToString());
                GameController.G.TutorialObjects.Add(tl.gameObject);
            }

            GameObject tip2 = UnityEngine.Object.Instantiate(__instance.TTipSecondWordPrefab);
            tip2.transform.SetParent(MatchController.M.transform);
            PatchTutorRound1OnMatchStart.AtualizarPalavrasEmPrefabTutorial(tip2, "WORDS", palavra2);
            GameController.G.TutorialObjects.Add(tip2);

            GameObject tipStamps = UnityEngine.Object.Instantiate(__instance.TTipStampsExplainedPrefab);
            tipStamps.transform.SetParent(MatchController.M.transform);
            GameController.G.TutorialObjects.Add(tipStamps);

            return false;
        }
    }

    [HarmonyPatch(typeof(RefCharacterTutorRound1), nameof(RefCharacterTutorRound1.ExtraValidation), typeof(ValidatorInfo), typeof(Character))]
    internal static class PatchTutorRound1ExtraValidation
    {
        [HarmonyPrefix]
        private static bool Prefix(RefCharacterTutorRound1 __instance, ValidatorInfo validatorInfo, Character character, ref ValidatorInfo __result)
        {
            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarPatchTutorial.Value || !Plugin.Configuracao.AtivarLetras.Value)
            {
                return true;
            }

            LetrasMod.ResolverPalavrasTutorial(out string palavra1, out string palavra2);
            bool traduzir = Plugin.Configuracao.AtivarTraducao.Value;
            string prefixoForme = traduzir ? "Forme " : "Spell ";

            if (MatchController.M.TurnsElapsed == 1f)
            {
                if (MatchController.M.Tiles.Count(x => x.State is TileStatePlayedCurrent) != 4)
                {
                    validatorInfo.IsValid = false;
                    validatorInfo.InvalidReason = prefixoForme + palavra1;
                }
                else
                {
                    bool ok = true;
                    for (int i = 0; i < 4; i++)
                    {
                        int xEsperado = 5 + i;
                        string letra = palavra1[i].ToString();
                        if (!validatorInfo.Words[0].Any(t => t.GridPosition.x == xEsperado && t.GridPosition.y == 5 && t.Letter == letra))
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (!ok)
                    {
                        string formada = string.Concat(validatorInfo.Words[0].Select(t => t.Letter));
                        validatorInfo.IsValid = false;
                        validatorInfo.InvalidReason = formada == palavra1
                            ? "Place it on the right squares"
                            : prefixoForme + palavra1;
                    }
                }
            }
            else if (MatchController.M.TurnsElapsed == 2f)
            {
                if (MatchController.M.Tiles.Count(x => x.State is TileStatePlayedCurrent) < 1)
                {
                    validatorInfo.IsValid = false;
                    validatorInfo.InvalidReason = prefixoForme + palavra2;
                }
                else
                {
                    bool ok = true;
                    for (int i = 0; i < 5; i++)
                    {
                        int yEsperado = 1 + i;
                        string letra = palavra2[i].ToString();
                        if (!validatorInfo.Words[0].Any(t => t.GridPosition.x == 9 && t.GridPosition.y == yEsperado && t.Letter == letra))
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (!ok)
                    {
                        string formada = string.Concat(validatorInfo.Words[0].Select(t => t.Letter));
                        validatorInfo.IsValid = false;
                        validatorInfo.InvalidReason = formada == palavra2
                            ? "Place it on the right squares"
                            : prefixoForme + palavra2;
                    }
                }
            }

            __result = validatorInfo;
            return false;
        }
    }
}
