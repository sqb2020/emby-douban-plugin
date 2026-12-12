using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Emby.Plugin.DoubanPlugin.Api;
using Emby.Plugin.DoubanPlugin.Core;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Services;

namespace Emby.Plugin.DoubanPlugin.Controllers
{
    /// <summary>
    /// 创建扫码登录会话的请求。
    /// </summary>
    [Route("/emby/Plugins/DoubanPlugin/DoubanQrLogin", "GET")]
    public class DoubanQrLoginRequest
    {
    }

    /// <summary>
    /// 查询扫码登录状态的请求。
    /// </summary>
    [Route("/emby/Plugins/DoubanPlugin/DoubanQrLoginStatus", "GET")]
    public class DoubanQrLoginStatusRequest
    {
        /// <summary>
        /// 会话标识。
        /// </summary>
        public string SessionId { get; set; } = string.Empty;
    }

    /// <summary>
    /// 获取二维码图片的请求。
    /// </summary>
    [Route("/emby/Plugins/DoubanPlugin/DoubanQrImage", "GET")]
    public class DoubanQrImageRequest
    {
        /// <summary>
        /// 会话标识。
        /// </summary>
        public string SessionId { get; set; } = string.Empty;
    }

    /// <summary>
    /// 扫码登录结果。
    /// </summary>
    public class DoubanQrLoginResult
    {
        /// <summary>
        /// 获取或设置会话标识。
        /// </summary>
        public string SessionId { get; set; } = string.Empty;

        /// <summary>
        /// 获取或设置状态：pending / scan / success / expired。
        /// </summary>
        public string State { get; set; } = "pending";

        /// <summary>
        /// 获取或设置提示信息。
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// 获取或设置登录后的豆瓣用户名。
        /// </summary>
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// 豆瓣扫码登录服务。
    /// </summary>
    /// <remarks>
    /// 全部由服务端发起，Cookie 落在服务端，用户只需用豆瓣 App 扫一下码即可完成登录，
    /// 无需手工从浏览器复制 Cookie。
    /// </remarks>
    public class DoubanQrLoginService : IService, IRequiresRequest
    {
        private static readonly ConcurrentDictionary<string, DoubanQrLoginSession> Sessions
            = new ConcurrentDictionary<string, DoubanQrLoginSession>();

        private readonly MediaBrowser.Model.Logging.ILogger _logger;
        private readonly Microsoft.Extensions.Logging.ILoggerFactory _loggerFactory;

        /// <summary>
        /// Gets or sets the request context.
        /// </summary>
        public IRequest Request { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="DoubanQrLoginService"/> class.
        /// </summary>
        /// <param name="logManager">Emby 日志管理器。</param>
        public DoubanQrLoginService(ILogManager logManager)
        {
            _logger = logManager.GetLogger("DoubanPlugin.DoubanQrLogin");
            _loggerFactory = new EmbyLoggerFactory(logManager);
        }

        /// <summary>
        /// 尝试取出会话。
        /// </summary>
        /// <param name="sessionId">会话标识。</param>
        /// <param name="session">会话。</param>
        /// <returns>存在时返回 true。</returns>
        internal static bool TryGetSession(string sessionId, out DoubanQrLoginSession? session)
        {
            return Sessions.TryGetValue(sessionId, out session);
        }

        /// <summary>
        /// 创建一个扫码登录会话。
        /// </summary>
        /// <param name="request">请求。</param>
        /// <returns>会话信息。</returns>
        public async Task<object> Get(DoubanQrLoginRequest request)
        {
            var session = new DoubanQrLoginSession();
            try
            {
                if (!await session.CreateAsync(CancellationToken.None).ConfigureAwait(false))
                {
                    session.Dispose();
                    return new DoubanQrLoginResult { State = "expired", Message = "获取豆瓣登录二维码失败，请稍后重试" };
                }

                var sessionId = Guid.NewGuid().ToString("N");
                Sessions[sessionId] = session;
                _logger.Info("Created douban qr login session " + sessionId);

                return new DoubanQrLoginResult
                {
                    SessionId = sessionId,
                    State = "pending",
                    Message = "请使用豆瓣 App 扫描二维码"
                };
            }
            catch (Exception ex)
            {
                session.Dispose();
                _logger.ErrorException("Failed to create douban qr login session", ex);
                return new DoubanQrLoginResult { State = "expired", Message = "获取豆瓣登录二维码失败：" + ex.Message };
            }
        }

        /// <summary>
        /// 轮询扫码登录状态。
        /// </summary>
        /// <param name="request">请求。</param>
        /// <returns>登录状态。</returns>
        public async Task<object> Get(DoubanQrLoginStatusRequest request)
        {
            if (string.IsNullOrEmpty(request?.SessionId) || !TryGetSession(request.SessionId, out var session) || session == null)
            {
                return new DoubanQrLoginResult { State = "expired", Message = "登录会话已失效，请重新获取二维码" };
            }

            try
            {
                var status = await session.PollAsync(CancellationToken.None).ConfigureAwait(false);

                if (string.Equals(status, "login", StringComparison.OrdinalIgnoreCase))
                {
                    var cookie = session.GetCookieString();
                    if (string.IsNullOrEmpty(cookie))
                    {
                        return new DoubanQrLoginResult { SessionId = request.SessionId, State = "scan", Message = "已扫码，等待登录确认" };
                    }

                    var name = SaveCookie(cookie);
                    RemoveSession(request.SessionId);
                    _logger.Info("Douban qr login succeeded for " + name);

                    return new DoubanQrLoginResult
                    {
                        SessionId = request.SessionId,
                        State = "success",
                        Message = "登录成功",
                        Name = name
                    };
                }

                if (string.Equals(status, "scan", StringComparison.OrdinalIgnoreCase))
                {
                    return new DoubanQrLoginResult { SessionId = request.SessionId, State = "scan", Message = "已扫码，等待在手机上确认" };
                }

                return new DoubanQrLoginResult { SessionId = request.SessionId, State = "pending", Message = "等待扫码" };
            }
            catch (Exception ex)
            {
                _logger.ErrorException("Failed to poll douban qr login status", ex);
                return new DoubanQrLoginResult { SessionId = request.SessionId, State = "expired", Message = "查询登录状态失败：" + ex.Message };
            }
        }

        /// <summary>
        /// 把登录得到的 Cookie 写入插件配置。
        /// </summary>
        /// <param name="cookie">Cookie 串。</param>
        /// <returns>豆瓣用户名，未知时返回空字符串。</returns>
        private string SaveCookie(string cookie)
        {
            var plugin = Plugin.Instance;
            if (plugin != null)
            {
                var configuration = plugin.Configuration;
                configuration.DoubanCookies = cookie;
                plugin.UpdateConfiguration(configuration);
            }

            // 让抓取层立即使用新的 Cookie
            var api = DoubanPluginApiProvider.GetDouban(_loggerFactory);
            api.RefreshCookie();

            var loginInfo = api.GetLoginInfoAsync(CancellationToken.None).GetAwaiter().GetResult();
            return loginInfo == null ? string.Empty : loginInfo.Name;
        }

        private static void RemoveSession(string sessionId)
        {
            if (Sessions.TryRemove(sessionId, out var session))
            {
                session.Dispose();
            }
        }
    }

    /// <summary>
    /// 二维码图片代理服务。
    /// </summary>
    [Unauthenticated]
    public class DoubanQrImageService : IService, IRequiresRequest
    {
        private readonly IHttpResultFactory _resultFactory;

        /// <summary>
        /// Gets or sets the request context.
        /// </summary>
        public IRequest Request { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="DoubanQrImageService"/> class.
        /// </summary>
        /// <param name="resultFactory">HTTP 结果工厂。</param>
        public DoubanQrImageService(IHttpResultFactory resultFactory)
        {
            _resultFactory = resultFactory;
        }

        /// <summary>
        /// 返回二维码图片。
        /// </summary>
        /// <param name="request">请求。</param>
        /// <returns>PNG 图片响应。</returns>
        public async Task<object> Get(DoubanQrImageRequest request)
        {
            var sessionId = request?.SessionId ?? string.Empty;
            if (string.IsNullOrEmpty(sessionId)
                || !DoubanQrLoginService.TryGetSession(sessionId, out var session)
                || session == null)
            {
                throw new ResourceNotFoundException();
            }

            var bytes = await session.GetQrImageAsync(CancellationToken.None).ConfigureAwait(false);
            if (bytes.Length == 0)
            {
                throw new ResourceNotFoundException();
            }

            return _resultFactory.GetResult(Request, new MemoryStream(bytes), "image/png", new Dictionary<string, string>());
        }
    }
}
