using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XmasNostr.View;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using Object = UnityEngine.Object;

namespace XmasNostr.Tests.View;

public class MeshTests
{
    static void AssertFinite(Mesh mesh)
    {
        Assert.That(mesh.vertexCount, Is.GreaterThan(0));
        Assert.That(mesh.vertices.All(v => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)), Is.True, mesh.name);
        Assert.That(mesh.normals.All(n => Mathf.Abs(n.magnitude - 1) < 0.01f), Is.True, mesh.name + " の法線");
    }

    [Test]
    public void 積もった雪の形が壊れていない([Values(1f, 6.5f, 7.6f)] float width, [Values(0, 5, 96)] int seed) =>
        AssertFinite(MeshFactory.SnowCap(width, 0.16f, 0.1f, seed));

    [Test]
    public void 看板は指定した大きさになる([Values(0.92f, 4.4f)] float height)
    {
        var mesh = MeshFactory.Board(6.6f, height, 0.16f, 0.13f);
        AssertFinite(mesh);
        Assert.That(mesh.bounds.size.x, Is.EqualTo(6.6f).Within(0.01f));
        Assert.That(mesh.bounds.size.y, Is.EqualTo(height).Within(0.01f));
    }
}

public class AvatarTests
{
    PostCard card;

    [SetUp]
    public void SetUp() => card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/PostCard.prefab")).GetComponent<PostCard>();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(card.gameObject);

    [Test]
    public void アイコンの面はカメラを向き_画像の上下左右が正しい()
    {
        var mesh = MeshFactory.AvatarDisc(0.29f, 48);
        Assert.That(mesh.normals.All(n => Mathf.Abs(n.magnitude - 1) < 0.01f && n.z < -0.5f), Is.True);
        var (v, uv, t) = (mesh.vertices, mesh.uv, mesh.triangles);
        for (var i = 0; i < t.Length; i += 3)
            Assert.That(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).z, Is.LessThan(0), "表がカメラ側");
        for (var i = 0; i < v.Length; i++)
            Assert.That((uv[i] - new Vector2(v[i].x / 0.58f + 0.5f, v[i].y / 0.58f + 0.5f)).magnitude, Is.LessThan(1e-3f));
    }

    [Test]
    public void 並んでいる看板は_飛んでいる看板の邪魔をしない()
    {
        Assert.That(card.box.isTrigger, Is.True, "列にいる間はクリックだけを受ける");
        card.Launch(new XmasNostr.ViewModel.Pitch(30).Knockback, 0, card.transform.position);
        card.LeaveRow();
        Assert.That((card.box.enabled, card.box.isTrigger), Is.EqualTo((true, false)), "飛んだら地面に当たる");
        card.Release();
        Assert.That(card.box.isTrigger, Is.True, "使い回すときは元に戻る");
    }

    [Test]
    public void 画像があれば額縁を_無ければオーナメントを出す()
    {
        var texture = AvatarCache.ToTexture(new byte[XmasNostr.Model.Images.AvatarDecoder.Size * XmasNostr.Model.Images.AvatarDecoder.Size * 4]);
        card.ShowAvatar(null);
        Assert.That((card.ornament.gameObject.activeSelf, card.HasAvatar), Is.EqualTo((true, false)));
        card.ShowAvatar(texture);
        Assert.That((card.ornament.gameObject.activeSelf, card.HasAvatar), Is.EqualTo((false, true)));
        card.ShowAvatar(null);
        Assert.That((card.ornament.gameObject.activeSelf, card.HasAvatar), Is.EqualTo((true, false)), "使い回しても前の人の顔が残らない");
        Object.DestroyImmediate(texture);
    }
}

public class KaratekaTests
{
    GameObject model;
    KaratekaRig rig;
    KaratekaPoser poser;

    [SetUp]
    public void SetUp()
    {
        model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/Karateka.prefab"));
        rig = model.GetComponent<KaratekaRig>();
        poser = new KaratekaPoser(rig);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(model);

    Transform Bone(string name) => rig.Bone(BoneIdNames.TryParse(name, out var id) ? id : throw new System.ArgumentException(name));
    Vector3 Fist(string side) => rig.transform.InverseTransformPoint(Bone("middle_01_" + side).position);

    [TestCase(0.9f, "r", "l")]
    [TestCase(1.9f, "l", "r")]
    public void 突いた拳は正中線の前へ_引き手は脇に構える(float punch, string front, string back)
    {
        poser.Apply(0, 0, 0, punch);
        var chest = rig.transform.InverseTransformPoint(Bone("spine_03").position);
        Assert.That(Fist(front).z - chest.z, Is.GreaterThan(0.5f), "前へ伸びる");
        Assert.That(Mathf.Abs(Fist(front).x), Is.LessThan(0.12f), "体の正面");
        Assert.That(Fist(back).z - chest.z, Is.LessThan(0.2f), "引き手");
        Assert.That(Mathf.Abs(Fist(back).x), Is.InRange(0.12f, 0.35f), "脇");
    }

    [Test]
    public void どの面も光の計算が壊れない()
    {
        // 長さ0やNaNの法線・接線は、描画で NaN になりブルームで白く広がる
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var mesh = skin.sharedMesh;
            var (v, n, t) = (mesh.vertices, mesh.normals, mesh.tangents);
            int position = 0, normal = 0, tangent = 0, parallel = 0;
            var where = "";
            for (var i = 0; i < v.Length; i++)
            {
                var before = position + normal + tangent + parallel;
                if (!float.IsFinite(v[i].sqrMagnitude)) position++;
                if (!(Mathf.Abs(n[i].magnitude - 1) < 0.01f)) normal++;
                if (t.Length > 0)
                {
                    var axis = new Vector3(t[i].x, t[i].y, t[i].z);
                    if (!(Mathf.Abs(axis.magnitude - 1) < 0.01f) || Mathf.Abs(t[i].w) != 1) tangent++;
                    else if (Mathf.Abs(Vector3.Dot(axis, n[i])) > 0.99f) parallel++;
                }
                if (position + normal + tangent + parallel > before && where.Length < 120) where += v[i].ToString("F2");
            }
            Assert.That(position + normal + tangent + parallel, Is.EqualTo(0),
                $"{skin.name}: 位置{position} 法線{normal} 接線{tangent} 平行{parallel} / {v.Length} {where}");
        }
    }
    [Test]
    public void 拳を握っている()
    {
        poser.Apply(0, 0, 0, 0.9f);
        foreach (var finger in (ReadOnlySpan<string>)["index", "middle", "ring", "pinky"])
        {
            var hand = Bone("hand_r").position;
            var knuckle = Bone(finger + "_01_r").position;
            var tip = Bone(finger + "_03_r").position;
            Assert.That((tip - hand).magnitude, Is.LessThan((knuckle - hand).magnitude + 0.01f), finger);
        }
    }

    [Test]
    public void 構えも走りも足が地面にめり込まない()
    {
        foreach (var run in (ReadOnlySpan<float>)[0f, 0.5f, 1f])
            for (var stride = 0f; stride < 1; stride += 0.05f)
            {
                poser.Apply(run, stride, 5, stride * 3);
                foreach (var s in (ReadOnlySpan<string>)["l", "r"])
                {
                    var foot = rig.transform.InverseTransformPoint(Bone("foot_" + s).position);
                    Assert.That(foot.y, Is.GreaterThan(rig.AnkleHeight - 0.02f), $"run={run} stride={stride:F2} {s}");
                }
            }
    }
}

public class SceneTests
{
    [OneTimeSetUp]
    public void Open() => EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");

    [Test]
    public void View同士の参照が抜けていない()
    {
        var checkedCount = 0;
        foreach (var view in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).Where(x => x != null && x.GetType().Namespace?.StartsWith("XmasNostr") == true))
        {
            var property = new SerializedObject(view).GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_Script") continue;
                if (view is XmasLifetimeScope) continue; // 親スコープなどは空で正しい
                Assert.That(property.objectReferenceValue, Is.Not.Null, $"{view.GetType().Name}.{property.propertyPath}");
                checkedCount++;
            }
        }
        Assert.That(checkedCount, Is.GreaterThan(20));
    }

    [TestCase(typeof(KaratekaView))]
    [TestCase(typeof(DrunkardView))]
    public void 手前にいるとき全身が画面に入る(Type type)
    {
        var view = (SignStriker)Object.FindAnyObjectByType(type);
        var cam = Camera.main;
        cam.aspect = 16f / 9;
        for (var u = 0f; u < view.CourseLength; u += 0.05f)
        {
            var p = view.Evaluate(u);
            if (!KaratekaView.CanStopAt(p)) continue;
            Assert.That(cam.WorldToViewportPoint(p).y, Is.GreaterThan(0.01f), $"足元 {p}");
            Assert.That(cam.WorldToViewportPoint(p + Vector3.up * 1.8f).y, Is.LessThan(1), $"頭 {p}");
        }
    }

    [Test]
    public void シーン内のどのメッシュも法線が壊れていない()
    {
        var bad = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude)
            .Where(x => x.sharedMesh != null && x.GetComponent<TMPro.TMP_Text>() == null)
            .Select(x => (x.name, mesh: x.sharedMesh)).GroupBy(x => x.mesh).Select(g => g.First())
            .Select(x => (x.name, count: x.mesh.normals.Count(n => !(Mathf.Abs(n.magnitude - 1) < 0.01f))))
            .Where(x => x.count > 0).Select(x => $"{x.name}:{x.count}");
        Assert.That(string.Join(" ", bad), Is.Empty);
    }

    [Test]
    public void タイトル欄が投稿に重ならない()
    {
        var timeline = Object.FindAnyObjectByType<TimelineView>();
        var cam = Camera.main;
        cam.aspect = 16f / 9;
        var title = (RectTransform)Object.FindAnyObjectByType<HudView>().transform.Find("Title");
        // HUD は 1920x1080 基準
        var titleBottom = 1080 + title.anchoredPosition.y - title.sizeDelta.y;
        var titleRight = title.anchoredPosition.x + title.sizeDelta.x;
        var corner = cam.WorldToViewportPoint(timeline.transform.TransformPoint(new Vector3(-PostCard.Width / 2, timeline.regionHeight, 0)));
        Assert.That(corner.y * 1080 < titleBottom || corner.x * 1920 > titleRight, Is.True,
            $"看板の左上 ({corner.x * 1920:F0}, {corner.y * 1080:F0}) / タイトル欄 右{titleRight:F0} 下{titleBottom:F0}");
    }

    [Test]
    public void バージョン番号がタイトルの右に重ならず出る()
    {
        var title = (RectTransform)Object.FindAnyObjectByType<HudView>().transform.Find("Title");
        var version = title.Find("Version")?.GetComponent<TMPro.TMP_Text>();
        Assert.That(version, Is.Not.Null, "Title/Version がある");
        var name = title.Find("Name").GetComponent<TMPro.TMP_Text>();
        name.font = version.font = Fonts.Main;
        version.text = "v99.99.99";
        var nameRight = name.rectTransform.anchoredPosition.x + name.GetPreferredValues(name.text).x;
        var versionRight = version.rectTransform.anchoredPosition.x + version.rectTransform.sizeDelta.x;
        Assert.That(versionRight - version.GetPreferredValues(version.text).x, Is.GreaterThan(nameRight), "題名に重ならない");
        Assert.That(versionRight, Is.LessThanOrEqualTo(title.sizeDelta.x), "欄からはみ出さない");
    }

    [TestCase(typeof(KaratekaView))]
    [TestCase(typeof(DrunkardView))]
    public void 空手家も酔っぱらいも雪だるまや柱にぶつからない(Type type)
    {
        var view = (SignStriker)Object.FindAnyObjectByType(type);
        var margin = 0.3f + (view is DrunkardView ? XmasNostr.ViewModel.DrunkWalk.MaxSide - 0.1f : 0); // 蛇行する分
        var obstacles = new[] { (Object.FindAnyObjectByType<SnowmanView>().transform.position, 0.71f) }
            .Concat(Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(x => x.name == "Pole").Select(x => (x.position, 0.13f)));
        foreach (var (at, radius) in obstacles)
            for (var u = 0f; u < view.CourseLength; u += 0.02f)
            {
                var d = view.Evaluate(u) - at;
                Assert.That(new Vector2(d.x, d.z).magnitude, Is.GreaterThan(radius + margin), $"{at} と {view.Evaluate(u)}");
            }
    }
}
