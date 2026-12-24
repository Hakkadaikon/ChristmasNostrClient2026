using System;

namespace XmasNostr.ViewModel;

/// <summary>押した瞬間に1回、押し続けている間は一定の間隔（秒）で繰り返す引き金。</summary>
public sealed class RepeatTrigger(float interval)
{
    bool holding;
    float wait;

    /// <param name="pressed">このコマで押された（画面のボタンの上なら false を渡す）</param>
    /// <param name="held">いま押されている</param>
    /// <param name="deltaTime">前のコマからの秒数</param>
    /// <returns>このコマで作動するなら true</returns>
    public bool Update(bool pressed, bool held, float deltaTime)
    {
        holding = held && (holding || pressed);
        if (pressed)
        {
            wait = interval;
            return true;
        }
        if (!holding || (wait -= deltaTime) > 0) return false;
        wait = Math.Max(wait + interval, interval * 0.5f); // 画面が固まっても、溜まった分をまとめて出さない
        return true;
    }
}
