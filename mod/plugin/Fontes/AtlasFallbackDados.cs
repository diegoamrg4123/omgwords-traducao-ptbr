using System.Collections.Generic;
using Newtonsoft.Json;

namespace OmgWordsPtBr.FontesInterno
{
    internal sealed class AtlasFallbackDados
    {
        [JsonProperty("versao")]
        public int Versao { get; set; }

        [JsonProperty("fonte_origem")]
        public string FonteOrigem { get; set; }

        [JsonProperty("render_size_px")]
        public int RenderSizePx { get; set; }

        [JsonProperty("atlas_width")]
        public int AtlasWidth { get; set; }

        [JsonProperty("atlas_height")]
        public int AtlasHeight { get; set; }

        [JsonProperty("atlas_padding")]
        public int AtlasPadding { get; set; }

        [JsonProperty("face_info")]
        public FaceInfoDados FaceInfo { get; set; }

        [JsonProperty("glyphs")]
        public List<GlifoDados> Glyphs { get; set; }
    }

    internal sealed class FaceInfoDados
    {
        [JsonProperty("family_name")]
        public string FamilyName { get; set; }

        [JsonProperty("style_name")]
        public string StyleName { get; set; }

        [JsonProperty("point_size")]
        public int PointSize { get; set; }

        [JsonProperty("scale")]
        public float Scale { get; set; }

        [JsonProperty("line_height")]
        public float LineHeight { get; set; }

        [JsonProperty("ascent_line")]
        public float AscentLine { get; set; }

        [JsonProperty("cap_line")]
        public float CapLine { get; set; }

        [JsonProperty("mean_line")]
        public float MeanLine { get; set; }

        [JsonProperty("baseline")]
        public float Baseline { get; set; }

        [JsonProperty("descent_line")]
        public float DescentLine { get; set; }

        [JsonProperty("superscript_offset")]
        public float SuperscriptOffset { get; set; }

        [JsonProperty("superscript_size")]
        public float SuperscriptSize { get; set; }

        [JsonProperty("subscript_offset")]
        public float SubscriptOffset { get; set; }

        [JsonProperty("subscript_size")]
        public float SubscriptSize { get; set; }

        [JsonProperty("underline_offset")]
        public float UnderlineOffset { get; set; }

        [JsonProperty("underline_thickness")]
        public float UnderlineThickness { get; set; }

        [JsonProperty("strikethrough_offset")]
        public float StrikethroughOffset { get; set; }

        [JsonProperty("strikethrough_thickness")]
        public float StrikethroughThickness { get; set; }

        [JsonProperty("tab_width")]
        public float TabWidth { get; set; }
    }

    internal sealed class GlifoDados
    {
        [JsonProperty("unicode")]
        public uint Unicode { get; set; }

        [JsonProperty("index")]
        public uint Index { get; set; }

        [JsonProperty("x")]
        public int X { get; set; }

        [JsonProperty("y")]
        public int Y { get; set; }

        [JsonProperty("w")]
        public int W { get; set; }

        [JsonProperty("h")]
        public int H { get; set; }

        [JsonProperty("bx")]
        public float Bx { get; set; }

        [JsonProperty("by")]
        public float By { get; set; }

        [JsonProperty("adv")]
        public float Adv { get; set; }
    }
}
