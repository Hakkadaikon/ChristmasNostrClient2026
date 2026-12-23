using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using XmasNostr.View.Karateka;

namespace XmasNostr.Tests.View;

/// <summary>骨格の計算を書き直しても、見た目が変わらないこと。基準は書き直す前の実装で記録した全ボーンの位置と向き。</summary>
public class KaratekaPoseTests
{
    [Test]
    public void 姿勢が記録と一致する()
    {
        var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/Karateka.prefab"));
        try
        {
            model.transform.SetPositionAndRotation(new Vector3(1.5f, 0, -2), Quaternion.Euler(0, 35, 0));
            var rig = model.GetComponent<KaratekaRig>();
            var poser = new KaratekaPoser(rig);
            int bone = 0, poses = 0;
            float worstPosition = 0, worstAngle = 0;
            var worst = "";
            foreach (var line in File.ReadAllLines("Assets/_Project/Tests/View/karateka-poses.csv").AsSpan(1))
            {
                var cells = line.Split(',');
                float V(int i) => float.Parse(cells[i], CultureInfo.InvariantCulture);
                if (cells[0] == "#")
                {
                    poser.Apply(V(1), V(2), V(3), V(4));
                    bone = 0;
                    poses++;
                    continue;
                }
                var b = rig.bones[bone++];
                Assert.That(b.name, Is.EqualTo(cells[0]));
                var distance = Vector3.Distance(b.position, new Vector3(V(1), V(2), V(3)));
                var angle = Quaternion.Angle(b.rotation, new Quaternion(V(4), V(5), V(6), V(7)).normalized);
                if (distance > worstPosition || angle > worstAngle) worst = $"{b.name}（姿勢{poses}）";
                worstPosition = Mathf.Max(worstPosition, distance);
                worstAngle = Mathf.Max(worstAngle, angle);
            }
            Assert.That(poses, Is.EqualTo(12));
            Assert.That((worstPosition < 0.001f, worstAngle < 0.2f), Is.EqualTo((true, true)), $"最大のずれ {worstPosition:F5}m {worstAngle:F3}度 {worst}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(model);
        }
    }
}
