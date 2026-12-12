using System;
using ILogManager = MediaBrowser.Model.Logging.ILogManager;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Emby.Plugin.DoubanPlugin.Core;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin.ScheduledTasks
{
    /// <summary>
    /// 扫描媒体库自动创建合集。
    /// </summary>
    public class AutoCreateCollectionTask : IScheduledTask
    {
        private readonly BoxSetManager _boxSetManager;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="AutoCreateCollectionTask"/> class.
        /// </summary>
        public AutoCreateCollectionTask(ILogManager logManager, ILibraryManager libraryManager, ICollectionManager collectionManager)
        {
            var loggerFactory = new EmbyLoggerFactory(logManager);
            _logger = loggerFactory.CreateLogger<AutoCreateCollectionTask>();
            _boxSetManager = new BoxSetManager(logManager, libraryManager, collectionManager);
        }

        /// <inheritdoc />
        // Key 沿用旧值，保持已有计划任务与触发器不被重建
        public string Key => "DoubanPluginAutoCreateCollection";

        /// <inheritdoc />
        public string Name => "扫描自动创建合集";

        /// <inheritdoc />
        public string Description => "扫描媒体库创建合集，需要先在配置中开启获取电影系列信息";

        /// <inheritdoc />
        public string Category => Plugin.PluginName;

        /// <inheritdoc />
        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            yield return new TaskTriggerInfo
            {
                Type = "DailyTrigger",
                TimeOfDayTicks = TimeSpan.FromHours(0).Ticks
            };
        }

        /// <inheritdoc />
        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            _logger.LogInformation("开始扫描媒体库自动创建合集...");
            await _boxSetManager.ScanLibrary(progress).ConfigureAwait(false);
            _logger.LogInformation("扫描媒体库自动创建合集执行完成");
        }
    }
}