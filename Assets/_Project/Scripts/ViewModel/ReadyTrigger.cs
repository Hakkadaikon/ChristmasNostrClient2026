namespace XmasNostr.ViewModel;

/// <summary>相手の用意ができるたびに作動する引き金。用意ができる前のクリックも1回分は覚えておく。</summary>
public sealed class ReadyTrigger
{
    bool holding, waiting;

    /// <param name="pressed">このコマで押された（画面のボタンの上なら false を渡す）</param>
    /// <param name="held">いま押されている</param>
    /// <param name="ready">相手の用意ができている</param>
    public bool Update(bool pressed, bool held, bool ready)
    {
        holding = held && (holding || pressed);
        waiting |= pressed;
        if (!ready || !(waiting || holding)) return false;
        waiting = false;
        return true;
    }
}
