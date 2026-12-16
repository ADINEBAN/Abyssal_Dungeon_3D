using System;
using UnityEngine;
using UnityEngine.Rendering;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    /// <summary>
    /// All 7 Dark Fantasy environments specified in Master Prompt Section 2.1.
    /// </summary>
    public enum DungeonBiome
    {
        ForgottenTemple = 0,
        AncientDungeon = 1,
        UndergroundFortress = 2,
        AbyssalCave = 3,
        CrystalChamber = 4,
        CursedForest = 5,
        BossArena = 6
    }

    [Serializable]
    public struct BiomeAtmosphereData
    {
        public DungeonBiome biome;
        public string vietnameseTitle;
        public string ambienceClipName;

        // Trilight Ambient & Fog
        public Color skyAmbient;
        public Color equatorAmbient;
        public Color groundAmbient;
        public Color fogColor;
        public float fogStart;
        public float fogEnd;
        public Color cameraBgColor;

        // Main Directional Rim / Shaft Light
        public Color sunColor;
        public float sunIntensity;
        public Vector3 sunEuler;

        // Torches, Mist & Floating Environmental Particles
        public Color torchLightColor;
        public Color torchCoreColor;
        public Color mistColor;
        public Color particleColor;
        public float particleRiseSpeed;
        public float particleSize;

        // Material Tints
        public Color wallStoneTint;
        public Color floorStoneTint;
        public bool preferMossyStone;
    }

    public static class BiomeAtmosphereLibrary
    {
        public static BiomeAtmosphereData Get(DungeonBiome biome)
        {
            return GetBuiltIn(biome);
        }

        public static DungeonBiome BiomeForDungeonRoom(int roomIndex, RoomType type)
        {
            if (type == RoomType.Boss) return DungeonBiome.BossArena;
            switch (roomIndex)
            {
                case 0: return DungeonBiome.ForgottenTemple;
                case 1: return DungeonBiome.AncientDungeon;
                case 2: return DungeonBiome.UndergroundFortress;
                case 3: return DungeonBiome.AbyssalCave;
                case 4: return DungeonBiome.CrystalChamber;
                case 5: return DungeonBiome.CursedForest;
                default: return DungeonBiome.BossArena;
            }
        }

        public static BiomeAtmosphereData GetBuiltIn(DungeonBiome biome)
        {
            // Clean neutral key/ambient light + warm medieval torchlight across all biomes so characters & stone walls
            // retain crisp, natural colors with strong figure-ground separation (zero purple/green/cyan skin wash!).
            Color warmTorchLight = new Color(1.00f, 0.64f, 0.26f);
            Color warmTorchCore = new Color(1.00f, 0.90f, 0.56f);

            switch (biome)
            {
                case DungeonBiome.ForgottenTemple:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Đền Thờ Lãng Quên (Forgotten Temple)",
                        ambienceClipName = "amb_forgotten_temple",
                        skyAmbient = new Color(0.42f, 0.42f, 0.46f),
                        equatorAmbient = new Color(0.32f, 0.30f, 0.32f),
                        groundAmbient = new Color(0.21f, 0.20f, 0.20f),
                        fogColor = new Color(0.09f, 0.10f, 0.12f),
                        fogStart = 32f,
                        fogEnd = 96f,
                        cameraBgColor = new Color(0.05f, 0.06f, 0.08f),
                        sunColor = new Color(0.98f, 0.94f, 0.88f),
                        sunIntensity = 1.44f,
                        sunEuler = new Vector3(48f, -38f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.38f, 0.40f, 0.46f, 0.18f),
                        particleColor = new Color(0.95f, 0.86f, 0.68f, 0.42f),
                        particleRiseSpeed = 0.18f,
                        particleSize = 0.09f,
                        wallStoneTint = new Color(0.92f, 0.89f, 0.85f),
                        floorStoneTint = new Color(0.92f, 0.89f, 0.85f),
                        preferMossyStone = false
                    };

                case DungeonBiome.AncientDungeon:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Ngục Cổ Đá Đen (Ancient Dungeon)",
                        ambienceClipName = "amb_ancient_dungeon",
                        skyAmbient = new Color(0.38f, 0.39f, 0.44f),
                        equatorAmbient = new Color(0.30f, 0.29f, 0.32f),
                        groundAmbient = new Color(0.20f, 0.19f, 0.20f),
                        fogColor = new Color(0.08f, 0.09f, 0.11f),
                        fogStart = 32f,
                        fogEnd = 94f,
                        cameraBgColor = new Color(0.04f, 0.05f, 0.07f),
                        sunColor = new Color(0.96f, 0.95f, 0.94f),
                        sunIntensity = 1.40f,
                        sunEuler = new Vector3(50f, -32f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.34f, 0.36f, 0.42f, 0.18f),
                        particleColor = new Color(0.88f, 0.84f, 0.76f, 0.38f),
                        particleRiseSpeed = 0.14f,
                        particleSize = 0.08f,
                        wallStoneTint = new Color(0.90f, 0.89f, 0.90f),
                        floorStoneTint = new Color(0.88f, 0.87f, 0.88f),
                        preferMossyStone = false
                    };

                case DungeonBiome.UndergroundFortress:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Pháo Đài Ngầm Sắt Nung (Underground Fortress)",
                        ambienceClipName = "amb_underground_fortress",
                        skyAmbient = new Color(0.30f, 0.28f, 0.28f),
                        equatorAmbient = new Color(0.23f, 0.21f, 0.21f),
                        groundAmbient = new Color(0.12f, 0.10f, 0.10f),
                        fogColor = new Color(0.09f, 0.08f, 0.08f),
                        fogStart = 34f,
                        fogEnd = 100f,
                        cameraBgColor = new Color(0.06f, 0.05f, 0.05f),
                        sunColor = new Color(0.97f, 0.92f, 0.88f),
                        sunIntensity = 1.22f,
                        sunEuler = new Vector3(46f, -28f, 0f),
                        torchLightColor = new Color(1.00f, 0.58f, 0.22f),
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.40f, 0.34f, 0.30f, 0.18f),
                        particleColor = new Color(1.00f, 0.62f, 0.24f, 0.60f),
                        particleRiseSpeed = 0.55f,
                        particleSize = 0.075f,
                        wallStoneTint = new Color(0.80f, 0.78f, 0.77f),
                        floorStoneTint = new Color(0.70f, 0.68f, 0.68f),
                        preferMossyStone = false
                    };

                case DungeonBiome.AbyssalCave:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Hang Động Vực Thẳm Cổ Ngữ (Abyssal Cave)",
                        ambienceClipName = "amb_abyssal_cave",
                        skyAmbient = new Color(0.29f, 0.29f, 0.34f),
                        equatorAmbient = new Color(0.22f, 0.22f, 0.25f),
                        groundAmbient = new Color(0.11f, 0.10f, 0.12f),
                        fogColor = new Color(0.07f, 0.07f, 0.10f),
                        fogStart = 35f,
                        fogEnd = 104f,
                        cameraBgColor = new Color(0.05f, 0.05f, 0.08f),
                        sunColor = new Color(0.95f, 0.94f, 0.96f),
                        sunIntensity = 1.22f,
                        sunEuler = new Vector3(48f, -40f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.36f, 0.34f, 0.44f, 0.18f),
                        particleColor = new Color(0.76f, 0.58f, 1.00f, 0.52f),
                        particleRiseSpeed = 0.26f,
                        particleSize = 0.085f,
                        wallStoneTint = new Color(0.82f, 0.80f, 0.83f),
                        floorStoneTint = new Color(0.72f, 0.71f, 0.74f),
                        preferMossyStone = false
                    };

                case DungeonBiome.CrystalChamber:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Điện Tinh Thể Aether (Crystal Chamber)",
                        ambienceClipName = "amb_crystal_chamber",
                        skyAmbient = new Color(0.29f, 0.32f, 0.36f),
                        equatorAmbient = new Color(0.22f, 0.24f, 0.26f),
                        groundAmbient = new Color(0.11f, 0.12f, 0.13f),
                        fogColor = new Color(0.07f, 0.09f, 0.12f),
                        fogStart = 36f,
                        fogEnd = 108f,
                        cameraBgColor = new Color(0.04f, 0.06f, 0.09f),
                        sunColor = new Color(0.94f, 0.96f, 0.98f),
                        sunIntensity = 1.24f,
                        sunEuler = new Vector3(50f, -35f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.34f, 0.44f, 0.52f, 0.18f),
                        particleColor = new Color(0.45f, 0.90f, 1.00f, 0.55f),
                        particleRiseSpeed = 0.30f,
                        particleSize = 0.085f,
                        wallStoneTint = new Color(0.82f, 0.84f, 0.86f),
                        floorStoneTint = new Color(0.73f, 0.75f, 0.78f),
                        preferMossyStone = false
                    };

                case DungeonBiome.CursedForest:
                    return new BiomeAtmosphereData
                    {
                        biome = biome,
                        vietnameseTitle = "Thánh Điện Rừng Nguyền Rủa (Cursed Forest)",
                        ambienceClipName = "amb_cursed_forest",
                        skyAmbient = new Color(0.29f, 0.32f, 0.30f),
                        equatorAmbient = new Color(0.22f, 0.24f, 0.22f),
                        groundAmbient = new Color(0.11f, 0.12f, 0.11f),
                        fogColor = new Color(0.07f, 0.09f, 0.08f),
                        fogStart = 35f,
                        fogEnd = 104f,
                        cameraBgColor = new Color(0.04f, 0.06f, 0.05f),
                        sunColor = new Color(0.95f, 0.96f, 0.92f),
                        sunIntensity = 1.22f,
                        sunEuler = new Vector3(46f, -30f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.32f, 0.40f, 0.35f, 0.18f),
                        particleColor = new Color(0.55f, 0.95f, 0.62f, 0.50f),
                        particleRiseSpeed = 0.22f,
                        particleSize = 0.09f,
                        wallStoneTint = new Color(0.82f, 0.84f, 0.80f),
                        floorStoneTint = new Color(0.74f, 0.76f, 0.72f),
                        preferMossyStone = true
                    };

                default: // BossArena
                    return new BiomeAtmosphereData
                    {
                        biome = DungeonBiome.BossArena,
                        vietnameseTitle = "Đại Thánh Đường Thẳm Sâu (Boss Arena)",
                        ambienceClipName = "amb_boss_arena",
                        skyAmbient = new Color(0.30f, 0.29f, 0.33f),
                        equatorAmbient = new Color(0.23f, 0.22f, 0.25f),
                        groundAmbient = new Color(0.11f, 0.10f, 0.12f),
                        fogColor = new Color(0.08f, 0.07f, 0.10f),
                        fogStart = 38f,
                        fogEnd = 115f,
                        cameraBgColor = new Color(0.05f, 0.04f, 0.07f),
                        sunColor = new Color(0.96f, 0.94f, 0.94f),
                        sunIntensity = 1.25f,
                        sunEuler = new Vector3(46f, -36f, 0f),
                        torchLightColor = warmTorchLight,
                        torchCoreColor = warmTorchCore,
                        mistColor = new Color(0.38f, 0.32f, 0.42f, 0.18f),
                        particleColor = new Color(0.95f, 0.68f, 0.36f, 0.58f),
                        particleRiseSpeed = 0.42f,
                        particleSize = 0.09f,
                        wallStoneTint = new Color(0.82f, 0.80f, 0.82f),
                        floorStoneTint = new Color(0.72f, 0.70f, 0.73f),
                        preferMossyStone = false
                    };
            }
        }
    }
}
