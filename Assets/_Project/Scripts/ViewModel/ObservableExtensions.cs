using System.Threading;
using R3;

namespace XmasNostr.ViewModel;

static class ObservableExtensions
{
    extension<T>(Observable<T> source)
    {
        /// <summary>画面のスレッドで作られたなら、以後の通知をそのスレッドへ移す。テストなど、無ければそのまま流す。</summary>
        public Observable<T> ObserveOnCurrentContext() =>
            SynchronizationContext.Current is { } context ? source.ObserveOn(context) : source;
    }
}
