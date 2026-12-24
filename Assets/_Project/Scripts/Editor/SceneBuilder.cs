using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using XmasNostr.Editor.Drunkard;
using XmasNostr.Editor.Karateka;
using XmasNostr.View;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using Object = UnityEngine.Object;

namespace XmasNostr.Editor;

/// <summary>シーンと素材を一式生成する。生成後は普通のシーンなので、エディタで自由に手直しできる。</summary>
public static class SceneBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
    static readonly Vector3 TimelineOrigin = new(-1.9f, 1.72f, 0);

    static Material snow, wood, bark, leaf, gold, warmLight, paper, coal, carrot, red, white, glass, flake;
    static readonly Color[] BulbColors = [new(1, 0.16f, 0.1f), new(1, 0.72f, 0.18f), new(0.2f, 1, 0.35f), new(0.25f, 0.5f, 1), new(1, 0.35f, 0.75f)];

    [MenuItem("Tools/クリスマスNostr/シーンを再生成")]
    public static void BuildMenu()
    {
        if (EditorUtility.DisplayDialog("シーンを再生成", "Main.unity を作り直します。手で加えた変更は失われます。", "再生成", "やめる")) Build();
    }

    public static void Build()
    {
        ProjectSetup.Apply();
        CreateMaterials();
        var karatekaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KaratekaBuilder.PrefabPath);
        if (karatekaPrefab == null) karatekaPrefab = KaratekaBuilder.Build();
        var drunkardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DrunkardBuilder.PrefabPath);
        if (drunkardPrefab == null) drunkardPrefab = DrunkardBuilder.Build();
        var cardPrefab = BuildCardPrefab();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        new GameObject("Fonts").AddComponent<Fonts>();
        var cam = BuildCamera();
        BuildLighting();
        BuildLandscape();
        BuildTimeline(cardPrefab);
        BuildSnowman();
        BuildKarateka(karatekaPrefab, cam);
        BuildDrunkard(drunkardPrefab, cam);
        BuildSnowfall(cam.transform);
        BuildThrower(cam);
        BuildHud();
        new GameObject("Sfx", typeof(AudioSource)).AddComponent<Sfx>().GetComponent<AudioSource>().playOnAwake = false;
        new GameObject("CaptureDriver").AddComponent<CaptureDriver>();
        new GameObject("LifetimeScope").AddComponent<XmasLifetimeScope>();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = [new(ScenePath, true)];
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneBuilder] done");
    }

    // ---- 素材 ----

    static void CreateMaterials()
    {
        var snowNormal = AssetUtil.NormalFromHeight("Snow_N.png", 512, 14, (u, v) =>
            AssetUtil.Tile(u, v, 6, 1) * 0.6f + AssetUtil.Tile(u, v, 24, 2) * 0.2f + AssetUtil.Tile(u, v, 90, 3) * 0.1f);
        var woodMap = AssetUtil.SaveTexture("Wood.png", 256, 256, (u, v) =>
        {
            var g = Mathf.Sin((AssetUtil.Tile(u, v * 0.2f, 9, 4) * 9 + u * 4) * Mathf.PI) * 0.5f + 0.5f;
            return Color.Lerp(new Color(0.34f, 0.20f, 0.11f), new Color(0.50f, 0.32f, 0.18f), g * 0.7f + AssetUtil.Tile(u, v, 50, 8) * 0.3f);
        });
        var paperMap = AssetUtil.SaveTexture("Paper.png", 256, 256, (u, v) =>
            Color.white * (0.955f + AssetUtil.Tile(u, v, 40, 3) * 0.045f) + new Color(0, 0, 0, 1));
        snow = AssetUtil.Lit("Snow", new Color(0.90f, 0.94f, 1f), 0.32f, bump: snowNormal, bumpScale: 0.7f);
        wood = AssetUtil.Lit("Wood", Color.white, 0.2f, map: woodMap);
        bark = AssetUtil.Lit("Bark", new Color(0.23f, 0.14f, 0.09f), 0.05f);
        leaf = AssetUtil.Lit("Leaf", new Color(0.045f, 0.21f, 0.115f), 0.12f, bump: snowNormal, bumpScale: 1.6f, tiling: new Vector2(3, 3));
        gold = AssetUtil.Lit("Gold", new Color(1f, 0.74f, 0.27f), 0.8f, 0.9f, emission: new Color(1.4f, 0.75f, 0.15f));
        warmLight = AssetUtil.Lit("WarmLight", new Color(1, 0.8f, 0.45f), 0.3f, emission: new Color(3.4f, 1.9f, 0.7f));
        paper = AssetUtil.Lit("Paper", new Color(1f, 0.965f, 0.88f), 0.08f, map: paperMap, emission: new Color(0.36f, 0.335f, 0.29f));
        coal = AssetUtil.Lit("Coal", new Color(0.03f, 0.03f, 0.035f), 0.45f);
        carrot = AssetUtil.Lit("Carrot", new Color(1f, 0.40f, 0.07f), 0.3f, emission: new Color(0.12f, 0.03f, 0));
        red = AssetUtil.Lit("RedCloth", new Color(0.72f, 0.05f, 0.06f), 0.1f, bump: snowNormal, bumpScale: 0.5f);
        white = AssetUtil.Lit("Fluff", new Color(0.97f, 0.97f, 0.97f), 0.05f, bump: snowNormal, bumpScale: 1.5f);
        glass = AssetUtil.Lit("Ornament", Color.white, 0.92f, 0.35f);
        flake = AssetUtil.Lit("SnowCrystal", new Color(0.93f, 0.97f, 1f), 0.6f, emission: new Color(0.30f, 0.36f, 0.46f));
    }

    static Material Particle(string name, Texture2D map, Color color, bool additive = false)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", map);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", additive ? 2 : 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return AssetUtil.Save(m, name + ".mat");
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3? scale = null, Quaternion? rotation = null, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation ?? Quaternion.identity;
        go.transform.localScale = scale ?? Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    static Mesh SaveMesh(string name, Mesh mesh) => AssetUtil.Save(mesh, name + ".asset");
    static Mesh sphere, lump;

    // ---- カメラと光 ----

    static Camera BuildCamera()
    {
        var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CameraRig)) { tag = "MainCamera" };
        go.transform.position = new Vector3(0, 3.75f, -11.2f);
        var cam = go.GetComponent<Camera>();
        cam.fieldOfView = 41;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 160;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        go.transform.LookAt(new Vector3(0, 3.55f, 0));

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var path = AssetUtil.Root + "/PostProcess.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        var bloom = Add<Bloom>();
        bloom.threshold.Override(1.05f); bloom.intensity.Override(0.75f); bloom.scatter.Override(0.62f);
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var vignette = Add<Vignette>();
        vignette.intensity.Override(0.27f); vignette.smoothness.Override(0.5f);
        var grade = Add<ColorAdjustments>();
        grade.postExposure.Override(0.12f); grade.contrast.Override(8); grade.saturation.Override(9);
        var volume = new GameObject("PostProcess").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
        return cam;
    }

    static void BuildLighting()
    {
        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.66f, 0.77f, 1f);
        moon.intensity = 1.15f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.75f;
        moon.transform.rotation = Quaternion.Euler(42, 28, 0);
        void Lamp(string name, Vector3 position, Color color, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.transform.position = position;
        }
        Lamp("LanternLight", new Vector3(-5.2f, 2.3f, -2.6f), new Color(1, 0.64f, 0.3f), 13, 9);
        Lamp("SnowmanLight", new Vector3(3.0f, 2.8f, -3.2f), new Color(1, 0.78f, 0.52f), 11, 8);
        Lamp("TreeLight", new Vector3(5.0f, 3.2f, 3.4f), new Color(1, 0.66f, 0.32f), 22, 9);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.27f, 0.36f, 0.58f);
        RenderSettings.ambientEquatorColor = new Color(0.25f, 0.29f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.27f, 0.29f, 0.36f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.105f, 0.15f, 0.27f);
        RenderSettings.fogStartDistance = 16;
        RenderSettings.fogEndDistance = 78;

        // 星空（正距円筒）
        var random = new System.Random(24);
        const int w = 2048, h = 1024;
        var sky = new Texture2D(w, h, TextureFormat.RGB24, false);
        var px = new Color[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var e = (y / (float)h - 0.5f) * 2;
                var c = Color.Lerp(new Color(0.105f, 0.15f, 0.27f), new Color(0.012f, 0.022f, 0.075f), Mathf.Pow(Mathf.Clamp01(e * 1.6f), 0.6f));
                px[y * w + x] = c + new Color(0.03f, 0.05f, 0.09f) * Mathf.Clamp01(AssetUtil.Tile(x / (float)w, y / (float)h, 7, 6) - 0.45f) * Mathf.Clamp01(e * 4);
            }
        for (var i = 0; i < 2600; i++)
        {
            int x = random.Next(1, w - 1), y = random.Next(h / 2 + 14, h - 1);
            var b = Mathf.Pow((float)random.NextDouble(), 3.5f) * 0.95f + 0.1f;
            px[y * w + x] += new Color(b, b, b * 1.1f);
            if (b > 0.7f) foreach (var o in (ReadOnlySpan<int>)[-1, 1, -w, w]) px[y * w + x + o] += new Color(b, b, b) * 0.3f;
        }
        sky.SetPixels(px);
        var skybox = new Material(Shader.Find("Skybox/Panoramic"));
        skybox.SetTexture("_MainTex", AssetUtil.SaveTexture("Sky.png", sky));
        skybox.SetFloat("_Exposure", 1);
        RenderSettings.skybox = AssetUtil.Save(skybox, "Sky.mat");
        DynamicGI.UpdateEnvironment();
    }

    // ---- 風景 ----

    static float GroundHeight(float x, float z)
    {
        var d = Mathf.Max(0, Mathf.Sqrt(x * x * 0.55f + z * z) - 8);
        return (Mathf.PerlinNoise(x * 0.12f + 30, z * 0.12f + 7) - 0.3f) * Mathf.Min(d * 0.35f, 5.5f) + (Mathf.PerlinNoise(x * 0.6f, z * 0.6f + 50) - 0.5f) * 0.05f;
    }

    static void BuildLandscape()
    {
        var root = new GameObject("Landscape").transform;
        const int n = 160;
        var v = new Vector3[(n + 1) * (n + 1)];
        var uv = new Vector2[v.Length];
        List<int> tri = [];
        for (var i = 0; i <= n; i++)
            for (var j = 0; j <= n; j++)
            {
                float Warp(float t) => Mathf.Sign(t) * Mathf.Pow(Mathf.Abs(t), 1.7f) * 70;
                float x = Warp(j / (float)n * 2 - 1), z = Warp(i / (float)n * 2 - 1);
                var k = i * (n + 1) + j;
                v[k] = new Vector3(x, GroundHeight(x, z), z);
                uv[k] = new Vector2(x, z) * 0.22f;
                if (i < n && j < n) tri.AddQuad(k, k + n + 1, k + n + 2, k + 1);
            }
        var ground = new Mesh { indexFormat = IndexFormat.UInt32, vertices = v, uv = uv, triangles = [.. tri] };
        ground.RecalculateNormals();
        ground.RecalculateTangents();
        var g = Part("Ground", root, SaveMesh("Ground", ground), snow, Vector3.zero);
        g.AddComponent<MeshCollider>();

        sphere = SaveMesh("Sphere", MeshFactory.LumpySphere(24, 0, 1, 0));
        lump = SaveMesh("SnowLump", MeshFactory.LumpySphere(32, 0.22f, 3, 4));

        // もみの木: 枝の段 + 段ごとの雪
        Mesh Branches(bool snowy)
        {
            List<CombineInstance> parts = [];
            for (var i = 0; i < 6; i++)
            {
                float r = Mathf.Lerp(1.15f, 0.28f, i / 5f), y = 0.55f + i * 0.52f, height = Mathf.Lerp(1.05f, 0.75f, i / 5f);
                Vector2[] profile = snowy
                    ? [new(r * 0.90f, y + 0.045f), new(r * 0.93f, y + 0.10f), new(r * 0.55f, y + height * 0.46f), new(r * 0.26f, y + height * 0.74f)]
                    : [new(0.05f, y + 0.12f), new(r, y), new(r * 0.97f, y + 0.05f), new(r * 0.5f, y + height * 0.48f), new(0.01f, y + height)];
                parts.Add(new CombineInstance { mesh = MeshFactory.Lathe(profile, 28, 0.12f), transform = Matrix4x4.Rotate(Quaternion.Euler(0, i * 41, 0)) });
            }
            var mesh = new Mesh();
            mesh.CombineMeshes(parts.ToArray());
            return mesh;
        }
        var branches = SaveMesh("TreeBranches", Branches(false));
        var treeSnow = SaveMesh("TreeSnow", Branches(true));
        var trunk = SaveMesh("TreeTrunk", MeshFactory.Lathe([new(0.16f, -0.3f), new(0.13f, 0.8f)], 12));
        Transform Tree(Vector3 at, float scale, float yaw)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(root, false);
            t.localPosition = at;
            t.localScale = Vector3.one * scale;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            Part("Branches", t, branches, leaf, Vector3.zero);
            Part("Snow", t, treeSnow, snow, Vector3.zero);
            Part("Trunk", t, trunk, bark, Vector3.zero);
            return t;
        }
        var random = new System.Random(12);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (var i = 0; i < 95; i++)
        {
            var a = R(-62, 62) * Mathf.Deg2Rad;
            var d = R(17, 60);
            var at = new Vector3(Mathf.Sin(a) * d, 0, Mathf.Cos(a) * d - 3);
            at.y = GroundHeight(at.x, at.z) - 0.1f;
            Tree(at, R(1.5f, 3.4f), R(0, 360));
        }

        // 主役のクリスマスツリー
        var big = Tree(new Vector3(5.6f, 0, 5.6f), 2.05f, 20);
        big.name = "ChristmasTree";
        var bulbs = Bulbs();
        for (var i = 0; i < 130; i++)
        {
            var f = i / 130f;
            var y = 0.62f + f * 2.75f;
            var layer = Mathf.Clamp((y - 0.55f) / 0.52f, 0, 5.99f);
            var r = Mathf.Lerp(1.15f, 0.28f, Mathf.Floor(layer) / 5f) * Mathf.Lerp(1.0f, 0.60f, layer - Mathf.Floor(layer));
            var a = f * Mathf.PI * 2 * 9;
            Part("Bulb", big, sphere, bulbs[i % bulbs.Length], new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Vector3.one * 0.055f, shadows: false);
        }
        for (var i = 0; i < 26; i++)
        {
            var layer = i % 5;
            var r = Mathf.Lerp(1.15f, 0.28f, layer / 5f) * 0.99f;
            var a = i * 2.4f;
            Part("Bauble", big, sphere, i % 3 == 0 ? gold : red, new Vector3(Mathf.Cos(a) * r, 0.51f + layer * 0.52f, Mathf.Sin(a) * r), Vector3.one * 0.14f);
        }
        Part("Star", big, SaveMesh("Star", Star()), gold, new Vector3(0, 4.12f, 0), Vector3.one * 0.62f, Quaternion.Euler(0, -20, 0), false);

        // 丸太小屋
        var box = SaveMesh("CabinBox", MeshFactory.Board(3.4f, 1.9f, 2.6f, 0.05f));
        var roof = SaveMesh("CabinRoof", MeshFactory.Board(4.0f, 2.1f, 0.24f, 0.1f));
        var window = SaveMesh("CabinWindow", MeshFactory.Board(0.62f, 0.72f, 0.06f, 0.04f));
        foreach (var (at, yaw, s) in (ReadOnlySpan<(Vector3, float, float)>)[(new(-10.5f, 0, 12), -22, 1.25f), (new(13.5f, 0, 17), 26, 1.35f), (new(-1.5f, 0, 24), 5, 1.4f)])
        {
            var c = new GameObject("Cabin").transform;
            c.SetParent(root, false);
            c.localPosition = new Vector3(at.x, GroundHeight(at.x, at.z) - 0.1f, at.z);
            c.localRotation = Quaternion.Euler(0, yaw, 0);
            c.localScale = Vector3.one * s;
            Part("Wall", c, box, wood, new Vector3(0, 0.95f, 0));
            Part("RoofFront", c, roof, snow, new Vector3(0, 2.45f, -0.75f), rotation: Quaternion.Euler(52, 0, 0));
            Part("RoofBack", c, roof, snow, new Vector3(0, 2.45f, 0.75f), rotation: Quaternion.Euler(-52, 0, 0));
            Part("Window", c, window, warmLight, new Vector3(-0.85f, 1.05f, -1.31f), shadows: false);
            Part("Window", c, window, warmLight, new Vector3(0.85f, 1.05f, -1.31f), shadows: false);
        }

        // 手前の吹きだまりと贈り物
        foreach (var (at, s) in (ReadOnlySpan<(Vector3, float)>)[(new(-7.4f, -0.25f, -2.6f), 2.6f), (new(7.8f, -0.3f, -1.8f), 2.8f), (new(-6.6f, -0.2f, 3.6f), 2.2f)])
            Part("Drift", root, lump, snow, at, new Vector3(s * 1.5f, s * 0.55f, s));
        var gift = SaveMesh("Gift", MeshFactory.Board(0.6f, 0.5f, 0.6f, 0.03f));
        var ribbon = SaveMesh("GiftRibbon", MeshFactory.Board(0.13f, 0.52f, 0.62f, 0.01f));
        Material[] giftColors = [red, leaf, paper, gold];
        for (var i = 0; i < 7; i++)
        {
            var at = new Vector3(3.6f + i * 0.62f, 0.22f, 3.4f + (i % 3) * 0.35f);
            var q = Quaternion.Euler(0, i * 37, 0);
            var s = Vector3.one * (0.8f + i % 3 * 0.25f);
            Part("Gift", root, gift, giftColors[i % 4], at, s, q);
            Part("Ribbon", root, ribbon, giftColors[(i + 3) % 4], at, s, q);
        }
    }

    static Material[] Bulbs()
    {
        var m = new Material[BulbColors.Length];
        for (var i = 0; i < m.Length; i++)
            m[i] = AssetUtil.Lit("Bulb" + i, BulbColors[i], 0.6f, emission: BulbColors[i] * 3.2f);
        return m;
    }

    static Mesh Star()
    {
        List<Vector3> v = [];
        List<int> t = [];
        for (var i = 0; i < 10; i++)
        {
            Vector3 P(int k) { var r = k % 2 == 0 ? 0.5f : 0.21f; var a = (90 + k * 36) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0); }
            foreach (var z in (ReadOnlySpan<float>)[-0.13f, 0.13f])
            {
                var n = v.Count;
                v.AddRange([new(0, 0, z), z < 0 ? P(i + 1) : P(i), z < 0 ? P(i) : P(i + 1)]);
                t.AddTriangle(n, n + 1, n + 2);
            }
        }
        var mesh = new Mesh { vertices = [.. v], triangles = [.. t], uv = new Vector2[v.Count] };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- タイムライン ----

    static TextMeshPro Text3D(string name, Transform parent, float size, Color color, TextAlignmentOptions align, Vector2 pivot, Vector2 box)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.richText = false; // 投稿本文のタグを解釈させない
        t.rectTransform.pivot = pivot;
        t.rectTransform.sizeDelta = box;
        t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    static void StyleBody(TextMeshPro t)
    {
        t.fontSize = 2.15f;
        t.lineSpacing = 4;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
    }

    static PostCard BuildCardPrefab()
    {
        var root = new GameObject("PostCard");
        var card = root.AddComponent<PostCard>();
        card.box = root.AddComponent<BoxCollider>();
        card.box.isTrigger = true; // 並んでいる間はクリックだけを受け、飛んできた看板を引っかけない
        card.rigid = root.AddComponent<Rigidbody>();
        card.rigid.isKinematic = true;
        card.rigid.mass = 2;
        card.board = Part("Board", root.transform, null, paper, Vector3.zero).GetComponent<MeshFilter>();
        card.snow = Part("Snow", root.transform, null, snow, Vector3.zero).GetComponent<MeshFilter>();
        card.ornamentRoot = new GameObject("Ornament").transform;
        card.ornamentRoot.SetParent(root.transform, false);
        var ball = SaveMesh("OrnamentBall", MeshFactory.LumpySphere(24, 0, 1, 0));
        card.ornament = Part("Ball", card.ornamentRoot, ball, glass, Vector3.zero, Vector3.one * 0.5f).GetComponent<Renderer>();
        var cap = SaveMesh("OrnamentCap", MeshFactory.Lathe([new(0.07f, 0), new(0.07f, 0.07f), new(0.001f, 0.075f)], 12));
        Part("Cap", card.ornamentRoot, cap, gold, new Vector3(0, 0.235f, 0));

        // プロフィール画像がある人は、オーナメントの代わりに丸い額縁を掛ける
        var picture = AssetUtil.Lit("Avatar", Color.white, 0.12f, map: Texture2D.whiteTexture);
        card.avatar = Part("Avatar", card.ornamentRoot, SaveMesh("AvatarDisc", MeshFactory.AvatarDisc(0.29f, 48)), picture, new Vector3(0, -0.03f, -0.01f)).GetComponent<Renderer>();
        List<Vector3> circle = [];
        for (var i = 0; i <= 48; i++) circle.Add(new Vector3(Mathf.Cos(i * Mathf.PI / 24) * 0.295f, Mathf.Sin(i * Mathf.PI / 24) * 0.295f, 0));
        card.avatarRing = Part("AvatarRing", card.ornamentRoot, SaveMesh("AvatarRing", MeshFactory.Tube(circle, _ => 0.028f, 10)), glass, new Vector3(0, -0.03f, 0)).GetComponent<Renderer>();
        card.avatar.gameObject.SetActive(false);
        card.avatarRing.gameObject.SetActive(false);

        var ink = new Color(0.15f, 0.11f, 0.10f);
        card.author = Text3D("Author", root.transform, 1.6f, new Color(0.62f, 0.10f, 0.10f), TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(2.45f, 0.3f));
        card.relays = Text3D("Relays", root.transform, 1.25f, new Color(0.22f, 0.42f, 0.30f), TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1.9f, 0.3f));
        card.time = Text3D("Time", root.transform, 1.4f, new Color(0.40f, 0.34f, 0.31f), TextAlignmentOptions.TopRight, new Vector2(1, 1), new Vector2(1.5f, 0.3f));
        card.body = Text3D("Body", root.transform, 2.15f, ink, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(PostCard.TextWidth, 1));
        StyleBody(card.body);
        foreach (var t in (ReadOnlySpan<TextMeshPro>)[card.author, card.relays, card.time]) t.textWrappingMode = TextWrappingModes.NoWrap;
        card.author.overflowMode = TextOverflowModes.Ellipsis; // 長い名前がリレー名に重ならないように
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, AssetUtil.Root + "/PostCard.prefab");
        Object.DestroyImmediate(root);
        return prefab.GetComponent<PostCard>();
    }

    static void BuildTimeline(PostCard cardPrefab)
    {
        var root = new GameObject("Timeline").transform;
        root.position = TimelineOrigin;
        var view = root.gameObject.AddComponent<TimelineView>();
        view.cardPrefab = cardPrefab;
        view.measurer = Text3D("Measurer", root, 2.15f, Color.clear, TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(PostCard.TextWidth, 1));
        StyleBody(view.measurer);
        view.measurer.GetComponent<MeshRenderer>().enabled = false;
        var empty = Text3D("Empty", root, 3.2f, new Color(1, 0.95f, 0.85f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(6, 1));
        empty.text = "リレーから投稿を受け取っています…";
        empty.transform.localPosition = new Vector3(0, 2.6f, 0);
        view.emptyMessage = empty.gameObject;

        // 柱と梁
        var frame = new GameObject("Frame").transform;
        frame.SetParent(root, false);
        float half = PostCard.Width * 0.5f + 0.22f, top = view.regionHeight + 0.24f;
        var pole = SaveMesh("Pole", MeshFactory.Lathe([new(0.13f, -1.9f), new(0.11f, top + 0.1f), new(0.001f, top + 0.12f)], 14));
        foreach (var s in (ReadOnlySpan<int>)[-1, 1])
        {
            Part("Pole", frame, pole, wood, new Vector3(s * half, 0, 0.12f));
            Part("PoleSnow", frame, lump, snow, new Vector3(s * half, top + 0.13f, 0.12f), new Vector3(0.36f, 0.24f, 0.36f));
            Part("PoleFoot", frame, lump, snow, new Vector3(s * half, -1.72f, 0.12f), new Vector3(0.95f, 0.45f, 0.85f));
        }
        Part("Beam", frame, SaveMesh("Beam", MeshFactory.Board(half * 2 + 0.5f, 0.2f, 0.24f, 0.07f)), wood, new Vector3(0, top, 0.12f));
        Part("BeamSnow", frame, SaveMesh("BeamSnow", MeshFactory.SnowCap(half * 2 + 0.55f, 0.24f, 0.15f, 5)), snow, new Vector3(0, top + 0.09f, 0.12f));

        // 電飾
        var bulbs = Bulbs();
        List<Vector3> wire = [];
        const int spans = 6, per = 8;
        for (var i = 0; i <= spans * per; i++)
        {
            var f = i / (float)per;
            var sag = Mathf.Sin((f - Mathf.Floor(f)) * Mathf.PI) * 0.14f;
            wire.Add(new Vector3(Mathf.Lerp(-half, half, i / (float)(spans * per)), top - 0.05f - sag, -0.12f));
        }
        Part("Wire", frame, SaveMesh("Wire", MeshFactory.Tube(wire, _ => 0.012f, 6)), coal, Vector3.zero, shadows: false);
        for (var i = 1; i < wire.Count; i += 2) Part("Bulb", frame, sphere, bulbs[i / 2 % bulbs.Length], wire[i] + Vector3.down * 0.045f, Vector3.one * 0.095f, shadows: false);

        // 角灯
        var lantern = new GameObject("Lantern").transform;
        lantern.SetParent(root, false);
        lantern.localPosition = new Vector3(-half - 0.42f, 1.0f, -0.2f);
        Part("Glow", lantern, sphere, warmLight, Vector3.zero, new Vector3(0.2f, 0.28f, 0.2f), shadows: false);
        var lampTop = SaveMesh("LampTop", MeshFactory.Lathe([new(0.21f, 0.18f), new(0.2f, 0.21f), new(0.02f, 0.36f)], 6));
        Part("Top", lantern, lampTop, coal, Vector3.zero);
        Part("Bottom", lantern, SaveMesh("LampBottom", MeshFactory.Lathe([new(0.17f, -0.22f), new(0.17f, -0.17f), new(0.001f, -0.165f)], 6)), coal, Vector3.zero);
        Part("Arm", lantern, SaveMesh("LampArm", MeshFactory.Tube([new(0, 0.34f, 0), new(0, 0.5f, 0), new(0.2f, 0.58f, 0.1f), new(0.44f, 0.56f, 0.3f)], _ => 0.018f, 8)), coal, Vector3.zero);
    }

    // ---- 雪だるま ----

    static void BuildSnowman()
    {
        var root = new GameObject("Snowman").transform;
        root.position = new Vector3(4.35f, 0, 0.45f);
        root.rotation = Quaternion.Euler(0, 14, 0);
        var view = root.gameObject.AddComponent<SnowmanView>();
        var col = root.gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, 1.15f, 0); col.height = 2.6f; col.radius = 0.68f;

        var body = view.body = new GameObject("Body").transform;
        body.SetParent(root, false);
        var fine = SaveMesh("SnowmanSphere", MeshFactory.LumpySphere(56, 0.07f, 4.2f, 9));
        Part("Lower", body, fine, snow, new Vector3(0, 0.60f, 0), new Vector3(1.42f, 1.3f, 1.42f));
        Part("Upper", body, fine, snow, new Vector3(0, 1.42f, 0), new Vector3(1.04f, 0.96f, 1.04f), Quaternion.Euler(0, 80, 0));
        for (var i = 0; i < 3; i++) Part("Button", body, sphere, coal, new Vector3(0, 1.20f + i * 0.19f, -0.475f - (i == 1 ? 0.035f : 0)), Vector3.one * 0.092f);

        // マフラー
        List<Vector3> ring = [];
        for (var i = 0; i <= 40; i++) { var a = i / 40f * Mathf.PI * 2; ring.Add(new Vector3(Mathf.Cos(a) * 0.36f, 1.80f + Mathf.Sin(a * 2) * 0.015f, Mathf.Sin(a) * 0.36f)); }
        Part("Scarf", body, SaveMesh("Scarf", MeshFactory.Tube(ring, _ => 0.095f, 12)), red, Vector3.zero);
        Part("ScarfTail", body, SaveMesh("ScarfTail", MeshFactory.Board(0.2f, 0.58f, 0.06f, 0.05f)), red, new Vector3(-0.23f, 1.52f, -0.47f), rotation: Quaternion.Euler(-8, 12, -9));

        var head = view.head = new GameObject("Head").transform;
        head.SetParent(body, false);
        head.localPosition = new Vector3(0, 2.14f, 0);
        Part("Ball", head, fine, snow, Vector3.zero, new Vector3(0.82f, 0.77f, 0.82f), Quaternion.Euler(0, 200, 0));
        foreach (var s in (ReadOnlySpan<int>)[-1, 1])
        {
            Part("Eye", head, sphere, coal, new Vector3(s * 0.145f, 0.075f, -0.365f), new Vector3(0.085f, 0.105f, 0.06f));
            Part("Glint", head, sphere, white, new Vector3(s * 0.145f - 0.018f, 0.105f, -0.392f), Vector3.one * 0.024f, shadows: false);
            Part("Cheek", head, sphere, red, new Vector3(s * 0.235f, -0.055f, -0.305f), new Vector3(0.11f, 0.07f, 0.03f), Quaternion.Euler(0, s * -38, 0), false);
        }
        for (var i = -2; i <= 2; i++) Part("Mouth", head, sphere, coal, new Vector3(i * 0.058f, -0.165f + i * i * 0.0125f, -0.352f + i * i * 0.008f), Vector3.one * 0.043f);
        Part("Nose", head, SaveMesh("Carrot", MeshFactory.Lathe([new(0.058f, 0), new(0.05f, 0.1f), new(0.032f, 0.24f), new(0.003f, 0.38f)], 14, 0.05f)), carrot, new Vector3(0, -0.01f, -0.37f), rotation: Quaternion.Euler(-92, 0, 0));

        // サンタ帽
        List<Vector3> hat = [new(0, 0.24f, 0), new(0, 0.42f, 0.01f), new(0.03f, 0.60f, 0.02f), new(0.12f, 0.73f, 0.02f), new(0.26f, 0.74f, 0), new(0.35f, 0.64f, -0.02f)];
        Part("Hat", head, SaveMesh("SantaHat", MeshFactory.Tube(hat, f => Mathf.Lerp(0.335f, 0.03f, Mathf.Pow(f, 0.8f)), 20)), red, Vector3.zero);
        List<Vector3> brim = [];
        for (var i = 0; i <= 36; i++) { var a = i / 36f * Mathf.PI * 2; brim.Add(new Vector3(Mathf.Cos(a) * 0.325f, 0.25f, Mathf.Sin(a) * 0.325f)); }
        Part("Brim", head, SaveMesh("HatBrim", MeshFactory.Tube(brim, _ => 0.072f, 10)), white, Vector3.zero);
        Part("Pompom", head, lump, white, new Vector3(0.365f, 0.59f, -0.02f), Vector3.one * 0.17f);

        // 枝の腕
        Transform Arm(string name, float s, float up)
        {
            var t = new GameObject(name).transform;
            t.SetParent(body, false);
            t.localPosition = new Vector3(s * 0.44f, 1.5f, -0.05f);
            t.localRotation = Quaternion.Euler(0, 0, s * up);
            var bark3 = MeshFactory.Tube([Vector3.zero, new(s * 0.3f, 0.03f, -0.03f), new(s * 0.62f, 0, -0.05f)], f => Mathf.Lerp(0.034f, 0.02f, f), 8);
            Part("Branch", t, SaveMesh(name + "Branch", bark3), bark, Vector3.zero);
            var k = 0;
            foreach (var a in (ReadOnlySpan<float>)[-35f, 5f, 42f])
            {
                var d = Quaternion.Euler(0, 0, a) * new Vector3(s * 0.17f, 0, 0);
                Part("Finger", t, SaveMesh($"{name}Finger{k++}", MeshFactory.Tube([new Vector3(s * 0.6f, 0, -0.05f), new Vector3(s * 0.6f, 0, -0.05f) + d], f => Mathf.Lerp(0.018f, 0.008f, f), 6)), bark, Vector3.zero);
            }
            return t;
        }
        view.leftArm = Arm("LeftArm", -1, 28);
        view.rightArm = Arm("RightArm", 1, 38);

        // 吹き出し
        var bubble = view.bubble = new GameObject("SpeechBubble").transform;
        bubble.position = new Vector3(4.75f, 3.42f, 0.3f);
        view.bubbleBoard = Part("Board", bubble, null, paper, Vector3.zero, shadows: false).GetComponent<MeshFilter>();
        Part("Tail", bubble, SaveMesh("BubbleTail", MeshFactory.Lathe([new(0.002f, -0.3f), new(0.14f, 0.06f)], 4)), paper, new Vector3(-0.35f, 0, 0), new Vector3(1, 1, 0.3f), shadows: false);
        view.speech = Text3D("Speech", bubble, 2.05f, new Color(0.13f, 0.17f, 0.26f), TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(3.8f, 1));
        view.speech.textWrappingMode = TextWrappingModes.Normal;
        view.speech.lineSpacing = 6;
    }

    // ---- 空手家と酔っぱらい ----

    static void BuildKarateka(GameObject prefab, Camera cam)
    {
        var view = BuildStriker<KaratekaView>("Karateka", prefab, cam, 1.1f, 1.7f);
        view.course = [new(-6.5f, 0, -0.4f), new(-4.0f, 0, -1.15f), new(-0.8f, 0, -1.3f), new(2.2f, 0, -1.2f), new(5.2f, 0, -1.2f), new(6.8f, 0, 0.5f), new(4.6f, 0, 2.2f), new(0.6f, 0, 1.9f), new(-3.4f, 0, 2.2f), new(-6.9f, 0, 1.2f)];
    }

    static void BuildDrunkard(GameObject prefab, Camera cam)
    {
        var view = BuildStriker<DrunkardView>("Drunkard", prefab, cam, 1.08f, 1.6f);
        // 空手家より看板に近い道を通り、抜かれるときにぶつからないようにする
        view.course = [new(-6.5f, 0, 0.2f), new(-4.7f, 0, -1.0f), new(-0.8f, 0, -0.95f), new(2.0f, 0, -1.0f), new(4.6f, 0, -1.25f), new(6.3f, 0, 0.6f), new(4.6f, 0, 2.9f), new(0.6f, 0, 2.7f), new(-3.4f, 0, 2.9f), new(-6.4f, 0, 1.8f)];
        view.bottle = view.rig.transform.GetComponentsInChildren<Transform>().First(x => x.name == "Bottle");
        view.lips = DrunkardBuilder.Lips;
    }

    static T BuildStriker<T>(string name, GameObject prefab, Camera cam, float scale, float height) where T : SignStriker
    {
        var root = new GameObject(name);
        var view = root.AddComponent<T>();
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        model.name = "Model";
        model.transform.localScale = Vector3.one * scale;
        model.transform.position = new Vector3(0, 0, -3);
        model.transform.rotation = Quaternion.Euler(0, 180, 0);
        var col = model.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, height / 2, 0); col.height = height; col.radius = 0.32f;
        view.rig = model.GetComponent<KaratekaRig>();
        view.cam = cam;
        view.label = Text3D("Counter", root.transform, 3.4f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(4, 0.6f));
        view.label.fontStyle = FontStyles.Bold;
        view.footSnow = Puff("FootSnow", root.transform, 0.9f, 0.10f, 0.5f, 1.0f);
        view.hitAir = Puff("HitAir", root.transform, 2.6f, 0.07f, 0.28f, 0);
        return view;
    }

    static ParticleSystem Puff(string name, Transform parent, float speed, float size, float life, float gravity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.gravityModifier = gravity;
        main.maxParticles = 600;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = gravity > 0 ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Cone;
        shape.radius = 0.05f;
        if (gravity > 0) shape.rotation = new Vector3(-90, 0, 0);
        else shape.angle = 32;
        var fade = ps.sizeOverLifetime;
        fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Particle("SnowPuff", SoftDot, new Color(0.95f, 0.98f, 1f, 0.95f));
        r.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    static Texture2D SoftDot => field != null ? field : field = AssetUtil.SaveTexture("SoftDot.png", 64, 64, (u, v) =>
    {
        var r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2;
        return new Color(1, 1, 1, Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.25f, 1, r)));
    }, clamp: true);

    // ---- 降る雪 ----

    static void BuildSnowfall(Transform cam)
    {
        var root = new GameObject("Snowfall");
        var view = root.AddComponent<SnowfallView>();
        ParticleSystem Layer(string name, Vector3 center, Vector3 size, float fall, float sizeMin, float sizeMax, float life, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10;
            main.startSpeed = 0;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.rateOverTime = max / life;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            v.y = new ParticleSystem.MinMaxCurve(-fall * 1.2f, -fall * 0.8f);
            v.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.32f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var fade = ps.sizeOverLifetime;
            fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.05f, 1), new Keyframe(0.95f, 1), new Keyframe(1, 0)));
            go.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        var dots = Particle("SnowDot", SoftDot, new Color(0.93f, 0.96f, 1f, 0.9f));
        var far = Layer("Far", new Vector3(0, 17, 22), new Vector3(60, 1, 34), 1.35f, 0.07f, 0.15f, 13, 4200);
        far.GetComponent<ParticleSystemRenderer>().sharedMaterial = dots;
        var middle = Layer("Middle", new Vector3(0, 9.6f, 1.5f), new Vector3(22, 1, 11), 1.0f, 0.035f, 0.085f, 10, 1900);
        middle.GetComponent<ParticleSystemRenderer>().sharedMaterial = dots;

        // 手前は結晶の3Dモデル。三軸で回りながら落ちる
        var near = Layer("Crystals", new Vector3(0, 8.6f, -4.2f), new Vector3(15, 1, 7.5f), 0.85f, 0.07f, 0.17f, 10.5f, 420);
        var main = near.main;
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        var spin = near.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
        var r = near.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = SaveMesh("SnowCrystal", MeshFactory.SnowCrystal());
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = flake;

        view.layers = [far, middle, near];
        view.maxRates = [4200 / 13f, 1900 / 10f, 420 / 10.5f];
    }

    static void BuildThrower(Camera cam)
    {
        var view = new GameObject("SnowballThrower").AddComponent<SnowballThrower>();
        view.cam = cam;
        view.burst = Puff("SnowBurst", view.transform, 5.2f, 0.26f, 0.95f, 0.9f);
        var burstShape = view.burst.shape;
        burstShape.shapeType = ParticleSystemShapeType.Sphere;
        burstShape.radius = 0.16f;
        var burstMain = view.burst.main;
        burstMain.maxParticles = 1500; // 超豪速球の連投でも雪煙が途切れない

        var ball = Part("Snowball", null, SaveMesh("SnowballMesh", MeshFactory.LumpySphere(28, 0.3f, 4, 2)), snow, Vector3.zero, Vector3.one * 0.36f);
        var trail = Puff("Trail", ball.transform, 0.5f, 0.12f, 0.45f, 0.4f);
        var emission = trail.emission;
        emission.enabled = true;
        emission.rateOverTime = 0;
        emission.rateOverDistance = 7;
        var main = trail.main;
        main.playOnAwake = true;
        main.loop = true;
        view.snowballPrefab = PrefabUtility.SaveAsPrefabAsset(ball, AssetUtil.Root + "/Snowball.prefab").transform;
        Object.DestroyImmediate(ball);
    }

    // ---- HUD ----

    static Sprite rounded;

    static Sprite Rounded()
    {
        const string file = "Rounded.png";
        AssetUtil.SaveTexture(file, 64, 64, (u, v) =>
        {
            var q = new Vector2(Mathf.Max(0, Mathf.Abs(u - 0.5f) * 64 - 12), Mathf.Max(0, Mathf.Abs(v - 0.5f) * 64 - 12));
            return new Color(1, 1, 1, Mathf.Clamp01(19.5f - q.magnitude));
        }, clamp: true);
        var importer = (TextureImporter)AssetImporter.GetAtPath($"{AssetUtil.Root}/{file}");
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = Vector4.one * 24;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{AssetUtil.Root}/{file}");
    }

    static readonly Color Navy = new(0.05f, 0.08f, 0.17f, 0.82f), Cream = new(1, 0.96f, 0.88f), Crimson = new(0.74f, 0.11f, 0.13f), Pine = new(0.10f, 0.40f, 0.25f);

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = position;
        r.sizeDelta = size;
        return r;
    }

    static Image Panel(RectTransform r, Color color, float softness = 1)
    {
        var i = r.gameObject.AddComponent<Image>();
        i.sprite = rounded;
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = softness;
        i.color = color;
        return i;
    }

    static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, Vector2 position, Vector2 box)
    {
        var r = Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1), position, box);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static Button MakeButton(string name, Transform parent, string text, Color color, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var r = Rect(name, parent, anchor, pivot, position, size);
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = Panel(r, color, 1.3f);
        var colors = b.colors;
        colors.highlightedColor = new Color(0.86f, 0.86f, 0.86f);
        colors.pressedColor = new Color(0.68f, 0.68f, 0.68f);
        b.colors = colors;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        var t = Label("Label", r, text, 22, Cream, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.pivot = Vector2.one * 0.5f;
        t.rectTransform.sizeDelta = Vector2.zero;
        t.rectTransform.anchoredPosition = Vector2.zero;
        return b;
    }

    static (Slider, TMP_Text) SliderRow(Transform parent, string title, float y)
    {
        Label("Title", parent, title, 22, Cream, TextAlignmentOptions.Left, new Vector2(30, y), new Vector2(240, 32));
        var value = Label("Value", parent, "", 22, new Color(1, 0.86f, 0.45f), TextAlignmentOptions.Right, new Vector2(270, y), new Vector2(160, 32));
        var root = Rect("Slider", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, y - 36), new Vector2(400, 30));
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        RectTransform Stretch(string name, Transform p, float height)
        {
            var r = Rect(name, p, Vector2.zero, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            r.anchorMin = new Vector2(0, 0.5f);
            r.anchorMax = new Vector2(1, 0.5f);
            r.sizeDelta = new Vector2(0, height);
            return r;
        }
        Panel(Stretch("Track", root, 10), new Color(1, 1, 1, 0.2f), 4);
        var fillArea = Stretch("FillArea", root, 10);
        var fill = Rect("Fill", fillArea, Vector2.zero, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
        fill.anchorMax = Vector2.one;
        Panel(fill, Crimson, 4);
        var handleArea = Stretch("HandleArea", root, 0);
        var handle = Rect("Handle", handleArea, Vector2.zero, Vector2.one * 0.5f, Vector2.zero, new Vector2(28, 28));
        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = Panel(handle, Color.white, 1.7f);
        s.navigation = new Navigation { mode = Navigation.Mode.None };
        return (s, value);
    }

    static void BuildHud()
    {
        rounded = Rounded();
        var go = new GameObject("Hud", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var hud = go.AddComponent<HudView>();
        Vector2 topLeft = new(0, 1), topRight = new(1, 1), bottomLeft = Vector2.zero, bottomRight = new(1, 0);

        // 題名とリレー
        var title = Rect("Title", go.transform, topLeft, topLeft, new Vector2(16, -10), new Vector2(500, 78));
        Panel(title, Navy).raycastTarget = false;
        Label("Name", title, ProjectSetup.Title, 25, Cream, TextAlignmentOptions.Left, new Vector2(18, -6), new Vector2(470, 36));
        hud.versionLabel = Label("Version", title, "", 14, new Color(0.84f, 0.89f, 1), TextAlignmentOptions.Right, new Vector2(424, -8), new Vector2(66, 34));
        hud.relayLamps = new Image[2];
        hud.relayLabels = new TMP_Text[2];
        for (var i = 0; i < 2; i++)
        {
            var lamp = Rect("Lamp", title, topLeft, new Vector2(0.5f, 0.5f), new Vector2(27 + i * 236, -58), new Vector2(13, 13));
            hud.relayLamps[i] = Panel(lamp, Color.gray, 3.2f);
            hud.relayLabels[i] = Label("Relay", title, "", 17, new Color(0.84f, 0.89f, 1), TextAlignmentOptions.Left, new Vector2(42 + i * 236, -43), new Vector2(200, 30));
        }

        // 正拳突きカウンター
        var counter = Rect("PunchCounter", go.transform, topRight, topRight, new Vector2(-24, -20), new Vector2(330, 118));
        Panel(counter, new Color(0.45f, 0.05f, 0.07f, 0.88f)).raycastTarget = false;
        Label("Caption", counter, "正拳突き", 21, new Color(1, 0.82f, 0.74f), TextAlignmentOptions.Left, new Vector2(24, -12), new Vector2(200, 30));
        hud.punchCount = Label("Count", counter, "0", 52, Color.white, TextAlignmentOptions.Right, new Vector2(20, -40), new Vector2(244, 66));
        Label("Unit", counter, "本", 24, new Color(1, 0.82f, 0.74f), TextAlignmentOptions.Left, new Vector2(272, -62), new Vector2(40, 36));

        // 下段
        hud.settingsButton = MakeButton("SettingsButton", go.transform, "設定", Pine, bottomRight, bottomRight, new Vector2(-24, 24), new Vector2(140, 54));
        hud.restoreButton = MakeButton("RestoreButton", go.transform, "投稿を戻す", Crimson, bottomLeft, bottomLeft, new Vector2(24, 24), new Vector2(236, 54));
        hud.restoreLabel = hud.restoreButton.GetComponentInChildren<TMP_Text>();
        hud.topButton = MakeButton("TopButton", go.transform, "最新の投稿へ", Pine, bottomLeft, bottomLeft, new Vector2(276, 24), new Vector2(200, 54));
        hud.modeButton = MakeButton("ModeButton", go.transform, "雪玉", Navy, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(60, 24), new Vector2(440, 54));
        hud.modeLabel = hud.modeButton.GetComponentInChildren<TMP_Text>();
        var count = Rect("PostCount", go.transform, bottomRight, bottomRight, new Vector2(-180, 24), new Vector2(170, 54));
        Panel(count, Navy, 1.3f).raycastTarget = false;
        hud.postCount = Label("Label", count, "", 20, Cream, TextAlignmentOptions.Center, new Vector2(0, -10), new Vector2(170, 34));

        // 設定
        var panel = Rect("SettingsPanel", go.transform, bottomRight, bottomRight, new Vector2(-24, 92), new Vector2(460, 558));
        Panel(panel, new Color(0.05f, 0.08f, 0.17f, 0.95f));
        Label("Title", panel, "設定", 27, Cream, TextAlignmentOptions.Left, new Vector2(30, -20), new Vector2(200, 40));
        hud.closeButton = MakeButton("Close", panel, "閉じる", new Color(1, 1, 1, 0.16f), topRight, topRight, new Vector2(-22, -20), new Vector2(104, 42));
        (hud.punchSlider, hud.punchValue) = SliderRow(panel, "突きの速さ", -82);
        (hud.runSlider, hud.runValue) = SliderRow(panel, "走る速さ", -162);
        (hud.ballSlider, hud.ballValue) = SliderRow(panel, "雪玉の速さ", -242);
        (hud.snowSlider, hud.snowValue) = SliderRow(panel, "雪の量", -322);
        (hud.sfxSlider, hud.sfxValue) = SliderRow(panel, "効果音の大きさ", -402);
        hud.resetButton = MakeButton("Reset", panel, "突きの本数を0に戻す", new Color(1, 1, 1, 0.16f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(400, 48));
        hud.settingsPanel = panel.gameObject;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}