using System;
using System.Collections.Generic;
using System.Globalization;
using Emby.Plugin.DoubanPlugin.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Emby.Plugin.DoubanPlugin;

/// <summary>
/// The main plugin.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Gets the provider name.
    /// </summary>
    public const string PluginName = "豆瓣元数据插件";

    /// <summary>
    /// 上游插件的旧名称，仅用于迁移旧媒体库中已保存的下载器名称。
    /// </summary>
    public const string LegacyPluginName = "MetaShark";

    /// <summary>
    /// Gets the provider id.
    /// </summary>
    /// <remarks>
    /// 该值是写入影片 ProviderIds 的键名，升级后不能更改，
    /// 否则已刮削的影片会丢失「元数据来源」标记。
    /// </remarks>
    public const string ProviderId = "DoubanPluginID";

    private readonly IServerApplicationHost _appHost;

    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="appHost">Instance of the <see cref="IServerApplicationHost"/> interface.</param>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="xmlSerializer">Instance of the <see cref="IXmlSerializer"/> interface.</param>
    public Plugin(IServerApplicationHost appHost, IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        _appHost = appHost;
        Instance = this;
    }

    /// <inheritdoc />
    public override string Name => "豆瓣元数据插件";

    /// <inheritdoc />
    public override string Description => "豆瓣为主源的 Emby 元数据插件，缺失的剧集数据由 TMDB 补全。支持豆瓣 App 扫码登录与配置导入导出。";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("3E0B7A42-9C15-4F8D-A6B2-71D9C4E85F30");

    /// <summary>
    /// Gets the current plugin instance.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = "doubanplugin",
                DisplayName = "豆瓣元数据插件",
                MenuIcon = "movie",
                MenuSection = "server",
                EnableInMainMenu = true,
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.douban.html", GetType().Namespace),
            },
            // Emby 4.10 的配置页控制器脚本需要单独注册一个页面项，名称为「页面名 + js」，
            // 客户端据此向 /web/ConfigurationPage?name=xxxjs 请求脚本。
            new PluginPageInfo
            {
                Name = "doubanpluginjs",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.douban.js", GetType().Namespace),
            },
        };
    }

    /// <summary>
    /// 获取服务器本地 API 地址（服务端自取图片时使用）。
    /// </summary>
    /// <returns>本地 API 根地址。</returns>
    public string GetLocalApiBaseUrl()
    {
        return _appHost.GetLocalApiUrl("127.0.0.1");
    }

    /// <summary>
    /// 获取客户端可访问的 API 根地址。
    /// </summary>
    /// <remarks>
    /// Emby 没有 Jellyfin 的 <c>IHttpContextAccessor</c>，无法直接取到当前请求的 Host，
    /// 因此优先使用用户在插件配置中填写的对外地址，未配置时回落到服务器本地地址。
    /// </remarks>
    /// <returns>API 根地址。</returns>
    public string GetApiBaseUrl()
    {
        var configured = Configuration?.DoubanImageProxyBaseUrl;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.TrimEnd('/');
        }

        return GetLocalApiBaseUrl();
    }
}
