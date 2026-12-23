using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace XmasNostr.View;

/// <summary>
/// Windows に入っているフォントから TMP のフォントを実行時に作る。
/// フォントファイルを同梱しないので再配布ライセンスの問題がなく、漢字も必要な分だけ描画される。
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class Fonts : MonoBehaviour
{
    static TMP_FontAsset main;

    public static TMP_FontAsset Main => main != null ? main : main = Create();

    void Awake()
    {
        foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include)) text.font = Main;
    }

    static TMP_FontAsset Create()
    {
        // (ファイル, TTC 内の番号)。先頭から見つかったものを主フォント、残りを代替にする
        (string, int)[] candidates = { ("YuGothB.ttc", 1), ("meiryob.ttc", 0), ("BIZ-UDGothicB.ttc", 0), ("segoeuib.ttf", 0), ("msyhbd.ttc", 0), ("malgunbd.ttf", 0), ("seguisym.ttf", 0), ("msgothic.ttc", 0) };
        TMP_FontAsset first = null;
        foreach (var (file, face) in candidates)
        {
            var asset = Load(file, face, GlyphRenderMode.SDFAA);
            if (asset == null) continue;
            if (first == null)
            {
                first = asset;
                first.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }
            else first.fallbackFontAssetTable.Add(asset);
        }
        if (first == null)
        {
            Debug.LogWarning("日本語フォントが見つかりません。既定フォントを使います。");
            return TMP_Settings.defaultFontAsset;
        }
        var emoji = Load("seguiemj.ttf", 0, GlyphRenderMode.COLOR);
        if (emoji != null) TMP_Settings.emojiFallbackTextAssets = new List<TMP_Asset> { emoji };
        return first;
    }

    static TMP_FontAsset Load(string file, int face, GlyphRenderMode mode)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file);
        if (!File.Exists(path)) return null;
        try
        {
            var asset = TMP_FontAsset.CreateFontAsset(path, face, mode == GlyphRenderMode.COLOR ? 64 : 52, mode == GlyphRenderMode.COLOR ? 2 : 6, mode, 2048, 2048);
            if (asset != null) asset.name = file;
            return asset;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"フォント {file} を読めません: {e.Message}");
            return null;
        }
    }
}