using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssGame
{
    /// <summary>
    /// Shared URP PBR & Custom HLSL Material Library for Phase 1 Dark Fantasy environments.
    /// Every material uses shared instances + GPU Instancing / SRP Batcher compatibility to minimize Draw Calls & SetPass calls.
    /// </summary>
    public static class PbrMaterialLibrary
    {
        private static readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static Texture2D _softParticleTex;
        private static Texture2D _softShadowTex;

        public static Material GothicBrickWall(Color? tint = null)
        {
            Color c = tint ?? new Color(0.95f, 0.93f, 0.92f, 1f);
            string key = "GothicBrickWall_" + ColorUtility.ToHtmlStringRGB(c);
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = BuildDirectUrpPbr("M_GothicBrickWall", "T_GothicBrickWall", c, metallic: 0.04f, smoothnessScale: 0.88f, bumpScale: 1.45f, aoStrength: 0.92f);
            _cache[key] = m;
            return m;
        }

        public static Material MossyGothicBrick(Color? tint = null)
        {
            Color c = tint ?? new Color(0.93f, 0.96f, 0.91f, 1f);
            string key = "MossyGothicBrick_" + ColorUtility.ToHtmlStringRGB(c);
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = BuildDirectUrpPbr("M_MossyGothicBrick", "T_GothicMossBrick", c, metallic: 0.03f, smoothnessScale: 0.92f, bumpScale: 1.45f, aoStrength: 0.92f);
            _cache[key] = m;
            return m;
        }

        public static Material GothicCutStone(Color? tint = null)
        {
            Color c = tint ?? new Color(0.95f, 0.94f, 0.95f, 1f);
            string key = "GothicCutStone_" + ColorUtility.ToHtmlStringRGB(c);
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = BuildDirectUrpPbr("M_GothicCutStone", "T_GothicCutStone", c, metallic: 0.05f, smoothnessScale: 0.90f, bumpScale: 1.28f, aoStrength: 0.88f);
            _cache[key] = m;
            return m;
        }

        public static Material GothicBrickFloor(Color? tint = null)
        {
            Color c = tint ?? new Color(0.94f, 0.93f, 0.94f, 1f);
            string key = "GothicBrickFloor_" + ColorUtility.ToHtmlStringRGB(c);
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = BuildDirectUrpPbr("M_GothicBrickFloor", "T_GothicBrickFloor", c, metallic: 0.06f, smoothnessScale: 0.96f, bumpScale: 1.22f, aoStrength: 0.90f);
            _cache[key] = m;
            return m;
        }

        public static Material GothicStone(Color? tint = null)
        {
            return GothicCutStone(tint ?? new Color(0.92f, 0.90f, 0.89f, 1f));
        }

        public static Material CathedralFloor(Color? tint = null)
        {
            return GothicBrickFloor(tint ?? new Color(0.94f, 0.93f, 0.94f, 1f));
        }

        public static Material MossyRuins(Color? tint = null)
        {
            return MossyGothicBrick(tint ?? new Color(0.92f, 0.95f, 0.90f, 1f));
        }

        public static Material WroughtIron()
        {
            if (_cache.TryGetValue("WroughtIron", out var m) && m != null) return m;
            m = BuildUrpPbr("M_WroughtIron", "T_WroughtIron", new Color(0.76f, 0.79f, 0.86f, 1f), metallic: 0.86f, smoothness: 0.54f, bumpScale: 0.95f, aoStrength: 0.80f);
            _cache["WroughtIron"] = m;
            return m;
        }

        public static Material AgedOakWood()
        {
            if (_cache.TryGetValue("AgedOakWood", out var m) && m != null) return m;
            m = BuildUrpPbr("M_AgedOakWood", "T_AgedOakWood", new Color(0.68f, 0.62f, 0.56f, 1f), metallic: 0.02f, smoothness: 0.22f, bumpScale: 1.00f, aoStrength: 0.88f);
            _cache["AgedOakWood"] = m;
            return m;
        }

        public static Material RunicGold()
        {
            if (_cache.TryGetValue("RunicGold", out var m) && m != null) return m;
            m = BuildUrpPbr("M_RunicGold", "T_WroughtIron", new Color(0.92f, 0.72f, 0.30f, 1f), metallic: 0.88f, smoothness: 0.68f, bumpScale: 0.65f, aoStrength: 0.65f);
            _cache["RunicGold"] = m;
            return m;
        }

        public static Material AbyssalCrystal(Color baseCol, Color rimCol, float pulseSpeed = 2.2f)
        {
            string key = $"Crystal_{ColorUtility.ToHtmlStringRGB(baseCol)}_{ColorUtility.ToHtmlStringRGB(rimCol)}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            Shader sh = Resources.Load<Shader>("Shaders/AbyssalCrystalLit")
                        ?? Shader.Find("AbyssalDungeon/CrystalLit")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard");

            m = new Material(sh) { name = "M_" + key, enableInstancing = true };
            Texture2D alb = LoadPbrTex("T_AbyssalCrystal_Albedo");
            Texture2D nrm = LoadPbrTex("T_AbyssalCrystal_Normal");
            Texture2D emi = LoadPbrTex("T_AbyssalCrystal_Emission");

            if (m.HasProperty("_BaseMap") && alb != null) m.SetTexture("_BaseMap", alb);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_BumpMap") && nrm != null) m.SetTexture("_BumpMap", nrm);
            if (m.HasProperty("_EmissionMap") && emi != null) m.SetTexture("_EmissionMap", emi);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", rimCol * 1.35f);
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", rimCol * 1.65f);
            if (m.HasProperty("_PulseSpeed")) m.SetFloat("_PulseSpeed", pulseSpeed);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.86f);
            m.EnableKeyword("_EMISSION");

            _cache[key] = m;
            return m;
        }

        public static Material TorchFlame(Color outerCol, Color coreCol)
        {
            string key = $"Flame_{ColorUtility.ToHtmlStringRGB(outerCol)}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            Shader sh = Resources.Load<Shader>("Shaders/AbyssalTorchFlame")
                        ?? Shader.Find("AbyssalDungeon/TorchFlame");

            if (sh != null)
            {
                m = new Material(sh) { name = "M_" + key, enableInstancing = true };
                m.SetColor("_CoreColor", coreCol * 2.4f);
                m.SetColor("_OuterColor", outerCol * 1.9f);
            }
            else
            {
                m = CharacterVisualFactory.MakeTransparentMat(new Color(outerCol.r, outerCol.g, outerCol.b, 0.85f), outerCol * 2.5f);
            }
            _cache[key] = m;
            return m;
        }

        public static Material GroundMist(Color mistColor)
        {
            string key = $"Mist_{ColorUtility.ToHtmlStringRGBA(mistColor)}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            Shader sh = Resources.Load<Shader>("Shaders/AbyssalGroundMist")
                        ?? Shader.Find("AbyssalDungeon/GroundMist");

            if (sh != null)
            {
                m = new Material(sh) { name = "M_" + key, enableInstancing = true };
                m.SetColor("_MistColor", mistColor);
            }
            else
            {
                m = CharacterVisualFactory.MakeTransparentMat(mistColor);
            }
            _cache[key] = m;
            return m;
        }

        public static Material LightShaft(Color beamColor, float intensity = 0.62f)
        {
            string key = $"LightShaft_{ColorUtility.ToHtmlStringRGBA(beamColor)}_{intensity:0.00}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            Shader sh = Resources.Load<Shader>("Shaders/AbyssalLightShaft")
                        ?? Shader.Find("AbyssalDungeon/LightShaft");

            if (sh != null)
            {
                m = new Material(sh) { name = "M_" + key, enableInstancing = true };
                m.SetColor("_Color", beamColor);
                m.SetFloat("_Intensity", intensity);
                m.SetFloat("_FresnelPower", 3.2f);
                m.SetFloat("_ScrollSpeed", 0.20f);
                m.SetFloat("_FadeDist", 4.6f);
            }
            else
            {
                m = CharacterVisualFactory.MakeTransparentMat(new Color(beamColor.r, beamColor.g, beamColor.b, 0.05f), beamColor * 0.4f);
            }
            _cache[key] = m;
            return m;
        }

        public static Material AncientRuneGlow(Color runeColor)
        {
            string key = $"RuneGlow_{ColorUtility.ToHtmlStringRGB(runeColor)}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = AbyssalCrystal(runeColor * 0.72f, runeColor * 1.45f, 2.0f);
            _cache[key] = m;
            return m;
        }

        public static Material SurfaceDecal(bool battleScorch)
        {
            string key = battleScorch ? "DecalScorch" : "DecalCracksMoss";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;

            Texture2D tex = LoadPbrTex(battleScorch ? "T_DecalBattleScorch" : "T_DecalCracksMoss");
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(sh) { name = "M_" + key, enableInstancing = true };

            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 2990; // URP Transparent pass (>= 2501 so alpha blend actually executes!), below mist & VFX

            Color tint = battleScorch ? new Color(0.10f, 0.08f, 0.08f, 0.52f) : new Color(0.45f, 0.50f, 0.42f, 0.42f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            m.color = tint;
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            _cache[key] = m;
            return m;
        }

        public static Material SoftShadowDecalMaterial()
        {
            if (_cache.TryGetValue("SoftShadowDecal", out var m) && m != null) return m;

            if (_softShadowTex == null)
            {
                int sz = 64;
                _softShadowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    name = "T_SoftContactShadow",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var cols = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float ny = (y / (float)(sz - 1)) * 2f - 1f;
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x / (float)(sz - 1)) * 2f - 1f;
                        float distSq = nx * nx + ny * ny;
                        float falloff = Mathf.Clamp01(1f - distSq * 1.15f);
                        float smooth = falloff * falloff * (3f - 2f * falloff);
                        byte a = (byte)Mathf.RoundToInt(smooth * 175f);
                        cols[y * sz + x] = new Color32(6, 5, 8, a);
                    }
                }
                _softShadowTex.SetPixels32(cols);
                _softShadowTex.Apply(false, false);
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(sh) { name = "M_SoftContactShadow", enableInstancing = true };
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            m.color = Color.white;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _softShadowTex);
            m.mainTexture = _softShadowTex;
            m.renderQueue = 2992; // URP Transparent pass (>= 2501) so radial shadow alpha blends cleanly!
            _cache["SoftShadowDecal"] = m;
            return m;
        }

        public static Material SoftAdditiveParticleMaterial()
        {
            if (_cache.TryGetValue("SoftParticleAdd", out var m) && m != null) return m;

            if (_softParticleTex == null)
            {
                int sz = 64;
                _softParticleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    name = "T_SoftGlowParticle",
                    wrapMode = TextureWrapMode.Clamp
                };
                var cols = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float ny = (y / (float)(sz - 1)) * 2f - 1f;
                    for (int x = 0; x < sz; x++)
                    {
                        float nx = (x / (float)(sz - 1)) * 2f - 1f;
                        float r = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                        byte a = (byte)Mathf.RoundToInt(r * r * 255f);
                        cols[y * sz + x] = new Color32(255, 255, 255, a);
                    }
                }
                _softParticleTex.SetPixels32(cols);
                _softParticleTex.Apply(false, false);
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = "M_SoftGlowParticle" };
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // Additive
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _softParticleTex);
            m.mainTexture = _softParticleTex;
            m.renderQueue = 3010;
            _cache["SoftParticleAdd"] = m;
            return m;
        }

        private static Material BuildDirectUrpPbr(
            string matName,
            string prefix,
            Color baseColor,
            float metallic,
            float smoothnessScale,
            float bumpScale,
            float aoStrength)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = matName, enableInstancing = true };

            Texture2D alb = LoadPbrTex(prefix + "_Albedo");
            Texture2D nrm = LoadPbrTex(prefix + "_Normal");
            Texture2D msk = LoadPbrTex(prefix + "_Mask");
            Texture2D ao  = LoadPbrTex(prefix + "_AO");

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            m.color = baseColor;

            if (alb != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
                m.mainTexture = alb;
                m.mainTextureScale = Vector2.one;
            }

            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }

            if (msk != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", msk);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothnessScale);
            }
            else
            {
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Clamp01(smoothnessScale * 0.32f));
            }

            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);

            if (ao != null && m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", ao);
                if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", aoStrength);
                m.EnableKeyword("_OCCLUSIONMAP");
            }

            return m;
        }

        private static Material BuildUrpPbr(
            string matName,
            string prefix,
            Color baseColor,
            float metallic,
            float smoothness,
            float bumpScale,
            float aoStrength)
        {
            // Prefer persistent Editor-created Material in Resources if available
            Material saved = Resources.Load<Material>("Environment/Materials/" + matName);
            if (saved != null)
            {
                var inst = new Material(saved) { name = matName, enableInstancing = true };
                if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", baseColor);
                inst.color = baseColor;
                if (prefix == "T_GothicStone")
                {
                    inst.mainTextureScale = new Vector2(1.5f, 1.5f);
                    if (inst.HasProperty("_BumpScale")) inst.SetFloat("_BumpScale", 1.25f);
                }
                else if (prefix == "T_CathedralFloor" || prefix == "T_MossyRuins")
                {
                    inst.mainTextureScale = new Vector2(2f, 2f);
                    if (inst.HasProperty("_BumpScale")) inst.SetFloat("_BumpScale", 1.15f);
                }
                return inst;
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = matName, enableInstancing = true };

            Texture2D alb = LoadPbrTex(prefix + "_Albedo");
            Texture2D nrm = LoadPbrTex(prefix + "_Normal");
            Texture2D msk = LoadPbrTex(prefix + "_Mask");
            Texture2D ao  = LoadPbrTex(prefix + "_AO");

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            m.color = baseColor;

            if (alb != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
                m.mainTexture = alb;
            }

            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }

            if (msk != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", msk);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);

            if (ao != null && m.HasProperty("_OcclusionMap"))
            {
                m.SetTexture("_OcclusionMap", ao);
                if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", aoStrength);
                m.EnableKeyword("_OCCLUSIONMAP");
            }

            return m;
        }

        public static Texture2D LoadPbrTex(string name)
        {
            if (_texCache.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Environment/PBR/" + name);
            if (t != null)
            {
                t.wrapMode = TextureWrapMode.Repeat;
                t.anisoLevel = 8;
                _texCache[name] = t;
            }
            return t;
        }
    }
}

