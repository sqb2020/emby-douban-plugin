using System;
using ILogManager = MediaBrowser.Model.Logging.ILogManager;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Plugin.DoubanPlugin.Api;
using Emby.Plugin.DoubanPlugin.Core;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin
{
    /// <summary>
    /// 自动创建合集管理器。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Jellyfin 通过 <c>IHostedService</c> 启动，Emby 没有对应机制，
    /// 这里改用 Emby 原生的 <see cref="IServerEntryPoint"/> 在服务启动时挂接媒体库变更事件。
    /// </para>
    /// <para>
    /// Emby 的影片没有 <c>CollectionName</c> 字段，因此改为按 TMDB 合集 ProviderId
    /// （<c>TmdbCollection</c>）分组，再通过 TMDB 查询合集名称。
    /// </para>
    /// </remarks>
    public class BoxSetManager : IServerEntryPoint
    {
        private const string TmdbCollectionProviderId = "TmdbCollection";

        private readonly ILibraryManager _libraryManager;
        private readonly ICollectionManager _collectionManager;
        private readonly TmdbApi _tmdbApi;
        private readonly Timer _timer;
        private readonly HashSet<string> _queuedTmdbCollection;
        private readonly ILogger<BoxSetManager> _logger;

        public BoxSetManager(ILogManager logManager, ILibraryManager libraryManager, ICollectionManager collectionManager)
        {
            var loggerFactory = new EmbyLoggerFactory(logManager);
            _libraryManager = libraryManager;
            _collectionManager = collectionManager;
            _tmdbApi = DoubanPluginApiProvider.GetTmdb(loggerFactory);
            _logger = loggerFactory.CreateLogger<BoxSetManager>();
            _timer = new Timer(_ => OnTimerElapsed(), null, Timeout.Infinite, Timeout.Infinite);
            _queuedTmdbCollection = new HashSet<string>();
        }

        /// <inheritdoc />
        public void Run()
        {
            _libraryManager.ItemUpdated += OnLibraryManagerItemUpdated;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _libraryManager.ItemUpdated -= OnLibraryManagerItemUpdated;
            _timer.Dispose();
            GC.SuppressFinalize(this);
        }

        public async Task ScanLibrary(IProgress<double> progress)
        {
            if (!(Plugin.Instance?.Configuration.EnableTmdbCollection ?? false))
            {
                _logger.LogInformation("插件配置中未打开自动创建合集功能");
                progress?.Report(100);
                return;
            }

            var boxSets = GetAllBoxSetsFromLibrary();
            var movieCollections = GetMoviesFromLibrary();

            _logger.LogInformation("共找到 {Count} 个合集信息", movieCollections.Count);
            int index = 0;
            foreach (var (collectionId, collectionMovies) in movieCollections)
            {
                progress?.Report(100.0 * index / movieCollections.Count);

                var collectionName = await ResolveCollectionNameAsync(collectionId).ConfigureAwait(false);
                if (string.IsNullOrEmpty(collectionName))
                {
                    index++;
                    continue;
                }

                var boxSet = boxSets.FirstOrDefault(b => b?.Name == collectionName);
                await AddMoviesToCollection(collectionMovies, collectionName, boxSet).ConfigureAwait(false);
                index++;
            }

            progress?.Report(100);
        }

        private async Task<string?> ResolveCollectionNameAsync(string collectionId)
        {
            if (!int.TryParse(collectionId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tmdbCollectionId)
                || tmdbCollectionId <= 0)
            {
                return null;
            }

            try
            {
                var collection = await _tmdbApi.GetCollectionAsync(tmdbCollectionId, null, null, CancellationToken.None).ConfigureAwait(false);
                return collection?.Name;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "获取 tmdb 合集信息失败：[CollectionId]", collectionId);
                return null;
            }
        }

        private async Task AddMoviesToCollection(IList<Movie> movies, string collectionName, BoxSet? boxSet)
        {
            if (movies.Count < 2)
            {
                // 只有一个影片时不自动创建合集
                return;
            }

            var movieIds = movies.Select(m => m.InternalId).ToArray();
            if (boxSet is null)
            {
                _logger.LogInformation("创建合集 [{CollectionName}]，添加电影：{MoviesNames}", collectionName, string.Join(", ", movies.Select(m => m.Name)));
                boxSet = await _collectionManager.CreateCollection(new CollectionCreationOptions
                {
                    Name = collectionName,
                }).ConfigureAwait(false);

                await _collectionManager.AddToCollection(boxSet.InternalId, movieIds).ConfigureAwait(false);

                // 等获取 boxset 元数据后再更新一次合集，用于修正刷新元数据后丢失关联电影的 BUG
                _queuedTmdbCollection.Add(GetCollectionIdOf(boxSet));
                _timer.Change(60000, Timeout.Infinite);
            }
            else
            {
                _logger.LogInformation("更新合集 [{CollectionName}]，添加电影：{MoviesNames}", collectionName, string.Join(", ", movies.Select(m => m.Name)));
                await _collectionManager.AddToCollection(boxSet.InternalId, movieIds).ConfigureAwait(false);
            }
        }

        private static string GetCollectionIdOf(BoxSet boxSet)
        {
            return boxSet.GetProviderId(MetadataProviders.TmdbCollection) ?? string.Empty;
        }

        private IReadOnlyCollection<BoxSet> GetAllBoxSetsFromLibrary()
        {
            return _libraryManager.QueryItemsCompat(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "BoxSet" },
                Recursive = true
            }).Select(b => b as BoxSet).Where(b => b != null).Cast<BoxSet>().ToList();
        }

        /// <summary>
        /// 按 TMDB 合集 ID 对媒体库中的影片分组。
        /// </summary>
        /// <returns>合集 ID 到影片列表的映射。</returns>
        public IDictionary<string, IList<Movie>> GetMoviesFromLibrary()
        {
            var collectionMoviesMap = new Dictionary<string, IList<Movie>>();

            foreach (var library in GetCollectionFolders())
            {
                // 判断当前媒体库是否是电影，并开启了豆瓣元数据插件
                var typeOptions = _libraryManager.GetLibraryOptions(library).TypeOptions;
                if (typeOptions.FirstOrDefault(x => x.Type == "Movie" && x.MetadataFetchers.Contains(Plugin.PluginName)) == null)
                {
                    continue;
                }

                var startIndex = 0;
                var pagesize = 1000;

                while (true)
                {
                    var movies = _libraryManager.QueryItemsCompat(new InternalItemsQuery
                    {
                        IncludeItemTypes = new[] { "Movie" },
                        IsVirtualItem = false,
                        OrderBy = new[] { ("SortName", SortOrder.Ascending) },
                        Parent = library,
                        StartIndex = startIndex,
                        Limit = pagesize,
                        Recursive = true,
                        HasAnyProviderId = new[] { TmdbCollectionProviderId }
                    }).Select(b => b as Movie).Where(m => m != null).Cast<Movie>().ToList();

                    foreach (var movie in movies)
                    {
                        var collectionId = movie.GetProviderId(MetadataProviders.TmdbCollection);
                        if (string.IsNullOrEmpty(collectionId))
                        {
                            continue;
                        }

                        if (collectionMoviesMap.TryGetValue(collectionId, out var movieList))
                        {
                            movieList.Add(movie);
                        }
                        else
                        {
                            collectionMoviesMap[collectionId] = new List<Movie>() { movie };
                        }
                    }

                    if (movies.Count < pagesize)
                    {
                        break;
                    }

                    startIndex += pagesize;
                }
            }

            return collectionMoviesMap;
        }

        private IEnumerable<BaseItem> GetCollectionFolders()
        {
            return _libraryManager.QueryItemsCompat(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { "CollectionFolder" },
                Parent = _libraryManager.RootFolder
            });
        }

        private void OnLibraryManagerItemUpdated(object sender, ItemChangeEventArgs e)
        {
            if (!(Plugin.Instance?.Configuration.EnableTmdbCollection ?? false))
            {
                return;
            }

            // 目前只支持电影
            if (e.Item is not Movie movie || e.Item.LocationType == LocationType.Virtual)
            {
                return;
            }

            var collectionId = movie.GetProviderId(MetadataProviders.TmdbCollection);
            if (string.IsNullOrEmpty(collectionId))
            {
                return;
            }

            // 判断 item 所在的媒体库是否是电影，并开启了豆瓣元数据插件
            var typeOptions = _libraryManager.GetLibraryOptions(movie).TypeOptions;
            if (typeOptions.FirstOrDefault(x => x.Type == "Movie" && x.MetadataFetchers.Contains(Plugin.PluginName)) == null)
            {
                return;
            }

            _queuedTmdbCollection.Add(collectionId);

            // 延迟 60 秒再处理，避免媒体库大更新期间频繁触发
            _timer.Change(60000, Timeout.Infinite);
        }

        private void OnTimerElapsed()
        {
            // 先停止定时器，直到下次更新
            _timer.Change(Timeout.Infinite, Timeout.Infinite);

            var tmdbCollectionIds = _queuedTmdbCollection.ToArray();
            _queuedTmdbCollection.Clear();

            // 定时器回调运行在线程池线程上，任何未捕获异常都会成为未处理异常并直接导致 Emby 进程退出，
            // 因此这里必须兜底捕获所有异常，仅记录日志而不向上抛出。
            try
            {
                var boxSets = GetAllBoxSetsFromLibrary();
                var movies = GetMoviesFromLibrary();
                foreach (var collectionId in tmdbCollectionIds)
                {
                    try
                    {
                        if (movies.TryGetValue(collectionId, out var collectionMovies))
                        {
                            var collectionName = ResolveCollectionNameAsync(collectionId).GetAwaiter().GetResult();
                            if (string.IsNullOrEmpty(collectionName))
                            {
                                continue;
                            }

                            var boxSet = boxSets.FirstOrDefault(b => b?.Name == collectionName);
                            AddMoviesToCollection(collectionMovies, collectionName, boxSet).GetAwaiter().GetResult();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "自动创建合集失败：[CollectionId]", collectionId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "自动创建合集定时任务执行失败");
            }
        }
    }
}