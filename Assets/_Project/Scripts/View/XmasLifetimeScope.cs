using System;
using System.IO;
using MessagePipe;
using Microsoft.Extensions.Logging;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using XmasNostr.Model.Nostr;
using XmasNostr.Model.Settings;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using XmasNostr.ViewModel;
using ZLogger;
using ZLogger.Unity;

namespace XmasNostr.View;

/// <summary>Model → ViewModel → View を組み立てる唯一の場所。</summary>
public sealed class XmasLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        var dataDir = CaptureDriver.OutputDirectory ?? Application.persistentDataPath;

        // ログ
        var factory = LoggerFactory.Create(x =>
        {
            x.SetMinimumLevel(LogLevel.Information);
            x.AddZLoggerUnityDebug();
            x.AddZLoggerFile(Path.Combine(dataDir, "client.log"));
        });
        builder.Register<ILoggerFactory>(_ => factory, Lifetime.Singleton);
        builder.Register(typeof(Logger<>), Lifetime.Singleton).As(typeof(ILogger<>));

        // メッセージ
        var options = builder.RegisterMessagePipe();
        builder.RegisterMessageBroker<PostBlownAway>(options);
        builder.RegisterMessageBroker<PunchMilestone>(options);

        // Model
        builder.RegisterInstance(TimeProvider.System);
        builder.Register<INostrTimelineService, NostrTimelineService>(Lifetime.Singleton);
        builder.Register<ISettingsStore>(r => new SettingsStore(Path.Combine(dataDir, "settings.bin"), r.Resolve<ILogger<SettingsStore>>()), Lifetime.Singleton);

        // ViewModel
        builder.Register<SettingsViewModel>(Lifetime.Singleton);
        builder.Register<KaratekaViewModel>(Lifetime.Singleton);
        builder.Register<AttackViewModel>(Lifetime.Singleton);
        builder.Register<TimelineViewModel>(Lifetime.Singleton);
        builder.Register<RelayStatusViewModel>(Lifetime.Singleton);
        builder.Register<SnowmanGuideViewModel>(Lifetime.Singleton);

        // View
        builder.Register<AvatarCache>(Lifetime.Singleton);
        builder.RegisterComponentInHierarchy<Sfx>();
        builder.RegisterComponentInHierarchy<TimelineView>();
        builder.RegisterComponentInHierarchy<SnowballThrower>();
        builder.RegisterComponentInHierarchy<KaratekaView>();
        builder.RegisterComponentInHierarchy<DrunkardView>();
        builder.RegisterComponentInHierarchy<SnowmanView>();
        builder.RegisterComponentInHierarchy<SnowfallView>();
        builder.RegisterComponentInHierarchy<HudView>();
        builder.RegisterComponentInHierarchy<CaptureDriver>();
        builder.RegisterBuildCallback(r => r.Resolve<INostrTimelineService>().Start());
        builder.RegisterDisposeCallback(_ => factory.Dispose());
    }
}