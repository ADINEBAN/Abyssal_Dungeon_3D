using UnityEngine;

namespace AbyssalDungeon.VFX
{
    public static class ProceduralVFXFactory
    {
        public static GameObject CreateVFXPrefab(VFXType type)
        {
            if (EnvironmentVfxFactory.IsEnvironmentVfx(type))
                return EnvironmentVfxFactory.CreateEnvironmentVfx(type);
            if (WeaponVfxFactory.IsWeaponVfx(type))
                return WeaponVfxFactory.CreateWeaponVfx(type);
            if (type == VFXType.DodgeTrail)
                return CreateDodgeSmokeVFX();

            GameObject go = new GameObject($"VFX_{type}");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            
            main.playOnAwake = false;
            
            switch (type)
            {
                case VFXType.Fire:
                    CreateFireVFX(ps);
                    break;
                case VFXType.Magic:
                    CreateMagicVFX(ps);
                    break;
                case VFXType.Hit:
                    CreateHitVFX(ps);
                    break;
                case VFXType.CriticalHit:
                    CreateCriticalHitVFX(ps);
                    break;
                case VFXType.Heal:
                    CreateHealVFX(ps);
                    break;
                case VFXType.Shield:
                    CreateShieldVFX(ps);
                    break;
                case VFXType.Poison:
                    CreatePoisonVFX(ps);
                    break;
                case VFXType.Death:
                    CreateDeathVFX(ps);
                    break;
                case VFXType.Portal:
                    CreatePortalVFX(ps);
                    break;
                case VFXType.LevelUp:
                    CreateLevelUpVFX(ps);
                    break;
                case VFXType.DungeonFog:
                    CreateFogVFX(ps);
                    break;
                default:
                    CreateDefaultVFX(ps);
                    break;
            }
            
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader urpParticle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpParticle == null) urpParticle = Shader.Find("Particles/Standard Unlit");
            var mat = new Material(urpParticle);
            mat.enableInstancing = true;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent (never opaque square!)
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            // Load matching rich VFX texture for the effect
            Texture2D tex = null;
            if (type == VFXType.Hit || type == VFXType.CriticalHit)
            {
                tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_EmberSpark");
                if (tex == null) tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_StarFlare");
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.4f;
                renderer.velocityScale = 0.16f;
            }
            else if (type == VFXType.Fire || type == VFXType.Burn)
            {
                tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_FlameWisp");
            }
            else if (type == VFXType.Magic)
            {
                tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_EmberSpark")
                   ?? Resources.Load<Texture2D>("VFX/Textures/T_Vfx_StarFlare");
            }
            else
            {
                tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_GothicSmoke")
                   ?? Resources.Load<Texture2D>("VFX/Textures/T_Vfx_EmberSpark");
            }

            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            renderer.sharedMaterial = mat;

            go.AddComponent<AbyssGame.ScalableVfxResponder>();

            return go;
        }

        private static void CreateFireVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new Color(1f, 0.4f, 0f, 1f); // Orange/red
            main.startSpeed = 5f;
            main.startLifetime = 1f;
            main.startSize = 0.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.5f;

            var emission = ps.emission;
            emission.rateOverTime = 50f;
            
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve curve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void CreateMagicVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new Color(0.5f, 0f, 1f, 1f); // Purple/blue
            main.startSpeed = 3f;
            main.startLifetime = 0.5f;
            
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 30) });
        }

        private static void CreateHitVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 0.95f, 1f), new Color(1f, 0.65f, 0.2f, 1f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 15f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 45f;
            shape.radius = 0.05f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 22) });

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        }

        private static void CreateCriticalHitVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 0.6f, 1f), new Color(1f, 0.25f, 0.05f, 1f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 24f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 40) });

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        }

        private static void CreateHealVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = Color.green;
            main.startSpeed = 2f;
            main.startLifetime = 2f;
            main.gravityModifier = -0.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.5f;

            var emission = ps.emission;
            emission.rateOverTime = 20f;
        }

        private static void CreateShieldVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = Color.cyan;
            main.startSpeed = 0f;
            main.startLifetime = 1f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 2f;

            var emission = ps.emission;
            emission.rateOverTime = 100f;
        }

        private static void CreatePoisonVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new Color(0f, 0.5f, 0f, 1f);
            main.startSpeed = 1f;
            main.startLifetime = 1.5f;
            main.startSize = 0.2f;
            main.gravityModifier = -0.2f;

            var emission = ps.emission;
            emission.rateOverTime = 15f;
        }

        private static void CreateDeathVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = Color.black;
            main.startSpeed = 5f;
            main.startLifetime = 1f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 50) });
        }

        private static void CreatePortalVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new Color(0.3f, 0f, 0.8f, 1f);
            main.startSpeed = 0f;
            main.startLifetime = 2f;
            
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalZ = new ParticleSystem.MinMaxCurve(5f);

            var emission = ps.emission;
            emission.rateOverTime = 100f;
        }

        private static void CreateLevelUpVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = Color.yellow;
            main.startSpeed = 10f;
            main.startLifetime = 1.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 1f;
            
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 100) });
        }

        private static void CreateFogVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = new Color(1f, 1f, 1f, 0.2f);
            main.startSpeed = 0.5f;
            main.startLifetime = 5f;
            main.startSize = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 1f, 20f);

            var emission = ps.emission;
            emission.rateOverTime = 10f;
        }
        
        private static GameObject CreateDodgeSmokeVFX()
        {
            var root = new GameObject("VFX_DodgeTrail");
            root.SetActive(false); // Prevent ParticleSystem auto-play during template construction

            // Layer 1: Dense billowing dark Gothic charcoal smoke (TwoColors so tintOverride never washes it into a neon square)
            {
                var go = new GameObject("DodgeSmokeBillow");
                go.transform.SetParent(root.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.72f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 16;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.70f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.62f, 1.10f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.18f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.56f, 0.54f, 0.60f, 0.82f),
                    new Color(0.32f, 0.30f, 0.36f, 0.76f));

                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.42f, 1.05f, 0.42f);

                // Strictly keep x, y, z in identical TwoConstants mode (required by Unity native ParticleSystem!)
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
                vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
                vel.z = new ParticleSystem.MinMaxCurve(-1.10f, -0.30f);

                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.25f, 1.25f);

                var noise = ps.noise;
                noise.enabled = true;
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.strength = 0.35f;
                noise.frequency = 1.4f;
                noise.scrollSpeed = 0.6f;

                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0.00f, 0.52f),
                    new Keyframe(0.32f, 1.22f),
                    new Keyframe(1.00f, 1.78f)));

                var col = ps.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.88f, 0.86f, 0.92f), 0f),
                        new GradientColorKey(new Color(0.58f, 0.56f, 0.62f), 0.45f),
                        new GradientColorKey(new Color(0.28f, 0.26f, 0.32f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.88f, 0.14f),
                        new GradientAlphaKey(0.52f, 0.58f),
                        new GradientAlphaKey(0f, 1f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(grad);

                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sharedMaterial = EnvironmentVfxFactory.GetParticleMat(
                    "M_Vfx_DodgeSmokeDark",
                    "T_Vfx_GothicSmoke",
                    new Color(0.76f, 0.74f, 0.80f, 0.86f),
                    new Color(0.12f, 0.11f, 0.16f, 0.92f),
                    1.08f,
                    new Vector2(0.05f, 0.14f),
                    distortion: 0.08f,
                    edgeSoftness: 0.58f,
                    radialFade: 1.0f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Layer 2: Soft class-tinted ethereal mist wisps woven through the dark smoke
            {
                var go = new GameObject("DodgeSmokeClassMist");
                go.transform.SetParent(root.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.55f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 10;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.10f;
                main.startColor = new Color(0.62f, 0.60f, 0.68f, 0.36f); // Single Color -> gently accepts class tintOverride

                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.36f, 0.90f, 0.36f);

                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);

                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.58f),
                    new Keyframe(0.4f, 1.15f),
                    new Keyframe(1f, 1.55f)));

                var col = ps.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.65f, 0.72f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.46f, 0.18f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(grad);

                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sharedMaterial = EnvironmentVfxFactory.GetParticleMat(
                    "M_Vfx_DodgeSmokeTint",
                    "T_Vfx_GroundFogWisp",
                    new Color(0.88f, 0.88f, 0.94f, 0.55f),
                    new Color(0.18f, 0.16f, 0.22f, 0.68f),
                    1.05f,
                    new Vector2(-0.08f, 0.10f),
                    distortion: 0.07f,
                    edgeSoftness: 0.60f,
                    radialFade: 1.0f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Layer 3: Fine drifting ash motes swirling out of the smoke cloud
            {
                var go = new GameObject("DodgeSmokeAshMotes");
                go.transform.SetParent(root.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.55f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 10;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                main.gravityModifier = -0.25f;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.95f, 0.90f, 0.78f, 0.85f),
                    new Color(0.68f, 0.64f, 0.72f, 0.75f));

                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.35f;

                var noise = ps.noise;
                noise.enabled = true;
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.strength = 0.50f;
                noise.frequency = 2.2f;

                var col = ps.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.65f, 0.6f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(grad);

                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sharedMaterial = EnvironmentVfxFactory.GetAdditiveMat(
                    "M_Vfx_DodgeSmokeAsh",
                    "T_Vfx_EmberSpark",
                    new Color(1.65f, 1.55f, 1.38f, 1f),
                    new Color(0.72f, 0.66f, 0.58f, 1f),
                    1.0f,
                    Vector2.zero,
                    radialFade: 1.0f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            root.AddComponent<AbyssGame.ScalableVfxResponder>();
            return root;
        }

        private static void CreateDefaultVFX(ParticleSystem ps)
        {
            var main = ps.main;
            main.startColor = Color.white;
            var emission = ps.emission;
            emission.rateOverTime = 10f;
        }
    }
}
