using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;

namespace Emby.Plugin.DoubanPlugin.Providers.ExternalId
{
    /// <summary>
    /// 豆瓣人物外部 ID。
    /// </summary>
    /// <remarks>
    /// Emby 的 <see cref="IExternalId"/> 没有 Jellyfin 的 <c>Type</c> 判别位，
    /// 同一个 Key 无法同时表达作品与人物两套外链模板，因此人物使用独立的 Key。
    /// </remarks>
    public class DoubanPersonExternalId : IExternalId
    {
        /// <inheritdoc />
        public string Name => BaseProvider.DoubanProviderName;

        /// <inheritdoc />
        public string Key => BaseProvider.DoubanPersonProviderId;

        /// <inheritdoc />
        public string UrlFormatString => "https://www.douban.com/personage/{0}/";

        /// <inheritdoc />
        public bool Supports(IHasProviderIds item) => item is Person;
    }
}
