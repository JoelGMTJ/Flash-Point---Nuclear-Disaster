using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Crea los efectos de humo radiactivo del tablero con el sistema de partículas de Unity
// (sin assets externos):
//  - RadioactiveSmokeLow: nivel bajo. Humo gris verdoso que cubre una casilla.
//  - RadioactiveSmokeHigh: nivel alto. El mismo humo más denso y más verde, con chispas
//    brillantes, luz verde que pulsa y brillo en el piso.
// Las texturas (bocanada de humo y brillo redondo) se generan con ruido.
// Menú: Tools > Flash Point > Generar humo radiactivo
public static class RadioactiveSmokeBuilder
{
    private const string Folder = "Assets/Environment/Effects/RadioactiveSmoke";
    private const string PrefabFolder = "Assets/Prefabs/Efects";

    // Medidas de una casilla del tablero
    private const float TileSize = 2.5f;

    // Parte de la casilla (ancho y largo) donde nacen las bocanadas de humo
    private const float ContainArea = 0.4f;

    [MenuItem("Tools/Flash Point/Generar humo radiactivo")]
    public static void Build()
    {
        EnsureFolder(Folder);
        EnsureFolder(PrefabFolder);

        Texture2D puff = SaveTexture(MakePuffTexture(256, 3), Folder + "/SmokePuff.png");
        Texture2D glow = SaveTexture(MakeGlowTexture(128), Folder + "/Glow.png");

        Material smokeMat = MakeParticleMaterial(Folder + "/RadioactiveSmoke.mat", puff, false);
        Material sparkMat = MakeParticleMaterial(Folder + "/RadioactiveSpark.mat", glow, true);
        Material groundMat = MakeParticleMaterial(Folder + "/RadioactiveGround.mat", glow, true);

        BuildPrefab(PrefabFolder + "/RadioactiveSmokeLow.prefab", false, smokeMat, sparkMat, groundMat);
        BuildPrefab(PrefabFolder + "/RadioactiveSmokeHigh.prefab", true, smokeMat, sparkMat, groundMat);
        AssetDatabase.SaveAssets();
        Debug.Log("Humo radiactivo generado en " + PrefabFolder);
    }

    private static void BuildPrefab(string path, bool high, Material smokeMat, Material sparkMat, Material groundMat)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));

        // --- Humo principal
        var smoke = new GameObject("Smoke");
        smoke.transform.SetParent(root.transform, false);
        var ps = smoke.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(high ? 5f : 4f, high ? 7f : 6f);
        main.startSpeed = 0f; // Sin velocidad inicial: la caja dispara hacia los lados y el humo se salía de la casilla
        main.startSize = new ParticleSystem.MinMaxCurve(high ? 1.0f : 0.9f, high ? 1.5f : 1.3f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = high
            ? new ParticleSystem.MinMaxGradient(new Color(0.30f, 0.80f, 0.22f, 0.85f), new Color(0.50f, 0.95f, 0.30f, 0.95f))
            : new ParticleSystem.MinMaxGradient(new Color(0.70f, 0.76f, 0.66f, 0.70f), new Color(0.82f, 0.88f, 0.74f, 0.80f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = high ? 320 : 220;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var emission = ps.emission;
        emission.rateOverTime = high ? 44f : 30f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        // Zona de salida pequeña, para que con el tamaño de las bocanadas el humo no pase de la casilla
        shape.scale = new Vector3(TileSize * ContainArea, high ? 0.8f : 0.3f, TileSize * ContainArea);
        shape.position = new Vector3(0f, 0.3f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(high ? 0.15f : 0.08f, high ? 0.28f : 0.15f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.5f;
        noise.scrollSpeed = 0.15f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.0f));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var rend = smoke.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = smokeMat;
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sortMode = ParticleSystemSortMode.Distance;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;

        // --- Brillo en el piso: marca claramente la casilla
        var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ground.name = "GroundGlow";
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ground.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ground.transform.localScale = Vector3.one * TileSize * 0.95f;
        var groundRend = ground.GetComponent<MeshRenderer>();
        groundRend.shadowCastingMode = ShadowCastingMode.Off;
        groundRend.receiveShadows = false;
        Material groundInstance = new Material(groundMat);
        groundInstance.SetColor("_BaseColor", high ? new Color(0.25f, 1f, 0.2f, 0.85f) : new Color(0.65f, 0.80f, 0.55f, 0.55f));
        string groundPath = Folder + "/" + root.name + "_Ground.mat";
        AssetDatabase.DeleteAsset(groundPath);
        AssetDatabase.CreateAsset(groundInstance, groundPath);
        groundRend.sharedMaterial = groundInstance;

        if (high)
        {
            // --- Chispas verdes brillantes
            var sparks = new GameObject("Sparks");
            sparks.transform.SetParent(root.transform, false);
            var sp = sparks.AddComponent<ParticleSystem>();
            sp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sp.main;
            sm.loop = true;
            sm.prewarm = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            sm.startSpeed = 0f;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 1f, 0.3f, 1f), new Color(0.8f, 1f, 0.4f, 1f));
            sm.maxParticles = 80;
            sm.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var se = sp.emission;
            se.rateOverTime = 14f;
            var ss = sp.shape;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = new Vector3(TileSize * 0.6f, 0.5f, TileSize * 0.6f);
            ss.position = new Vector3(0f, 0.5f, 0f);
            var sv = sp.velocityOverLifetime;
            sv.enabled = true;
            sv.space = ParticleSystemSimulationSpace.Local;
            sv.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            sv.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            sv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var sn = sp.noise;
            sn.enabled = true;
            sn.strength = 0.15f;
            sn.frequency = 1f;
            var sc = sp.colorOverLifetime;
            sc.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            sc.color = sg;
            var sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = sparkMat;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            sr.receiveShadows = false;

            // --- Luz verde que pulsa
            var lightGO = new GameObject("GreenLight");
            lightGO.transform.SetParent(root.transform, false);
            lightGO.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.35f, 1f, 0.25f);
            light.range = TileSize * 1.1f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;

            var glow = root.AddComponent<RadioactiveGlow>();
            var so = new SerializedObject(glow);
            so.FindProperty("glowLight").objectReferenceValue = light;
            so.FindProperty("groundGlow").objectReferenceValue = groundRend;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private static Material MakeParticleMaterial(string path, Texture2D tex, bool additive)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", additive ? (int)BlendMode.One : (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Bocanada de humo: círculo suave deformado con ruido
    private static Texture2D MakePuffTexture(int size, int seed)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float ox = seed * 17.3f, oy = seed * 9.1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float n = 0f, amp = 0.5f, freq = 3f;
                for (int o = 0; o < 4; o++)
                {
                    n += amp * Mathf.PerlinNoise(ox + u * freq, oy + v * freq);
                    amp *= 0.5f;
                    freq *= 2f;
                }
                float edge = 1f - Mathf.SmoothStep(0.25f, 1f, r + (n - 0.45f) * 0.6f);
                float a = Mathf.Clamp01(edge * (0.55f + n));
                float shade = 0.8f + 0.2f * n;
                tex.SetPixel(x, y, new Color(shade, shade, shade, a * a));
            }
        }
        tex.Apply();
        return tex;
    }

    // Brillo redondo suave (para chispas y para el piso)
    private static Texture2D MakeGlowTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                float a = Mathf.Pow(1f - r, 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D SaveTexture(Texture2D tex, string path)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
