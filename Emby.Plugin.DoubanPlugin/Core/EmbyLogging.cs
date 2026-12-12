using System;
using ILogManager = MediaBrowser.Model.Logging.ILogManager;
using MediaBrowser.Model.Logging;
using Microsoft.Extensions.Logging;

namespace Emby.Plugin.DoubanPlugin.Core
{
    /// <summary>
    /// 把 Emby 的 <see cref="ILogManager"/> 适配成 <see cref="Microsoft.Extensions.Logging.ILoggerFactory"/>。
    /// </summary>
    /// <remarks>
    /// Emby 4.10 使用 SimpleInjector 作为依赖注入容器，它不会为**接口**做隐式注册，
    /// 因此插件构造函数不能直接声明 <c>Microsoft.Extensions.Logging.ILoggerFactory</c>。
    /// 而共享的抓取层（Api/）是 Jellyfin 与 Emby 共用的，仍使用 Microsoft.Extensions.Logging，
    /// 这里用适配器桥接，两端代码都无需改动。
    /// </remarks>
    internal sealed class EmbyLoggerFactory : Microsoft.Extensions.Logging.ILoggerFactory
    {
        private readonly ILogManager _logManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="EmbyLoggerFactory"/> class.
        /// </summary>
        /// <param name="logManager">Emby 的日志管理器。</param>
        public EmbyLoggerFactory(ILogManager logManager)
        {
            _logManager = logManager ?? throw new ArgumentNullException(nameof(logManager));
        }

        /// <inheritdoc />
        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName)
        {
            return new EmbyLogger(_logManager.GetLogger(categoryName ?? string.Empty));
        }

        /// <inheritdoc />
        public void AddProvider(Microsoft.Extensions.Logging.ILoggerProvider provider)
        {
            // Emby 的日志由宿主统一管理，插件不需要注册额外的 provider
        }

        /// <inheritdoc />
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>
    /// 把 Emby 的 <see cref="MediaBrowser.Model.Logging.ILogger"/> 适配成 Microsoft 的 ILogger。
    /// </summary>
    internal sealed class EmbyLogger : Microsoft.Extensions.Logging.ILogger
    {
        private readonly MediaBrowser.Model.Logging.ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="EmbyLogger"/> class.
        /// </summary>
        /// <param name="logger">Emby 的日志器。</param>
        public EmbyLogger(MediaBrowser.Model.Logging.ILogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc />
        public IDisposable BeginScope<TState>(TState state)
        {
            return NullScope.Instance;
        }

        /// <inheritdoc />
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel)
        {
            return true;
        }

        /// <inheritdoc />
        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (string.IsNullOrEmpty(message) && exception != null)
            {
                message = exception.ToString();
            }

            switch (logLevel)
            {
                case Microsoft.Extensions.Logging.LogLevel.Error:
                case Microsoft.Extensions.Logging.LogLevel.Critical:
                    if (exception != null)
                    {
                        _logger.ErrorException(message, exception);
                    }
                    else
                    {
                        _logger.Error(message);
                    }

                    break;
                case Microsoft.Extensions.Logging.LogLevel.Warning:
                    _logger.Warn(message);
                    break;
                case Microsoft.Extensions.Logging.LogLevel.Debug:
                case Microsoft.Extensions.Logging.LogLevel.Trace:
                    _logger.Debug(message);
                    break;
                default:
                    _logger.Info(message);
                    break;
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new NullScope();

            private NullScope()
            {
            }

            public void Dispose()
            {
                GC.SuppressFinalize(this);
            }
        }
    }
}
