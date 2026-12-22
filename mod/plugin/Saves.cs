using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace OmgWordsPtBr
{
    public struct ResultadoSanitizacaoPeca
    {
        public string Letra;
        public int Pontos;
        public bool Alterada;
    }

    public static class LogicaSaves
    {
        public static ResultadoSanitizacaoPeca SanitizarPeca(
            string letra,
            int pontosAtuais,
            DadosLetras dados,
            ModoPecasRemovidas modo)
        {
            if (string.IsNullOrEmpty(letra))
            {
                return new ResultadoSanitizacaoPeca
                {
                    Letra = "?",
                    Pontos = 0,
                    Alterada = true
                };
            }

            if (dados == null || dados.Pontos == null)
            {
                return new ResultadoSanitizacaoPeca
                {
                    Letra = letra,
                    Pontos = pontosAtuais,
                    Alterada = false
                };
            }

            bool letraConhecida = dados.Pontos.ContainsKey(letra);
            bool letraRemovida = dados.RemoverLetras != null && dados.RemoverLetras.Contains(letra);

            if (letraConhecida && !letraRemovida)
            {
                return new ResultadoSanitizacaoPeca
                {
                    Letra = letra,
                    Pontos = pontosAtuais,
                    Alterada = false
                };
            }

            switch (modo)
            {
                case ModoPecasRemovidas.ConverterParaCuringa:
                    return new ResultadoSanitizacaoPeca
                    {
                        Letra = "?",
                        Pontos = 0,
                        Alterada = letra != "?" || pontosAtuais != 0
                    };

                case ModoPecasRemovidas.ZerarPontos:
                    return new ResultadoSanitizacaoPeca
                    {
                        Letra = letra,
                        Pontos = 0,
                        Alterada = pontosAtuais != 0
                    };

                case ModoPecasRemovidas.Manter:
                default:
                    return new ResultadoSanitizacaoPeca
                    {
                        Letra = letra,
                        Pontos = pontosAtuais,
                        Alterada = false
                    };
            }
        }

        public static float AjustarIndiceAlfabeto(float indiceAtual, int tamanhoAlfabeto)
        {
            if (tamanhoAlfabeto <= 0)
            {
                return 0f;
            }

            if (indiceAtual < 0f || indiceAtual >= tamanhoAlfabeto)
            {
                return 0f;
            }

            return indiceAtual;
        }
    }

    public static class SavesMod
    {
        public static int SanitizarListaPecas(List<InfoTile> pecas, DadosLetras dados, ModoPecasRemovidas modo)
        {
            if (pecas == null || dados == null)
            {
                return 0;
            }

            int alteradas = 0;
            for (int i = 0; i < pecas.Count; i++)
            {
                InfoTile tile = pecas[i];
                if (tile == null)
                {
                    continue;
                }

                // Pecas puramente de carimbo de maldicao (sem letra) nao devem ser alteradas.
                if (string.IsNullOrEmpty(tile.OriginalLetter) && tile.RefStamp != null)
                {
                    continue;
                }

                ResultadoSanitizacaoPeca res = LogicaSaves.SanitizarPeca(tile.OriginalLetter, tile.Points, dados, modo);
                if (res.Alterada)
                {
                    tile.OriginalLetter = res.Letra;
                    tile.Points = res.Pontos;
                    if (res.Letra == "?")
                    {
                        if (!string.IsNullOrEmpty(tile.SavedLetter) && !dados.Pontos.ContainsKey(tile.SavedLetter))
                        {
                            tile.SavedLetter = "?";
                        }
                    }
                    alteradas++;
                }

                if (!string.IsNullOrEmpty(tile.SavedLetter)
                    && tile.SavedLetter != tile.OriginalLetter
                    && modo == ModoPecasRemovidas.ConverterParaCuringa
                    && !dados.Pontos.ContainsKey(tile.SavedLetter))
                {
                    tile.SavedLetter = "?";
                    alteradas++;
                }
            }

            return alteradas;
        }

        public static void SanitizarItens(List<InfoItem> itens)
        {
            if (itens == null)
            {
                return;
            }

            int tamanhoAlfabeto = LetrasMod.Dados?.Alfabeto?.Count ?? 0;

            for (int i = 0; i < itens.Count; i++)
            {
                InfoItem item = itens[i];
                if (item == null || item.RefItem == null)
                {
                    continue;
                }

                if (item.RefItem is RefRelicAlphabetSoup && tamanhoAlfabeto > 0)
                {
                    float ajustado = LogicaSaves.AjustarIndiceAlfabeto(item.Counter1, tamanhoAlfabeto);
                    if (ajustado != item.Counter1)
                    {
                        Plugin.Log?.LogInfo($"[Saves] Counter1 de RefRelicAlphabetSoup ajustado de {item.Counter1} para {ajustado}.");
                        item.Counter1 = ajustado;
                    }
                }

                if (item.RefItem is RefRelicChecklist
                    && DicionarioMod.EstaCarregado
                    && item.FlexiCounter != null
                    && item.FlexiCounter.TryGetValue("Word", out object palavraObj)
                    && palavraObj is string palavraSalva
                    && (!DicionarioMod.DicionarioCarregado.Contains(palavraSalva)
                        || (LetrasMod.AlfabetoSet != null && LetrasMod.AlfabetoSet.Count > 0
                            && !LogicaLetras.PalavraCompativelComAlfabeto(palavraSalva, LetrasMod.AlfabetoSet))))
                {
                    List<string> candidatas = DicionarioMod.DicionarioCarregado
                        .Where(p => p.Length == 4
                            && (LetrasMod.AlfabetoSet == null || LetrasMod.AlfabetoSet.Count == 0
                                || LogicaLetras.PalavraCompativelComAlfabeto(p, LetrasMod.AlfabetoSet)))
                        .ToList();
                    if (candidatas.Count > 0)
                    {
                        string novaPalavra = candidatas[UnityEngine.Random.Range(0, candidatas.Count)];
                        item.FlexiCounter["Word"] = novaPalavra;
                        Plugin.Log?.LogInfo($"[Saves] Palavra-alvo de RefRelicChecklist atualizada de '{palavraSalva}' para '{novaPalavra}'.");
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadTournamentData))]
    internal static class PatchSaveManagerLoadTournamentData
    {
        [HarmonyPostfix]
        private static void Postfix(ref InfoTournament __result)
        {
            if (__result == null)
            {
                return;
            }

            if (Plugin.Configuracao == null || !Plugin.Configuracao.AtivarCompatibilidadeSaves.Value)
            {
                return;
            }

            try
            {
                DadosLetras dados = LetrasMod.Dados;
                ModoPecasRemovidas modo = Plugin.Configuracao.ModoSavePecasRemovidas.Value;

                int alteradasSaco = 0;
                int alteradasPartida = 0;

                if (dados != null)
                {
                    alteradasSaco = SavesMod.SanitizarListaPecas(__result.BagState, dados, modo);

                    if (__result.SavedScene is InfoMatch infoMatch)
                    {
                        alteradasPartida = SavesMod.SanitizarListaPecas(infoMatch.SavedTiles, dados, modo);
                        SavesMod.SanitizarItens(infoMatch.SavedItems);
                    }
                }

                SavesMod.SanitizarItens(__result.InfoItems);

                if (alteradasSaco > 0 || alteradasPartida > 0)
                {
                    Plugin.Log?.LogInfo($"[Saves] Compatibilidade aplicada (modo={modo}): {alteradasSaco} peca(s) no saco, {alteradasPartida} peca(s) na partida salva.");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Saves] Erro ao sanitizar save carregado (save preservado sem alteracao): {ex}");
            }
        }
    }
}
