using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json;
using OmgWordsPtBr.FontesInterno;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace OmgWordsPtBr
{
    /// <summary>
    /// Ponto de entrada das fontes com acentos PT-BR e da peca Ç.
    /// Carrega um atlas bitmap pixel (Jersey 10, SIL OFL 1.1) com filtro Point e
    /// shader TextMeshPro/Bitmap, injeta como fallback nas fontes TMP do jogo e
    /// inicializa os sprites de pecas (Ç e pecas compostas PT-BR).
    /// </summary>
    public static class Fontes
    {
        private const string NomeFallbackPadrao = "OMGWords_PTBR_PixelFallback_16";
        private const string NomeFallbackWP = "OMGWords_PTBR_PixelFallback_WP";

        private static string _pastaDados;
        private static ManualLogSource _log;
        private static bool _inicializado;

        private static Texture2D _atlasRgba;
        private static Texture2D _atlasAlpha8;
        private static AtlasFallbackDados _meta;
        private static TMP_FontAsset _fallbackPadrao;
        private static TMP_FontAsset _fallbackWp;

        private static readonly FieldInfo CampoVersion =
            typeof(TMP_FontAsset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CampoAtlasWidth =
            typeof(TMP_FontAsset).GetField("m_AtlasWidth", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CampoAtlasHeight =
            typeof(TMP_FontAsset).GetField("m_AtlasHeight", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CampoAtlasPadding =
            typeof(TMP_FontAsset).GetField("m_AtlasPadding", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CampoAtlasRenderMode =
            typeof(TMP_FontAsset).GetField("m_AtlasRenderMode", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CampoAtlasTexture =
            typeof(TMP_FontAsset).GetField("m_AtlasTexture", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Chamado pelo FontesIntegracao na inicializacao do plugin.
        /// Guarda contexto e conecta o re-aplicar na troca de cenas.
        /// </summary>
        public static void Inicializar(Harmony harmony, string pastaDados, ManualLogSource log)
        {
            _pastaDados = pastaDados;
            _log = log ?? Plugin.Log;

            if (_inicializado)
            {
                return;
            }

            _inicializado = true;
            FontesIntegracao.AoCarregarCena += (_, __) => Aplicar();
            _log?.LogInfo("[Fontes] Modulo de fontes PT-BR inicializado.");
        }

        /// <summary>
        /// Aplica as fontes de fallback com acentos em todas as fontes TMP carregadas
        /// e inicializa os sprites de pecas (Ç e compostas). Idempotente.
        /// </summary>
        public static void Aplicar()
        {
            try
            {
                if (_log == null)
                {
                    _log = Plugin.Log;
                }

                if (string.IsNullOrEmpty(_pastaDados))
                {
                    _pastaDados = Plugin.PastaDados;
                }

                GarantirRecursosCarregados();

                TMP_FontAsset[] fontesCarregadas = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                Material materialBitmapBase = LocalizarMaterialBitmap(fontesCarregadas);

                if (_fallbackPadrao == null && _atlasAlpha8 != null && _meta != null && materialBitmapBase != null)
                {
                    _fallbackPadrao = CriarFallbackBitmap(
                        NomeFallbackPadrao,
                        _atlasAlpha8,
                        _meta,
                        materialBitmapBase,
                        pointSizeOverride: 16,
                        deslocamentoBearingY: 0f);
                }

                if (_fallbackWp == null && _atlasAlpha8 != null && _meta != null && materialBitmapBase != null)
                {
                    // WPFont_Med_B_WOutline tem pointSize=18, height=14 e bearingY=9 (centro deslocado).
                    // pointSize=15 escala o glifo 18/15 = 1.2x (~13.2px) e deslocamento -3 alinha a altura.
                    _fallbackWp = CriarFallbackBitmap(
                        NomeFallbackWP,
                        _atlasAlpha8,
                        _meta,
                        materialBitmapBase,
                        pointSizeOverride: 15,
                        deslocamentoBearingY: -3f);
                }

                TMP_FontAsset fallbackGlobal = _fallbackPadrao ?? LocalizarLiberationSans(fontesCarregadas);
                if (fallbackGlobal == null)
                {
                    _log?.LogWarning("[Fontes] Nenhum shader/material bitmap disponivel nesta cena ainda; aguardando proxima cena.");
                    return;
                }

                int vinculadas = 0;
                for (int i = 0; i < fontesCarregadas.Length; i++)
                {
                    TMP_FontAsset fonte = fontesCarregadas[i];
                    if (fonte == null || fonte == _fallbackPadrao || fonte == _fallbackWp)
                    {
                        continue;
                    }

                    // LiberationSans SDF ja cobre Latin-1 completo.
                    if (fonte.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    TMP_FontAsset alvoFallback =
                        (fonte.name.IndexOf("WPFont", StringComparison.OrdinalIgnoreCase) >= 0 && _fallbackWp != null)
                            ? _fallbackWp
                            : fallbackGlobal;

                    if (GarantirFallbackNaFonte(fonte, alvoFallback))
                    {
                        vinculadas++;
                    }
                }

                bool globalAdicionado = GarantirFallbackGlobal(fallbackGlobal);

                if (vinculadas > 0 || globalAdicionado)
                {
                    AtualizarTextosAtivos();
                    _log?.LogInfo($"[Fontes] Fallback PT-BR aplicado em {vinculadas} fonte(s) TMP (global={globalAdicionado}).");
                }
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Fontes] Erro em Fontes.Aplicar(): {ex}");
            }
        }

        private static void GarantirRecursosCarregados()
        {
            if (_atlasRgba != null && _atlasAlpha8 != null && _meta != null)
            {
                return;
            }

            byte[] atlasPngBytes = LerArquivoOuEmbutido("fallback_pixel_ptbr.png", RecursosEmbutidos.ObterFallbackAtlasPng);
            byte[] atlasJsonBytes = LerArquivoOuEmbutido("fallback_pixel_ptbr.json", RecursosEmbutidos.ObterFallbackAtlasJson);
            byte[] cedilhaPngBytes = LerArquivoOuEmbutido("peca_C_cedilha.png", RecursosEmbutidos.ObterPecaCedilhaPng);

            if (atlasJsonBytes != null && atlasJsonBytes.Length > 0)
            {
                string json = Encoding.UTF8.GetString(atlasJsonBytes);
                _meta = JsonConvert.DeserializeObject<AtlasFallbackDados>(json);
            }

            if (atlasPngBytes != null && atlasPngBytes.Length > 0)
            {
                Texture2D rgba = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                rgba.name = "OMGWords_PTBR_Fallback_RGBA";
                if (ImageConversion.LoadImage(rgba, atlasPngBytes, false))
                {
                    rgba.filterMode = FilterMode.Point;
                    rgba.wrapMode = TextureWrapMode.Clamp;
                    rgba.anisoLevel = 1;
                    rgba.Apply(false, false);
                    UnityEngine.Object.DontDestroyOnLoad(rgba);
                    _atlasRgba = rgba;

                    _atlasAlpha8 = ConverterParaAlpha8(rgba);
                }
                else
                {
                    UnityEngine.Object.Destroy(rgba);
                    _log?.LogError("[Fontes] Falha ao decodificar fallback_pixel_ptbr.png.");
                }
            }

            GerenciadorSpritesPecas.Inicializar(cedilhaPngBytes, _atlasRgba, _meta, _log);
        }

        private static Texture2D ConverterParaAlpha8(Texture2D rgba)
        {
            Color32[] pixels = rgba.GetPixels32();
            byte[] rawAlpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                rawAlpha[i] = pixels[i].a;
            }

            Texture2D alpha8 = new Texture2D(rgba.width, rgba.height, TextureFormat.Alpha8, false);
            alpha8.name = "OMGWords_PTBR_Fallback_Alpha8";
            alpha8.filterMode = FilterMode.Point;
            alpha8.wrapMode = TextureWrapMode.Clamp;
            alpha8.anisoLevel = 1;
            alpha8.LoadRawTextureData(rawAlpha);
            alpha8.Apply(false, false);
            UnityEngine.Object.DontDestroyOnLoad(alpha8);
            return alpha8;
        }

        private static TMP_FontAsset CriarFallbackBitmap(
            string nome,
            Texture2D atlasAlpha8,
            AtlasFallbackDados meta,
            Material materialBase,
            int pointSizeOverride,
            float deslocamentoBearingY)
        {
            TMP_FontAsset fa = ScriptableObject.CreateInstance<TMP_FontAsset>();
            fa.name = nome;
            UnityEngine.Object.DontDestroyOnLoad(fa);

            CampoVersion?.SetValue(fa, "1.1.0");
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            CampoAtlasWidth?.SetValue(fa, meta.AtlasWidth);
            CampoAtlasHeight?.SetValue(fa, meta.AtlasHeight);
            CampoAtlasPadding?.SetValue(fa, meta.AtlasPadding);
            CampoAtlasRenderMode?.SetValue(fa, GlyphRenderMode.RASTER_HINTED);

            fa.atlasTextures = new[] { atlasAlpha8 };
            CampoAtlasTexture?.SetValue(fa, atlasAlpha8);

            FaceInfoDados fiSrc = meta.FaceInfo;
            FaceInfo fi = new FaceInfo
            {
                familyName = fiSrc != null && !string.IsNullOrEmpty(fiSrc.FamilyName) ? fiSrc.FamilyName : nome,
                styleName = fiSrc != null && !string.IsNullOrEmpty(fiSrc.StyleName) ? fiSrc.StyleName : "Regular",
                pointSize = pointSizeOverride > 0 ? pointSizeOverride : (fiSrc?.PointSize ?? 16),
                scale = fiSrc != null && fiSrc.Scale > 0f ? fiSrc.Scale : 1f,
                lineHeight = fiSrc?.LineHeight ?? 17.4375f,
                ascentLine = fiSrc?.AscentLine ?? 12f,
                capLine = fiSrc?.CapLine ?? 11f,
                meanLine = fiSrc?.MeanLine ?? 9f,
                baseline = fiSrc?.Baseline ?? 0f,
                descentLine = fiSrc?.DescentLine ?? -4f,
                superscriptOffset = fiSrc?.SuperscriptOffset ?? 12f,
                superscriptSize = fiSrc?.SuperscriptSize ?? 0.5f,
                subscriptOffset = fiSrc?.SubscriptOffset ?? -4f,
                subscriptSize = fiSrc?.SubscriptSize ?? 0.5f,
                underlineOffset = fiSrc?.UnderlineOffset ?? -2.390625f,
                underlineThickness = fiSrc?.UnderlineThickness ?? 0.796875f,
                strikethroughOffset = fiSrc?.StrikethroughOffset ?? 3.6f,
                strikethroughThickness = fiSrc?.StrikethroughThickness ?? 0.796875f,
                tabWidth = fiSrc?.TabWidth ?? 5f
            };
            fa.faceInfo = fi;

            Material mat = new Material(materialBase);
            mat.name = nome + " Material";
            mat.SetTexture(ShaderUtilities.ID_MainTex, atlasAlpha8);
            if (mat.HasProperty(ShaderUtilities.ID_FaceColor))
            {
                mat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            }
            if (mat.HasProperty(ShaderUtilities.ID_TextureWidth))
            {
                mat.SetFloat(ShaderUtilities.ID_TextureWidth, meta.AtlasWidth);
            }
            if (mat.HasProperty(ShaderUtilities.ID_TextureHeight))
            {
                mat.SetFloat(ShaderUtilities.ID_TextureHeight, meta.AtlasHeight);
            }
            UnityEngine.Object.DontDestroyOnLoad(mat);
            fa.material = mat;

            fa.glyphTable.Clear();
            fa.characterTable.Clear();

            for (int i = 0; i < meta.Glyphs.Count; i++)
            {
                GlifoDados g = meta.Glyphs[i];
                GlyphMetrics metrics = new GlyphMetrics(
                    g.W,
                    g.H,
                    g.Bx,
                    g.By + deslocamentoBearingY,
                    g.Adv);
                GlyphRect rect = new GlyphRect(g.X, g.Y, g.W, g.H);
                Glyph glyph = new Glyph(g.Index, metrics, rect, 1f, 0);
                fa.glyphTable.Add(glyph);

                TMP_Character character = new TMP_Character(g.Unicode, fa, glyph);
                fa.characterTable.Add(character);
            }

            fa.ReadFontAssetDefinition();
            _log?.LogInfo($"[Fontes] Criado {nome} ({fa.characterTable.Count} caracteres, shader={mat.shader?.name}).");
            return fa;
        }

        private static Material LocalizarMaterialBitmap(TMP_FontAsset[] fontes)
        {
            // Preferencia: clonar material da propria VCRosdNEUE ou Minecraft (shader TextMeshPro/Bitmap)
            for (int i = 0; i < fontes.Length; i++)
            {
                TMP_FontAsset f = fontes[i];
                if (f != null && f.material != null &&
                    (string.Equals(f.name, "VCRosdNEUE", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(f.name, "Minecraft", StringComparison.OrdinalIgnoreCase)))
                {
                    return f.material;
                }
            }

            Shader sh = Shader.Find("TextMeshPro/Bitmap") ?? Shader.Find("TextMeshPro/Bitmap Custom Atlas");
            if (sh != null)
            {
                return new Material(sh);
            }

            return null;
        }

        private static TMP_FontAsset LocalizarLiberationSans(TMP_FontAsset[] fontes)
        {
            for (int i = 0; i < fontes.Length; i++)
            {
                TMP_FontAsset f = fontes[i];
                if (f != null && string.Equals(f.name, "LiberationSans SDF", StringComparison.OrdinalIgnoreCase))
                {
                    return f;
                }
            }

            return null;
        }

        private static bool GarantirFallbackNaFonte(TMP_FontAsset fonte, TMP_FontAsset fallback)
        {
            if (fonte.fallbackFontAssetTable == null)
            {
                fonte.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }

            if (fonte.fallbackFontAssetTable.Contains(fallback))
            {
                return false;
            }

            fonte.fallbackFontAssetTable.Insert(0, fallback);
            return true;
        }

        private static bool GarantirFallbackGlobal(TMP_FontAsset fallback)
        {
            List<TMP_FontAsset> listaGlobal = TMP_Settings.fallbackFontAssets;
            if (listaGlobal == null)
            {
                return false;
            }

            if (listaGlobal.Contains(fallback))
            {
                return false;
            }

            listaGlobal.Insert(0, fallback);
            return true;
        }

        private static void AtualizarTextosAtivos()
        {
            TMP_Text[] textos = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < textos.Length; i++)
            {
                TMP_Text t = textos[i];
                if (t != null && t.gameObject != null && t.gameObject.activeInHierarchy)
                {
                    t.ForceMeshUpdate(true, true);
                }
            }
        }

        private static byte[] LerArquivoOuEmbutido(string nomeArquivo, Func<byte[]> fallbackEmbutido)
        {
            foreach (string pasta in ObterPastasBuscaFontes())
            {
                try
                {
                    if (string.IsNullOrEmpty(pasta))
                    {
                        continue;
                    }

                    string caminho = Path.Combine(pasta, nomeArquivo);
                    if (File.Exists(caminho))
                    {
                        _log?.LogInfo($"[Fontes] Carregado de disco: {caminho}");
                        return File.ReadAllBytes(caminho);
                    }
                }
                catch (Exception ex)
                {
                    _log?.LogWarning($"[Fontes] Falha ao ler {nomeArquivo} em {pasta}: {ex.Message}");
                }
            }

            _log?.LogInfo($"[Fontes] Usando recurso embutido para {nomeArquivo}.");
            return fallbackEmbutido();
        }

        private static IEnumerable<string> ObterPastasBuscaFontes()
        {
            string dirPlugin = Plugin.DiretorioPlugin;
            if (!string.IsNullOrEmpty(dirPlugin))
            {
                yield return Path.Combine(dirPlugin, "fontes");
                yield return Path.Combine(dirPlugin, "dados", "fontes");
                yield return dirPlugin;
            }

            if (!string.IsNullOrEmpty(_pastaDados))
            {
                yield return Path.Combine(_pastaDados, "fontes");
                DirectoryInfo pai = Directory.GetParent(_pastaDados);
                if (pai != null)
                {
                    yield return Path.Combine(pai.FullName, "fontes");
                }
            }
        }
    }
}
