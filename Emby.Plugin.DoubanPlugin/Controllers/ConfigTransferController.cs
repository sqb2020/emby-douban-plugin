using System;
using System.Collections.Generic;
using Emby.Plugin.DoubanPlugin.Api;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Services;
using Emby.Plugin.DoubanPlugin.Core;

namespace Emby.Plugin.DoubanPlugin.Controllers
{
    /// <summary>
    /// 配置导入请求（字段与插件配置一一对应）。
    /// </summary>
    [Route("/emby/Plugins/DoubanPlugin/ConfigImport", "POST")]
    public class ConfigImportRequest
    {
        /// <summary>豆瓣 Cookie。</summary>
        public string DoubanCookies { get; set; } = string.Empty;

        /// <summary>开启防封禁。</summary>
        public bool EnableDoubanAvoidRiskControl { get; set; }

        /// <summary>海报使用大图。</summary>
        public bool EnableDoubanLargePoster { get; set; }

        /// <summary>背景图使用原图。</summary>
        public bool EnableDoubanBackdropRaw { get; set; }

        /// <summary>豆瓣图片代理地址。</summary>
        public string DoubanImageProxyBaseUrl { get; set; } = string.Empty;

        /// <summary>启用 TMDB。</summary>
        public bool EnableTmdb { get; set; }

        /// <summary>显示 TMDB 搜索结果。</summary>
        public bool EnableTmdbSearch { get; set; }

        /// <summary>自动匹配 TMDB。</summary>
        public bool EnableTmdbMatch { get; set; }

        /// <summary>获取 TMDB 背景图。</summary>
        public bool EnableTmdbBackdrop { get; set; }

        /// <summary>获取 TMDB 商标。</summary>
        public bool EnableTmdbLogo { get; set; }

        /// <summary>获取 TMDB 分级信息。</summary>
        public bool EnableTmdbOfficialRating { get; set; }

        /// <summary>启用成人内容。</summary>
        public bool EnableTmdbAdult { get; set; }

        /// <summary>自动创建合集。</summary>
        public bool EnableTmdbCollection { get; set; }

        /// <summary>TMDB API Key。</summary>
        public string TmdbApiKey { get; set; } = string.Empty;

        /// <summary>TMDB 主机地址。</summary>
        public string TmdbHost { get; set; } = string.Empty;

        /// <summary>TMDB 代理类型。</summary>
        public string TmdbProxyType { get; set; } = string.Empty;

        /// <summary>TMDB 代理主机。</summary>
        public string TmdbProxyHost { get; set; } = string.Empty;

        /// <summary>TMDB 代理端口。</summary>
        public string TmdbProxyPort { get; set; } = string.Empty;
    }

    /// <summary>
    /// 配置导入结果。
    /// </summary>
    public class ConfigImportResult
    {
        /// <summary>是否成功。</summary>
        public bool Success { get; set; }

        /// <summary>提示信息。</summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// 配置导入服务。
    /// </summary>
    /// <remarks>
    /// 由服务端合并并保存配置，随后立即刷新抓取层的 Cookie，
    /// 使导入到另一台设备后无需重启 Emby 即可生效。
    /// </remarks>
    public class ConfigImportService : IService
    {
        private readonly MediaBrowser.Model.Logging.ILogger _logger;
        private readonly Microsoft.Extensions.Logging.ILoggerFactory _loggerFactory;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConfigImportService"/> class.
        /// </summary>
        /// <param name="logManager">Emby 日志管理器。</param>
        public ConfigImportService(ILogManager logManager)
        {
            _logger = logManager.GetLogger("DoubanPlugin.ConfigImport");
            _loggerFactory = new EmbyLoggerFactory(logManager);
        }

        /// <summary>
        /// 导入配置。
        /// </summary>
        /// <param name="request">配置内容。</param>
        /// <returns>导入结果。</returns>
        public object Post(ConfigImportRequest request)
        {
            if (request == null)
            {
                return new ConfigImportResult { Success = false, Message = "导入内容为空" };
            }

            var plugin = Plugin.Instance;
            if (plugin == null)
            {
                return new ConfigImportResult { Success = false, Message = "插件未初始化" };
            }

            var configuration = plugin.Configuration;
            configuration.DoubanCookies = request.DoubanCookies ?? string.Empty;
            configuration.EnableDoubanAvoidRiskControl = request.EnableDoubanAvoidRiskControl;
            configuration.EnableDoubanLargePoster = request.EnableDoubanLargePoster;
            configuration.EnableDoubanBackdropRaw = request.EnableDoubanBackdropRaw;
            configuration.DoubanImageProxyBaseUrl = request.DoubanImageProxyBaseUrl ?? string.Empty;
            configuration.EnableTmdb = request.EnableTmdb;
            configuration.EnableTmdbSearch = request.EnableTmdbSearch;
            configuration.EnableTmdbMatch = request.EnableTmdbMatch;
            configuration.EnableTmdbBackdrop = request.EnableTmdbBackdrop;
            configuration.EnableTmdbLogo = request.EnableTmdbLogo;
            configuration.EnableTmdbOfficialRating = request.EnableTmdbOfficialRating;
            configuration.EnableTmdbAdult = request.EnableTmdbAdult;
            configuration.EnableTmdbCollection = request.EnableTmdbCollection;
            configuration.TmdbApiKey = request.TmdbApiKey ?? string.Empty;
            configuration.TmdbHost = request.TmdbHost ?? string.Empty;
            configuration.TmdbProxyType = request.TmdbProxyType ?? string.Empty;
            configuration.TmdbProxyHost = request.TmdbProxyHost ?? string.Empty;
            configuration.TmdbProxyPort = request.TmdbProxyPort ?? string.Empty;

            plugin.UpdateConfiguration(configuration);

            // 让抓取层立即使用新的 Cookie，无需重启 Emby
            DoubanPluginApiProvider.GetDouban(_loggerFactory).RefreshCookie();

            _logger.Info("Plugin configuration imported");
            return new ConfigImportResult { Success = true, Message = "配置已导入并生效" };
        }
    }
}
