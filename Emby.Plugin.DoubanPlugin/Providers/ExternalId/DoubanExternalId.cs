using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;

namespace Emby.Plugin.DoubanPlugin.Providers.ExternalId
{
    /// <summary>
    /// 豆瓣作品外部 ID。
    /// </summary>
    public class DoubanExternalId : IExternalId
    {
        /// <inheritdoc />
        public string Name => BaseProvider.DoubanProviderName;

        /// <inheritdoc />
        public string Key => BaseProvider.DoubanProviderId;

        /// <inheritdoc />
        public string UrlFormatString => "https://movie.douban.com/subject/{0}/";

        /// <inheritdoc />
        public bool Supports(IHasProviderIds item)
        {
            return item is Movie || item is Series || item is Season;
        }
    }
}
