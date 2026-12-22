using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace OmgWordsPtBr
{
    /// <summary>
    /// Substitui os sprites pixel art dos espacos vazios de Reliquia e Dadiva
    /// (RelicFrameSpot e BoonFrameSpot, 83x82 em sharedassets0.assets) pelas versoes
    /// em portugues ("Reliquia" e "Dadiva") geradas por scripts/gerar_sprites_espacos.py.
    /// </summary>
    internal static class SpritesEspacosMod
    {
        private static Sprite _spriteReliquia;
        private static Sprite _spriteDadiva;
        private static bool _logadoReliquia;
        private static bool _logadoDadiva;

        internal static void AplicarEm(SpriteRenderer sr, ItemType tipo, ManualLogSource log)
        {
            if (sr == null || sr.sprite == null)
            {
                return;
            }

            if (tipo == ItemType.Relic && sr.sprite.name == "RelicFrameSpot")
            {
                Sprite novo = ObterOuCriarSprite(
                    ref _spriteReliquia,
                    SpritesEspacosDados.ObterRelicFrameSpotPng(),
                    "OMGWords_PTBR_RelicFrameSpot",
                    sr.sprite,
                    log);
                if (novo != null)
                {
                    sr.sprite = novo;
                    if (!_logadoReliquia)
                    {
                        _logadoReliquia = true;
                        log?.LogInfo($"[Sprites] RelicFrameSpot substituido por versao PT-BR ('Reliquia', {novo.texture.width}x{novo.texture.height}).");
                    }
                }
            }
            else if (tipo == ItemType.Boon && sr.sprite.name == "BoonFrameSpot")
            {
                Sprite novo = ObterOuCriarSprite(
                    ref _spriteDadiva,
                    SpritesEspacosDados.ObterBoonFrameSpotPng(),
                    "OMGWords_PTBR_BoonFrameSpot",
                    sr.sprite,
                    log);
                if (novo != null)
                {
                    sr.sprite = novo;
                    if (!_logadoDadiva)
                    {
                        _logadoDadiva = true;
                        log?.LogInfo($"[Sprites] BoonFrameSpot substituido por versao PT-BR ('Dadiva', {novo.texture.width}x{novo.texture.height}).");
                    }
                }
            }
        }

        internal static void AplicarEmCena(ManualLogSource log)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return;
            }

            ItemFrameSpot[] spots = UnityEngine.Object.FindObjectsOfType<ItemFrameSpot>(true);
            if (spots == null)
            {
                return;
            }

            for (int i = 0; i < spots.Length; i++)
            {
                ItemFrameSpot spot = spots[i];
                if (spot != null)
                {
                    AplicarEm(spot.GetComponent<SpriteRenderer>(), spot.ItemType, log);
                }
            }
        }

        private static Sprite ObterOuCriarSprite(
            ref Sprite cache,
            byte[] pngBytes,
            string nome,
            Sprite original,
            ManualLogSource log)
        {
            if (cache != null)
            {
                return cache;
            }

            if (pngBytes == null || pngBytes.Length == 0)
            {
                return null;
            }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.name = nome + "_Tex";
            if (!ImageConversion.LoadImage(tex, pngBytes, false))
            {
                UnityEngine.Object.Destroy(tex);
                log?.LogWarning($"[Sprites] Falha ao decodificar PNG de {nome}.");
                return null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 1;
            tex.Apply(false, false);
            UnityEngine.Object.DontDestroyOnLoad(tex);

            float ppu = original != null && original.pixelsPerUnit > 0f ? original.pixelsPerUnit : 100f;
            Vector2 pivotNorm = new Vector2(0.5f, 43f / 82f);
            if (original != null && original.rect.width > 0f && original.rect.height > 0f)
            {
                pivotNorm = new Vector2(
                    original.pivot.x / original.rect.width,
                    original.pivot.y / original.rect.height);
            }

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                pivotNorm,
                ppu);
            sp.name = nome;
            UnityEngine.Object.DontDestroyOnLoad(sp);
            cache = sp;
            return sp;
        }
    }

    [HarmonyPatch(typeof(ItemFrameSpot), nameof(ItemFrameSpot.SetSpot), new[] { typeof(Vector2) })]
    internal static class PatchItemFrameSpotSetSpot
    {
        private static void Postfix(ItemFrameSpot __instance)
        {
            if (Plugin.Configuracao != null && !Plugin.Configuracao.AtivarTraducao.Value)
            {
                return;
            }

            if (__instance != null)
            {
                SpritesEspacosMod.AplicarEm(__instance.GetComponent<SpriteRenderer>(), __instance.ItemType, Plugin.Log);
            }
        }
    }
}
