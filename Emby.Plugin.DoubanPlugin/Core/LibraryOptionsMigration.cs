using System;
using System.Threading;
using ILogManager = MediaBrowser.Model.Logging.ILogManager;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin.Core
{
    /// <summary>
    /// 媒体库配置迁移：把旧插件名（MetaShark）替换为新名称（豆瓣元数据插件）。
    /// </summary>
    /// <remarks>
    /// 媒体库的「元数据下载器 / 图片下载器」按 <em>名称</em> 保存，
    /// 插件改名后旧名称会失效（表现为下载器被静默取消勾选），
    /// 因此插件启动时把旧名称改写为新名称。
    /// </remarks>
    public class LibraryOptionsMigration : IServerEntryPoint
    {
        private readonly ILogger<LibraryOptionsMigration> _logger;
        private readonly ILibraryManager _libraryManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="LibraryOptionsMigration"/> class.
        /// </summary>
        /// <param name="logManager">Instance of the <see cref="ILogManager"/> interface.</param>
        /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
        public LibraryOptionsMigration(ILogManager logManager, ILibraryManager libraryManager)
        {
            _logger = new EmbyLoggerFactory(logManager).CreateLogger<LibraryOptionsMigration>();
            _libraryManager = libraryManager;
        }

        /// <inheritdoc />
        public void Run()
        {
            // 启动早期媒体库可能尚未加载完毕，失败时重试几次
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    if (Migrate())
                    {
                        return;
                    }

                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("迁移媒体库配置失败（第 {0} 次）：{1}", attempt, ex.Message);

                    if (attempt < 3)
                    {
                        Thread.Sleep(2000);
                    }
                }
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 执行迁移。
        /// </summary>
        /// <returns>是否有媒体库配置被改写。</returns>
        private bool Migrate()
        {
            var legacy = Plugin.LegacyPluginName;
            var current = Plugin.PluginName;
            var changed = false;

            foreach (var folder in _libraryManager.GetVirtualFolders())
            {
                var options = folder.LibraryOptions;
                if (options?.TypeOptions == null)
                {
                    continue;
                }

                var libraryChanged = false;

                foreach (var typeOption in options.TypeOptions)
                {
                    libraryChanged |= Replace(typeOption.MetadataFetchers, legacy, current);
                    libraryChanged |= Replace(typeOption.MetadataFetcherOrder, legacy, current);
                    libraryChanged |= Replace(typeOption.ImageFetchers, legacy, current);
                    libraryChanged |= Replace(typeOption.ImageFetcherOrder, legacy, current);
                }

                if (libraryChanged && TryGetCollectionFolder(folder.ItemId, out var collectionFolder))
                {
                    collectionFolder.UpdateLibraryOptions(options);
                    changed = true;
                    _logger.LogInformation("媒体库「{0}」中的下载器名称已从 {1} 更新为 {2}", folder.Name, legacy, current);
                }
            }

            return changed;
        }

        /// <summary>
        /// 按媒体库 Id 取出对应的 <see cref="CollectionFolder"/>。
        /// </summary>
        /// <param name="itemId">媒体库 Id。</param>
        /// <param name="collectionFolder">取出的媒体库。</param>
        /// <returns>是否取到。</returns>
        private bool TryGetCollectionFolder(string itemId, out CollectionFolder collectionFolder)
        {
            collectionFolder = null!;

            if (string.IsNullOrEmpty(itemId) || !long.TryParse(itemId, out var id))
            {
                return false;
            }

            var item = _libraryManager.GetItemById(id) as CollectionFolder;
            if (item == null)
            {
                return false;
            }

            collectionFolder = item;
            return true;
        }

        /// <summary>
        /// 把数组中的旧名称替换为新名称。
        /// </summary>
        /// <param name="values">名称数组。</param>
        /// <param name="legacy">旧名称。</param>
        /// <param name="current">新名称。</param>
        /// <returns>是否有元素被替换。</returns>
        private static bool Replace(string[] values, string legacy, string current)
        {
            if (values == null)
            {
                return false;
            }

            var changed = false;

            for (var i = 0; i < values.Length; i++)
            {
                if (string.Equals(values[i], legacy, StringComparison.Ordinal))
                {
                    values[i] = current;
                    changed = true;
                }
            }

            return changed;
        }
    }
}
