using System;
using ILogManager = MediaBrowser.Model.Logging.ILogManager;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emby.Plugin.DoubanPlugin.Api;
using Emby.Plugin.DoubanPlugin.Core;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin.Providers
{
    /// <summary>
    /// 合集（BoxSet）元数据补全，由 TMDB 驱动。
    /// </summary>
    /// <remarks>
    /// Emby 的 <c>BoxSet</c> 未实现 <c>IHasLookupInfo&lt;BoxSetInfo&gt;</c>，
    /// 无法作为 <c>IRemoteMetadataProvider&lt;BoxSet, BoxSetInfo&gt;</c> 的类型参数，
    /// 因此这里改用 Emby 的 <see cref="ICustomMetadataProvider{TItemType}"/> 在刷新时补全合集信息。
    /// </remarks>
    public class BoxSetProvider : BaseProvider, ICustomMetadataProvider<BoxSet>
    {
        public BoxSetProvider(ILogManager logManager, IHttpClient httpClient, ILibraryManager libraryManager)
            : base(logManager, httpClient, libraryManager)
        {
        }

        /// <inheritdoc />
        public string Name => Plugin.PluginName;

        /// <inheritdoc />
        public async Task<ItemUpdateType> FetchAsync(MetadataResult<BoxSet> itemResult, MetadataRefreshOptions options, LibraryOptions libraryOptions, CancellationToken cancellationToken)
        {
            var boxSet = itemResult?.Item;
            if (boxSet == null || string.IsNullOrEmpty(boxSet.Name))
            {
                return ItemUpdateType.None;
            }

            var language = boxSet.GetPreferredMetadataLanguage();
            var tmdbId = Convert.ToInt32(boxSet.GetProviderId(MetadataProviders.Tmdb), CultureInfo.InvariantCulture);
            this.Log($"GetBoxSetMetadata of [name]: {boxSet.Name} [tmdbId]: {tmdbId} EnableTmdb: {config.EnableTmdb}");

            if (tmdbId <= 0)
            {
                var searchResults = await _tmdbApi.SearchCollectionAsync(boxSet.Name, language, cancellationToken).ConfigureAwait(false);
                if (searchResults != null && searchResults.Count > 0)
                {
                    tmdbId = searchResults.FirstOrDefault(x => x.Name == boxSet.Name)?.Id ?? searchResults[0].Id;
                }
            }

            if (tmdbId <= 0)
            {
                return ItemUpdateType.None;
            }

            var collection = await _tmdbApi.GetCollectionAsync(tmdbId, language, language, cancellationToken).ConfigureAwait(false);
            if (collection == null)
            {
                return ItemUpdateType.None;
            }

            boxSet.Name = collection.Name;
            boxSet.Overview = collection.Overview;
            boxSet.SetProviderId(MetadataProviders.Tmdb, collection.Id.ToString(CultureInfo.InvariantCulture));

            return ItemUpdateType.MetadataEdit;
        }
    }
}
