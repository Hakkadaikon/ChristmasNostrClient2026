using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XmasNostr.Editor.Drunkard;
using XmasNostr.Editor.Karateka;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;

namespace XmasNostr.Editor;

/// <summary>バッチモードから見た目を確認するための静止画レンダリング。</summary>
public static class Preview
{
    public static void Karateka()
    {
        var prefab = KaratekaBuilder.Build();
        Studio();

        void Spawn(float x, float yaw, System.Action<KaratekaPoser> pose)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(new Vector3(x, 0, 0), Quaternion.Euler(0, yaw, 0));
            var poser = new KaratekaPoser(go.GetComponent<KaratekaRig>());
            pose?.Invoke(poser);
        }
        Spawn(-3.2f, 180, null);
        Spawn(-1.9f, 0, null);
        Spawn(-0.7f, 180, p => p.Apply(0, 0, 0, 0.5f));
        Spawn(0.6f, 215, p => p.Apply(0, 0, 0, 1.5f));
        Spawn(1.9f, 130, p => p.Apply(1, 0.15f, 3.5f, 0.5f));
        Spawn(3.2f, 215, p => p.Apply(1, 0.45f, 5, 1.12f));

        Shot("karateka-all", new Vector3(0, 1.0f, -7.4f), new Vector3(0, 0.9f, 0), 30, 1800, 620);
        Shot("karateka-face", new Vector3(-3.05f, 1.62f, -0.95f), new Vector3(-3.2f, 1.53f, 0), 26, 900, 900);
        Shot("karateka-punch", new Vector3(0.1f, 1.45f, -2.6f), new Vector3(-0.1f, 1.05f, 0), 40, 1100, 900);
        Shot("karateka-fist", new Vector3(-0.25f, 1.35f, -1.35f), new Vector3(-0.7f, 1.0f, -0.65f), 34, 800, 600);
    }

    static void Studio()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var light = new GameObject("Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(35, 25, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.45f, 0.52f);
    }

    public static void Drunkard()
    {
        var prefab = DrunkardBuilder.Build();
        Studio();
        void Spawn(float x, float yaw, DrunkPose? pose)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(new Vector3(x, 0, 0), Quaternion.Euler(0, yaw, 0));
            foreach (var text in go.GetComponentsInChildren<TMPro.TMP_Text>()) text.font = View.Fonts.Main;
            if (pose is not { } p) return;
            var bottle = System.Array.Find(go.GetComponentsInChildren<Transform>(), t => t.name == "Bottle");
            new DrunkardPoser(go.GetComponent<KaratekaRig>(), bottle, DrunkardBuilder.Lips).Apply(p);
        }
        Spawn(-3.6f, 180, null);
        Spawn(-2.4f, 20, null);
        Spawn(-1.3f, 180, new(0.1f, 12));
        Spawn(-0.3f, 120, new(0.35f, -10));
        Spawn(0.7f, 205, new(0.2f, 3, Drink: 1));
        Spawn(1.7f, 130, new(0, 0, Swing: 1));
        Spawn(2.7f, 130, new(0, 0, Swing: 1, Thrust: 1));
        Spawn(3.8f, 130, new(0, 0, Swing: 1, Thrust: 2));
        Shot("drunkard-left", new Vector3(-1.95f, 1.0f, -5), new Vector3(-1.95f, 0.8f, 0), 24, 1500, 760); // 1枚目は材質の準備が間に合わないので撮り直す
        Shot("drunkard-left", new Vector3(-1.95f, 1.0f, -5), new Vector3(-1.95f, 0.8f, 0), 24, 1500, 760);
        Shot("drunkard-right", new Vector3(2.2f, 1.0f, -5), new Vector3(2.2f, 0.8f, 0), 24, 1500, 760);
        // 看板を殴る姿は、ゲームでは真後ろから見える
        Spawn(7, 0, new(0, 0, Swing: 1));
        Spawn(8, 0, new(0, 0, Swing: 1, Thrust: 0.6f));
        Spawn(9, 0, new(0, 0, Swing: 1, Thrust: 1));
        Spawn(10, 0, new(0, 0, Swing: 1, Thrust: 1.5f));
        Spawn(11, 0, new(0, 0, Swing: 1, Thrust: 2));
        Shot("drunkard-strike", new Vector3(9, 1.3f, -6), new Vector3(9, 0.9f, 0), 20, 1500, 600);
        Shot("drunkard-face", new Vector3(-3.6f, 1.25f, -1.6f), new Vector3(-3.6f, 1.22f, 0), 26, 800, 800);
        Shot("drunkard-drink", new Vector3(0.45f, 1.2f, -1.9f), new Vector3(0.7f, 1.12f, 0), 30, 800, 800);
    }

    /// <summary>モデルとシーンを両方作り直して撮る。</summary>
    public static void All()
    {
        Karateka();
        SceneBuilder.Build();
        Shot("scene", new Vector3(0, 3.75f, -11.2f), new Vector3(0, 3.55f, 0), 41, 1600, 900);
    }

    public static void Shot(string name, Vector3 from, Vector3 to, float fov, int w, int h)
    {
        var cam = new GameObject("PreviewCamera").AddComponent<Camera>();
        cam.transform.position = from;
        cam.transform.LookAt(to);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.22f, 0.27f, 0.36f);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        Directory.CreateDirectory("Logs/preview");
        File.WriteAllBytes($"Logs/preview/{name}.png", tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(rt);
    }
}