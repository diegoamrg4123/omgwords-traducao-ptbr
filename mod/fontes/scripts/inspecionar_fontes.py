"""Inspeciona fontes TMP, Font (TTF), materiais, SpriteAtlas e sprites de letras do OMG Words.

Somente leitura na pasta do jogo. Salva relatorio JSON e PNGs de inspecao
na pasta de saida informada (ex.: pasta temporaria fora do repositorio).

Uso:
  python -I mod/fontes/scripts/inspecionar_fontes.py "<OMG Words_Data>" "<pasta_saida>"
"""
import json
import os
import sys
from collections import Counter

import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

data_dir = sys.argv[1]
out_dir = sys.argv[2]
os.makedirs(out_dir, exist_ok=True)

env = UnityPy.load(data_dir)
versao = None
for f in env.files.values():
    v = getattr(f, "unity_version", None)
    if v:
        versao = v
        break
print("Unity:", versao)
gen = TypeTreeGenerator(versao)
gen.load_local_game(os.path.dirname(data_dir.rstrip("/\\")))
env.typetree_generator = gen

# Mapas auxiliares
monoscripts = {}
gameobjects = {}
by_key = {}

for obj in env.objects:
    key = (obj.assets_file.name.lower(), obj.path_id)
    by_key[key] = obj
    if obj.type.name == "MonoScript":
        monoscripts[key] = obj.read().m_ClassName
    elif obj.type.name == "GameObject":
        gameobjects[key] = obj.read().m_Name


def pptr_bruto(obj, offset):
    raw = obj.get_raw_data()
    return {
        "m_FileID": int.from_bytes(raw[offset:offset + 4], "little", signed=True),
        "m_PathID": int.from_bytes(raw[offset + 4:offset + 12], "little", signed=True),
    }


def resolver_obj(obj, pptr):
    if not isinstance(pptr, dict):
        return None
    fid = pptr.get("m_FileID", 0)
    pid = pptr.get("m_PathID", 0)
    if pid == 0:
        return None
    if fid == 0:
        nome = obj.assets_file.name
    else:
        if fid - 1 < 0 or fid - 1 >= len(obj.assets_file.externals):
            return None
        nome = os.path.basename(obj.assets_file.externals[fid - 1].path)
    return by_key.get((nome.lower(), pid))


def resolver_nome(obj, pptr, tabela):
    fid, pid = pptr.get("m_FileID", 0), pptr.get("m_PathID", 0)
    if pid == 0:
        return ""
    if fid == 0:
        nome = obj.assets_file.name
    else:
        if fid - 1 < 0 or fid - 1 >= len(obj.assets_file.externals):
            return ""
        nome = os.path.basename(obj.assets_file.externals[fid - 1].path)
    return tabela.get((nome.lower(), pid), "")


fonts_ttf = []
tmp_fonts = []
sprite_atlases = []
tmp_usage = Counter()
tmp_usage_examples = {}
ui_text_fonts = Counter()

tex_dir = os.path.join(out_dir, "texturas")
os.makedirs(tex_dir, exist_ok=True)
ttf_dir = os.path.join(out_dir, "ttfs")
os.makedirs(ttf_dir, exist_ok=True)

saved_textures = set()


def save_tex(tex_obj, prefix=""):
    if tex_obj is None:
        return None
    key = (tex_obj.assets_file.name.lower(), tex_obj.path_id)
    d = tex_obj.read()
    info = {
        "name": d.m_Name,
        "arquivo": tex_obj.assets_file.name,
        "path_id": tex_obj.path_id,
        "width": d.m_Width,
        "height": d.m_Height,
        "format": str(d.m_TextureFormat),
        "mipmap_count": getattr(d, "m_MipCount", None),
    }
    try:
        ts = d.m_TextureSettings
        info["filter_mode"] = ts.m_FilterMode
        info["aniso"] = ts.m_Aniso
        info["wrap_u"] = ts.m_WrapU
        info["wrap_v"] = ts.m_WrapV
    except Exception:
        pass
    if key not in saved_textures:
        saved_textures.add(key)
        safe = "".join(c if c.isalnum() or c in "._-" else "_" for c in (prefix + d.m_Name))
        png_path = os.path.join(tex_dir, f"{safe}_{tex_obj.path_id}.png")
        try:
            d.image.save(png_path)
            info["saved_png"] = png_path
        except Exception as e:
            info["save_error"] = str(e)
    return info


def inspect_material(mat_obj):
    if mat_obj is None:
        return None
    tree = mat_obj.read_typetree()
    shader_obj = resolver_obj(mat_obj, tree.get("m_Shader"))
    shader_name = None
    if shader_obj is not None:
        try:
            sd = shader_obj.read()
            shader_name = getattr(sd, "m_ParsedForm", None)
            if shader_name is not None:
                shader_name = shader_name.m_Name
            else:
                shader_name = sd.m_Name
        except Exception:
            try:
                shader_name = shader_obj.read_typetree().get("m_Name")
            except Exception:
                shader_name = f"path_id={shader_obj.path_id}"
    props = tree.get("m_SavedProperties", {})
    floats = {k: v for k, v in props.get("m_Floats", [])} if isinstance(props.get("m_Floats"), list) else props.get("m_Floats", {})
    colors = {k: v for k, v in props.get("m_Colors", [])} if isinstance(props.get("m_Colors"), list) else props.get("m_Colors", {})
    tex_envs = {}
    raw_tex = props.get("m_TexEnvs", [])
    if isinstance(raw_tex, list):
        for k, v in raw_tex:
            tobj = resolver_obj(mat_obj, v.get("m_Texture"))
            tex_envs[k] = tobj.read().m_Name if tobj is not None else None
    elif isinstance(raw_tex, dict):
        for k, v in raw_tex.items():
            tobj = resolver_obj(mat_obj, v.get("m_Texture"))
            tex_envs[k] = tobj.read().m_Name if tobj is not None else None
    return {
        "name": tree.get("m_Name"),
        "arquivo": mat_obj.assets_file.name,
        "path_id": mat_obj.path_id,
        "shader": shader_name,
        "keywords": tree.get("m_ShaderKeywords"),
        "valid_keywords": tree.get("m_ValidKeywords"),
        "floats": floats,
        "colors": colors,
        "tex_envs": tex_envs,
    }


# Primeira passagem: nomes de TMP_FontAsset para mapear uso
tmp_font_names = {}
for obj in env.objects:
    if obj.type.name == "MonoBehaviour":
        sname = resolver_nome(obj, pptr_bruto(obj, 16), monoscripts)
        if sname == "TMP_FontAsset":
            tree = obj.read_typetree()
            tmp_font_names[(obj.assets_file.name.lower(), obj.path_id)] = tree.get("m_Name", "")

for obj in env.objects:
    t = obj.type.name
    if t == "Font":
        try:
            d = obj.read()
            tree = obj.read_typetree()
            font_data = getattr(d, "m_FontData", b"")
            if isinstance(font_data, list):
                font_data = bytes(font_data)
            elif isinstance(font_data, memoryview):
                font_data = font_data.tobytes()
            info = {
                "name": d.m_Name,
                "arquivo": obj.assets_file.name,
                "path_id": obj.path_id,
                "font_names": tree.get("m_FontNames"),
                "font_size": tree.get("m_FontSize"),
                "font_data_len": len(font_data) if font_data else 0,
                "character_rects_len": len(tree.get("m_CharacterRects", [])),
            }
            if font_data:
                ext = ".otf" if font_data[:4] == b"OTTO" else ".ttf"
                safe = "".join(c if c.isalnum() or c in "._-" else "_" for c in d.m_Name)
                p = os.path.join(ttf_dir, f"{safe}_{obj.path_id}{ext}")
                with open(p, "wb") as f:
                    f.write(font_data)
                info["saved_font"] = p
            fonts_ttf.append(info)
        except Exception as e:
            fonts_ttf.append({"arquivo": obj.assets_file.name, "path_id": obj.path_id, "error": str(e)})

    elif t == "SpriteAtlas":
        try:
            tree = obj.read_typetree()
            packed_names = tree.get("m_PackedSpriteNamesToIndex", [])
            render_data_map = tree.get("m_RenderDataMap", [])
            tex_refs = []
            for item in render_data_map:
                # item can be [key, val]
                val = item[1] if isinstance(item, list) and len(item) == 2 else item
                if isinstance(val, dict):
                    tobj = resolver_obj(obj, val.get("texture"))
                    if tobj is not None:
                        tex_refs.append(save_tex(tobj, prefix="atlas_"))
            # Deduplicate tex_refs by (arquivo, path_id)
            seen_t = set()
            uniq_tex = []
            for tr in tex_refs:
                if tr and (tr["arquivo"], tr["path_id"]) not in seen_t:
                    seen_t.add((tr["arquivo"], tr["path_id"]))
                    uniq_tex.append(tr)
            # Also save individual packed sprites info
            packed_sprites = []
            for sp_pptr in tree.get("m_PackedSprites", []):
                sp_obj = resolver_obj(obj, sp_pptr)
                if sp_obj is not None:
                    sd = sp_obj.read()
                    stree = sp_obj.read_typetree()
                    rd = stree.get("m_RD", {})
                    sp_info = {
                        "name": sd.m_Name,
                        "path_id": sp_obj.path_id,
                        "rect": stree.get("m_Rect"),
                        "pivot": stree.get("m_Pivot"),
                        "pixels_to_units": stree.get("m_PixelsToUnits"),
                        "texture_rect": rd.get("textureRect"),
                    }
                    # Save individual sprite image if it looks like alphabet
                    if "alphabet" in tree.get("m_Name", "").lower() or "letter" in tree.get("m_Name", "").lower() or len(packed_names) <= 60:
                        sp_dir = os.path.join(out_dir, "sprites_" + tree.get("m_Name", "atlas"))
                        os.makedirs(sp_dir, exist_ok=True)
                        try:
                            safe_sp = "".join(c if c.isalnum() or c in "._-" else "_" for c in sd.m_Name)
                            sp_path = os.path.join(sp_dir, f"{safe_sp}.png")
                            sd.image.save(sp_path)
                            sp_info["saved_png"] = sp_path
                        except Exception as e:
                            sp_info["save_error"] = str(e)
                    packed_sprites.append(sp_info)
            sprite_atlases.append({
                "name": tree.get("m_Name"),
                "arquivo": obj.assets_file.name,
                "path_id": obj.path_id,
                "packed_names": packed_names,
                "textures": uniq_tex,
                "sprites_count": len(packed_sprites),
                "sprites": packed_sprites,
            })
        except Exception as e:
            sprite_atlases.append({"arquivo": obj.assets_file.name, "path_id": obj.path_id, "error": str(e)})

    elif t == "MonoBehaviour":
        sname = resolver_nome(obj, pptr_bruto(obj, 16), monoscripts)
        if sname == "TMP_FontAsset":
            tree = obj.read_typetree()
            mat_obj = resolver_obj(obj, tree.get("material"))
            src_font_obj = resolver_obj(obj, tree.get("m_SourceFontFile"))
            atlas_tex_list = []
            for tp in tree.get("m_AtlasTextures", []):
                tobj = resolver_obj(obj, tp)
                if tobj is not None:
                    atlas_tex_list.append(save_tex(tobj, prefix="tmp_"))
            if not atlas_tex_list and tree.get("atlas"):
                tobj = resolver_obj(obj, tree.get("atlas"))
                if tobj is not None:
                    atlas_tex_list.append(save_tex(tobj, prefix="tmp_"))
            fallbacks = []
            for fp in tree.get("m_FallbackFontAssetTable", []):
                fobj = resolver_obj(obj, fp)
                if fobj is not None:
                    fallbacks.append(tmp_font_names.get((fobj.assets_file.name.lower(), fobj.path_id), str(fobj.path_id)))

            chars = tree.get("m_CharacterTable", [])
            glyphs = tree.get("m_GlyphTable", [])
            # Sample character + glyph for 'C' and 'A' and 'a'
            glyph_by_idx = {g.get("m_Index"): g for g in glyphs}
            sample_chars = {}
            for target in ["A", "C", "O", "a", "c", "0"]:
                uc = ord(target)
                for c in chars:
                    if c.get("m_Unicode") == uc:
                        gidx = c.get("m_GlyphIndex")
                        sample_chars[target] = {"char": c, "glyph": glyph_by_idx.get(gidx)}
                        break

            tmp_fonts.append({
                "name": tree.get("m_Name"),
                "arquivo": obj.assets_file.name,
                "path_id": obj.path_id,
                "version": tree.get("m_Version"),
                "face_info": tree.get("m_FaceInfo"),
                "atlas_width": tree.get("m_AtlasWidth"),
                "atlas_height": tree.get("m_AtlasHeight"),
                "atlas_padding": tree.get("m_AtlasPadding"),
                "atlas_render_mode": tree.get("m_AtlasRenderMode"),
                "atlas_population_mode": tree.get("m_AtlasPopulationMode"),
                "source_font_file": src_font_obj.read().m_Name if src_font_obj is not None else None,
                "source_font_guid": tree.get("m_SourceFontFile_EditorRef"),
                "creation_settings": tree.get("m_CreationSettings"),
                "material": inspect_material(mat_obj),
                "atlas_textures": atlas_tex_list,
                "fallbacks": fallbacks,
                "n_chars": len(chars),
                "n_glyphs": len(glyphs),
                "chars_str": "".join(chr(c.get("m_Unicode")) for c in chars if c.get("m_Unicode")),
                "sample_chars": sample_chars,
                "normal_style": tree.get("normalStyle"),
                "normal_spacing_offset": tree.get("normalSpacingOffset"),
                "bold_style": tree.get("boldStyle"),
                "bold_spacing": tree.get("boldSpacing"),
                "italic_style": tree.get("italicStyle"),
                "tab_size": tree.get("tabSize"),
            })
        elif sname.startswith("TextMeshPro"):
            tree = obj.read_typetree()
            fobj = resolver_obj(obj, tree.get("m_fontAsset"))
            fname = tmp_font_names.get((fobj.assets_file.name.lower(), fobj.path_id), "<none>") if fobj else "<null>"
            tmp_usage[fname] += 1
            go = resolver_nome(obj, pptr_bruto(obj, 0), gameobjects)
            txt = (tree.get("m_text") or "").replace("\n", "\\n")[:60]
            tmp_usage_examples.setdefault(fname, [])
            if len(tmp_usage_examples[fname]) < 10:
                tmp_usage_examples[fname].append({"go": go, "script": sname, "text": txt, "fontSize": tree.get("m_fontSize")})
        elif sname == "Text":
            tree = obj.read_typetree()
            fd = tree.get("m_FontData", {})
            fobj = resolver_obj(obj, fd.get("m_Font"))
            fname = fobj.read().m_Name if fobj else "<null>"
            ui_text_fonts[fname] += 1

report = {
    "unity_version": versao,
    "fonts_ttf": fonts_ttf,
    "tmp_fonts": tmp_fonts,
    "sprite_atlases": sprite_atlases,
    "tmp_usage": dict(tmp_usage),
    "tmp_usage_examples": tmp_usage_examples,
    "ui_text_fonts": dict(ui_text_fonts),
}

out_json = os.path.join(out_dir, "inspecao_fontes.json")
with open(out_json, "w", encoding="utf-8") as f:
    json.dump(report, f, ensure_ascii=False, indent=2, default=str)

print("Relatorio salvo em:", out_json)
print("Fonts (TTF):", len(fonts_ttf))
for ft in fonts_ttf:
    print("  Font:", ft.get("name"), "len=", ft.get("font_data_len"), "chars=", ft.get("character_rects_len"))
print("TMP_FontAssets:", len(tmp_fonts))
for tf in tmp_fonts:
    print("  TMP:", tf.get("name"), "mode=", tf.get("atlas_population_mode"), "render=", tf.get("atlas_render_mode"),
          "size=", tf.get("atlas_width"), "x", tf.get("atlas_height"), "pad=", tf.get("atlas_padding"),
          "shader=", (tf.get("material") or {}).get("shader"), "src=", tf.get("source_font_file"),
          "usage=", tmp_usage.get(tf.get("name"), 0))
print("SpriteAtlases:", len(sprite_atlases))
for sa in sprite_atlases:
    print("  Atlas:", sa.get("name"), "sprites=", sa.get("sprites_count"), "names=", sa.get("packed_names")[:15])
print("UI Text (legacy) fonts:", dict(ui_text_fonts))
