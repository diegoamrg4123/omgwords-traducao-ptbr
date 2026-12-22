using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace OmgWordsPtBr.FontesInterno
{
    /// <summary>
    /// Fornece o sprite da peca Ç (32x32 pixel art) e compoe dinamicamente
    /// sprites 32x32 para pecas compostas PT-BR (ex.: CH, LH, NH, RR, SS, AO, ÇAO)
    /// que nao existem no SpriteAtlas TileAlphabet original.
    /// </summary>
    internal static class GerenciadorSpritesPecas
    {
        private const int TamanhoCelula = 32;
        private const float PixelsPerUnit = 100f;

        private static readonly Dictionary<string, Sprite> CacheSprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static Sprite _spriteCedilha;
        private static Color32[] _atlasPixels;
        private static int _atlasW;
        private static int _atlasH;
        private static Dictionary<uint, GlifoDados> _glifosPorUnicode;
        private static bool _inicializado;

        internal static void Inicializar(byte[] cedilhaPng, Texture2D atlasRgba, AtlasFallbackDados meta, ManualLogSource log)
        {
            if (_inicializado && _spriteCedilha != null)
            {
                return;
            }

            if (cedilhaPng != null && cedilhaPng.Length > 0)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.name = "OMGWords_PTBR_Peca_C_Cedilha_Tex";
                if (ImageConversion.LoadImage(tex, cedilhaPng, false))
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.anisoLevel = 1;
                    tex.Apply(false, false);
                    UnityEngine.Object.DontDestroyOnLoad(tex);

                    _spriteCedilha = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        PixelsPerUnit);
                    _spriteCedilha.name = "Ç";
                    UnityEngine.Object.DontDestroyOnLoad(_spriteCedilha);

                    CacheSprites["Ç"] = _spriteCedilha;
                    CacheSprites["ç"] = _spriteCedilha;
                }
                else
                {
                    UnityEngine.Object.Destroy(tex);
                    log?.LogWarning("[Fontes] Falha ao decodificar PNG da peca Ç.");
                }
            }

            if (atlasRgba != null && meta != null && meta.Glyphs != null)
            {
                _atlasPixels = atlasRgba.GetPixels32();
                _atlasW = atlasRgba.width;
                _atlasH = atlasRgba.height;
                _glifosPorUnicode = new Dictionary<uint, GlifoDados>(meta.Glyphs.Count);
                for (int i = 0; i < meta.Glyphs.Count; i++)
                {
                    GlifoDados g = meta.Glyphs[i];
                    if (!_glifosPorUnicode.ContainsKey(g.Unicode))
                    {
                        _glifosPorUnicode[g.Unicode] = g;
                    }
                }
            }

            _inicializado = true;
            log?.LogInfo($"[Fontes] Sprites de pecas prontos (Ç carregado={_spriteCedilha != null}, atlas composicao={_atlasPixels != null}).");
        }

        internal static Sprite ObterOuCompor(string letra)
        {
            if (string.IsNullOrEmpty(letra))
            {
                return null;
            }

            if (CacheSprites.TryGetValue(letra, out Sprite existente) && existente != null)
            {
                return existente;
            }

            string maiuscula = letra.ToUpperInvariant();
            if (CacheSprites.TryGetValue(maiuscula, out existente) && existente != null)
            {
                CacheSprites[letra] = existente;
                return existente;
            }

            if (_atlasPixels == null || _glifosPorUnicode == null)
            {
                return null;
            }

            Sprite composto = ComporSpriteTexto(maiuscula);
            if (composto != null)
            {
                CacheSprites[maiuscula] = composto;
                CacheSprites[letra] = composto;
            }
            return composto;
        }

        private static Sprite ComporSpriteTexto(string texto)
        {
            List<GlifoDados> lista = new List<GlifoDados>(texto.Length);
            int larguraTotal = 0;
            for (int i = 0; i < texto.Length; i++)
            {
                if (_glifosPorUnicode.TryGetValue(texto[i], out GlifoDados g) && g.W > 0 && g.H > 0)
                {
                    lista.Add(g);
                    larguraTotal += g.W;
                }
            }

            if (lista.Count == 0)
            {
                return null;
            }

            int gap = lista.Count > 1 ? 1 : 0;
            int totalComGap = larguraTotal + gap * (lista.Count - 1);
            if (totalComGap > TamanhoCelula - 2)
            {
                gap = 0;
                totalComGap = larguraTotal;
            }

            Color32[] destino = new Color32[TamanhoCelula * TamanhoCelula];
            // Em Unity Texture2D, y=0 fica na base. Linha de base em y=11 deixa
            // corpo de 11-12px entre y=11..22 (equivalente ao PIL y=9..20 do TileAlphabet).
            int baselineUnity = 11;
            int cursorX = (TamanhoCelula - totalComGap) / 2;

            for (int i = 0; i < lista.Count; i++)
            {
                GlifoDados g = lista[i];
                // Base do glifo em coordenadas Unity (y sobe): baseline + (by - h)
                int destY0 = baselineUnity + Mathf.RoundToInt(g.By) - g.H;

                for (int gy = 0; gy < g.H; gy++)
                {
                    int dstY = destY0 + gy;
                    if (dstY < 0 || dstY >= TamanhoCelula)
                    {
                        continue;
                    }

                    int srcY = g.Y + gy;
                    if (srcY < 0 || srcY >= _atlasH)
                    {
                        continue;
                    }

                    int srcRow = srcY * _atlasW;
                    int dstRow = dstY * TamanhoCelula;

                    for (int gx = 0; gx < g.W; gx++)
                    {
                        int dstX = cursorX + gx;
                        if (dstX < 0 || dstX >= TamanhoCelula)
                        {
                            continue;
                        }

                        int srcX = g.X + gx;
                        if (srcX < 0 || srcX >= _atlasW)
                        {
                            continue;
                        }

                        byte a = _atlasPixels[srcRow + srcX].a;
                        if (a > 127)
                        {
                            destino[dstRow + dstX] = new Color32(255, 255, 255, 255);
                        }
                    }
                }

                cursorX += g.W + gap;
            }

            Texture2D tex = new Texture2D(TamanhoCelula, TamanhoCelula, TextureFormat.RGBA32, false);
            tex.name = "OMGWords_PTBR_Peca_" + texto;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 1;
            tex.SetPixels32(destino);
            tex.Apply(false, false);
            UnityEngine.Object.DontDestroyOnLoad(tex);

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, TamanhoCelula, TamanhoCelula),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            sp.name = texto;
            UnityEngine.Object.DontDestroyOnLoad(sp);
            return sp;
        }
    }

    /// <summary>
    /// Garante que DisplayTile (pecas no tabuleiro e rack) exiba o sprite da peca Ç
    /// e de pecas compostas PT-BR quando TileAlphabet.GetSprite retornar null.
    /// </summary>
    [HarmonyPatch(typeof(DisplayTile), nameof(DisplayTile.Letter), MethodType.Setter)]
    internal static class PatchDisplayTileLetter
    {
        private static void Postfix(DisplayTile __instance, string value, SpriteRenderer ____LetterRenderer)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarFontes.Value)
            {
                return;
            }

            if (____LetterRenderer == null || ____LetterRenderer.sprite != null)
            {
                return;
            }

            if (string.IsNullOrEmpty(value) || value == "?")
            {
                return;
            }

            Sprite sp = GerenciadorSpritesPecas.ObterOuCompor(value);
            if (sp != null)
            {
                ____LetterRenderer.sprite = sp;
            }
        }
    }

    /// <summary>
    /// Garante que UITile (seletor de curinga, saco de pecas e escolha de caixas)
    /// exiba o sprite da peca Ç e de pecas compostas PT-BR quando TileAlphabet retornar null.
    /// </summary>
    [HarmonyPatch(typeof(UITile), nameof(UITile.InfoTile), MethodType.Setter)]
    internal static class PatchUITileInfoTile
    {
        private static void Postfix(UITile __instance, InfoTile value, Image ____LetterImage)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarFontes.Value)
            {
                return;
            }

            if (____LetterImage == null || ____LetterImage.sprite != null || value == null)
            {
                return;
            }

            string letra = value.OriginalLetter;
            if (string.IsNullOrEmpty(letra) || letra == "?")
            {
                return;
            }

            Sprite sp = GerenciadorSpritesPecas.ObterOuCompor(letra);
            if (sp != null)
            {
                ____LetterImage.sprite = sp;
            }
        }
    }
}
