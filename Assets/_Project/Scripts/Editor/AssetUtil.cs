using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace XmasNostr.Editor;

/// <summary>生成アセットの保存。GUID を保つため、既存アセットには上書きコピーする。</summary>
public static class AssetUtil
{
    public const string Root = "Assets/_Project/Generated";

    public static T Save<T>(T asset, string fileName) where T : UnityEngine.Object
    {
        Directory.CreateDirectory(Root);
        var path = $"{Root}/{fileName}";
        asset.name = Path.GetFileNameWithoutExtension(fileName);
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            // Mesh は CopySerialized だとスキニング用バッファが更新されないため、中身を入れ直す
            if (asset is Mesh from && existing is Mesh to) CopyMesh(from, to);
            else EditorUtility.CopySerialized(asset, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static void CopyMesh(Mesh from, Mesh to)
    {
        to.Clear();
        to.indexFormat = from.indexFormat;
        to.vertices = from.vertices;
        to.normals = from.normals;
        to.tangents = from.tangents;
        to.uv = from.uv;
        if (from.bindposes.Length > 0)
        {
            to.boneWeights = from.boneWeights;
            to.bindposes = from.bindposes;
        }
        to.subMeshCount = from.subMeshCount;
        for (var i = 0; i < from.subMeshCount; i++) to.SetTriangles(from.GetTriangles(i), i);
        to.RecalculateBounds();
    }

    /// <summary>テクスチャは PNG で保存する（Unity 以外でも編集できるように）。</summary>
    public static Texture2D SaveTexture(string fileName, int width, int height, Func<float, float, Color> color, bool linear = false, bool normal = false, bool clamp = false)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
        var px = new Color[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                px[y * width + x] = color((x + 0.5f) / width, (y + 0.5f) / height);
        tex.SetPixels(px);
        return SaveTexture(fileName, tex, linear, normal, clamp);
    }

    public static Texture2D SaveTexture(string fileName, Texture2D tex, bool linear = false, bool normal = false, bool clamp = false)
    {
        Directory.CreateDirectory(Root);
        var path = $"{Root}/{fileName}";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !linear && !normal;
        importer.alphaIsTransparency = !linear && !normal;
        importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static Material Lit(string name, Color color, float smoothness = 0.2f, float metallic = 0, Texture2D map = null,
        Texture2D bump = null, float bumpScale = 1, Color? emission = null, bool doubleSided = false, Vector2? tiling = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        if (map != null) m.SetTexture("_BaseMap", map);
        if (tiling is { } t) m.SetTextureScale("_BaseMap", t);
        if (bump != null)
        {
            m.SetTexture("_BumpMap", bump);
            m.SetFloat("_BumpScale", bumpScale);
            m.EnableKeyword("_NORMALMAP");
        }
        if (emission is { } e)
        {
            m.SetColor("_EmissionColor", e);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (doubleSided)
        {
            m.SetFloat("_Cull", 0);
            m.doubleSidedGI = true;
        }
        m.enableInstancing = true;
        return Save(m, name + ".mat");
    }

    /// <summary>高さ関数から法線マップを作る。</summary>
    public static Texture2D NormalFromHeight(string fileName, int size, float strength, Func<float, float, float> height) =>
        SaveTexture(fileName, size, size, (u, v) =>
        {
            var d = 1f / size;
            var dx = height(u + d, v) - height(u - d, v);
            var dy = height(u, v + d) - height(u, v - d);
            var n = new Vector3(-dx * strength, -dy * strength, 1).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
        }, linear: true, normal: true);

    /// <summary>継ぎ目なく繰り返すノイズ。</summary>
    public static float Tile(float u, float v, float freq, float seed)
    {
        u = Mathf.Repeat(u, 1); v = Mathf.Repeat(v, 1);
        float N(float x, float y) => Mathf.PerlinNoise(x * freq + seed, y * freq + seed * 1.7f);
        return Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1, v), u), Mathf.Lerp(N(u, v - 1), N(u - 1, v - 1), u), v);
    }
}