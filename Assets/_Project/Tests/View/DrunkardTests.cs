using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using Object = UnityEngine.Object;

namespace XmasNostr.Tests.View;

public class DrunkardTests
{
    static readonly Vector3 Lips = new(0, 1.12f, 0.165f);

    GameObject model;
    KaratekaRig rig;
    Transform bottle;
    DrunkardPoser poser;

    [SetUp]
    public void SetUp()
    {
        model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/Drunkard.prefab"));
        rig = model.GetComponent<KaratekaRig>();
        bottle = model.GetComponentsInChildren<Transform>().First(x => x.name == "Bottle");
        poser = new DrunkardPoser(rig, bottle, Lips);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(model);

    Vector3 OnBottle(float y) => model.transform.InverseTransformPoint(bottle.TransformPoint(0, y, 0));
    const float Mouth = -0.1f, Bottom = 0.33f;

    [Test]
    public void 歩くときは瓶の口を上にして提げ_地面にも足にも当てない()
    {
        for (var stride = 0f; stride < 2; stride += 0.05f)
            foreach (var roll in (ReadOnlySpan<float>)[-16f, 0f, 16f])
            {
                poser.Apply(new(stride, roll));
                Assert.That(OnBottle(Mouth).y, Is.GreaterThan(OnBottle(Bottom).y + 0.3f), $"口が上 {stride:F2} {roll}");
                Assert.That(OnBottle(Bottom).y, Is.GreaterThan(0.05f), $"底が地面より上 {stride:F2} {roll}");
            }
    }

    [Test]
    public void 飲むときは瓶の口が唇に届き_底が上がる()
    {
        foreach (var roll in (ReadOnlySpan<float>)[-6f, 0f, 6f])
        {
            poser.Apply(new(0.2f, roll, Drink: 1));
            var lips = model.transform.InverseTransformPoint(rig.Bone(BoneId.Head).TransformPoint(Lips - rig.Rest(BoneId.Head)));
            Assert.That(Vector3.Distance(OnBottle(Mouth), lips), Is.LessThan(0.03f));
            Assert.That(OnBottle(Bottom).y, Is.GreaterThan(OnBottle(Mouth).y + 0.15f));
        }
    }

    [Test]
    public void 頭の後ろに振りかぶり_前へ振り下ろして瓶の胴を当てる()
    {
        poser.Apply(new(0, 0, Swing: 1));
        var chest = rig.Rest(BoneId.Spine03);
        Assert.That(OnBottle(Bottom).z, Is.LessThan(chest.z - 0.2f), "振りかぶる");
        Assert.That(OnBottle(Bottom).y, Is.GreaterThan(chest.y + 0.3f));
        poser.Apply(new(0, 0, Swing: 1, Thrust: 1));
        Assert.That(OnBottle(DrunkardPoser.BottleBody).z, Is.GreaterThan(chest.z + 0.45f), "体の前へ届く");
        var hit = OnBottle(DrunkardPoser.BottleBody);
        Assert.That(Vector3.Distance(poser.HitOffset, hit), Is.LessThan(0.08f), "当たる所と瓶の位置が合う");
    }

    [Test]
    public void 千鳥足でも足が地面にめり込まず_体から離れすぎない()
    {
        for (var stride = -2f; stride < 4; stride += 0.05f)
        {
            poser.Apply(new(stride, 16));
            foreach (var bone in (ReadOnlySpan<BoneId>)[BoneId.FootL, BoneId.FootR])
            {
                var foot = model.transform.InverseTransformPoint(rig.Bone(bone).position);
                Assert.That(foot.y, Is.GreaterThan(rig.AnkleHeight - 0.02f), $"{stride:F2} {bone}");
                Assert.That(Mathf.Abs(foot.x), Is.LessThan(0.2f), $"{stride:F2} {bone}");
            }
        }
    }

    [Test]
    public void モデルの面と骨の重みが壊れていない()
    {
        var mesh = model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
        Assert.That(mesh.subMeshCount, Is.EqualTo(5), "肌、シャツ、パンツ、髪、帽子");
        Assert.That(mesh.vertices.All(v => float.IsFinite(v.sqrMagnitude)), Is.True);
        Assert.That(mesh.normals.All(n => Mathf.Abs(n.magnitude - 1) < 0.01f), Is.True);
        Assert.That(mesh.tangents.All(t => Mathf.Abs(new Vector3(t.x, t.y, t.z).magnitude - 1) < 0.01f), Is.True, "接線");
        Assert.That(mesh.boneWeights.All(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1) < 0.01f), Is.True);
        Assert.That(mesh.bounds.size.y, Is.InRange(1.5f, 1.65f), "身長");
        Assert.That(mesh.bounds.min.y, Is.EqualTo(0).Within(0.02f), "足の裏が地面");
    }
}
