using System;
using Emby.Plugin.DoubanPlugin.Api;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin.Api
{
    /// <summary>
    /// 插件 API 客户端的进程内共享容器。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Emby 插件没有可靠的服务注册入口（4.9 中不存在 <c>IPluginServiceRegistrator</c>），
    /// 宿主对 Provider 的实例化方式不完全可控。
    /// </para>
    /// <para>
    /// 这里把豆瓣/TMDB/OMDb/IMDb 客户端收敛到进程级单例：
    /// 一是避免 Provider 构造函数依赖插件自有类型，降低宿主实例化失败的风险；
    /// 二是避免每个 Provider 各建一份豆瓣客户端，导致重复的登录校验与限流器。
    /// </para>
    /// </remarks>
    public static class DoubanPluginApiProvider
    {
        private static readonly object Lock = new object();

        private static DoubanApi? _douban;
        private static TmdbApi? _tmdb;
        private static OmdbApi? _omdb;
        private static ImdbApi? _imdb;

        /// <summary>
        /// 获取豆瓣客户端。
        /// </summary>
        /// <param name="loggerFactory">日志工厂。</param>
        /// <returns>豆瓣客户端。</returns>
        public static DoubanApi GetDouban(ILoggerFactory loggerFactory)
        {
            lock (Lock)
            {
                return _douban ??= new DoubanApi(loggerFactory);
            }
        }

        /// <summary>
        /// 获取 TMDB 客户端。
        /// </summary>
        /// <param name="loggerFactory">日志工厂。</param>
        /// <returns>TMDB 客户端。</returns>
        public static TmdbApi GetTmdb(ILoggerFactory loggerFactory)
        {
            lock (Lock)
            {
                return _tmdb ??= new TmdbApi(loggerFactory);
            }
        }

        /// <summary>
        /// 获取 OMDb 客户端。
        /// </summary>
        /// <param name="loggerFactory">日志工厂。</param>
        /// <returns>OMDb 客户端。</returns>
        public static OmdbApi GetOmdb(ILoggerFactory loggerFactory)
        {
            lock (Lock)
            {
                return _omdb ??= new OmdbApi(loggerFactory);
            }
        }

        /// <summary>
        /// 获取 IMDb 客户端。
        /// </summary>
        /// <param name="loggerFactory">日志工厂。</param>
        /// <returns>IMDb 客户端。</returns>
        public static ImdbApi GetImdb(ILoggerFactory loggerFactory)
        {
            lock (Lock)
            {
                return _imdb ??= new ImdbApi(loggerFactory);
            }
        }
    }
}
