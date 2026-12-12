using System;
using System.Text.RegularExpressions;

namespace Emby.Plugin.DoubanPlugin.Core
{
    /// <summary>
    /// 季目录名解析（Emby 版）。
    /// </summary>
    /// <remarks>
    /// Emby 自带的 <c>SeasonPathParser</c> 需要注入 <c>IFileSystem</c>，而 Emby 插件没有可靠的服务注册入口，
    /// 因此这里用等价的规则自行解析季目录名，支持 S01 / S1 / Season 1 / Season01 / Season_01 等常见写法。
    /// </remarks>
    public static class SeasonFolderParser
    {
        private static readonly Regex RegTrim = new Regex(@"^[\s._\-]+|[\s._\-]+$", RegexOptions.Compiled);
        private static readonly Regex RegSpecial = new Regex(@"^(?:specials?|sp|special\s*season)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegSeason = new Regex(@"^(?:s|season)[\s._\-]*(\d{1,3})$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// 从季目录名中解析季号。
        /// </summary>
        /// <param name="folderName">目录名。</param>
        /// <returns>季号，解析不出时返回 null。</returns>
        public static int? ParseSeasonNumber(string? folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName))
            {
                return null;
            }

            var name = RegTrim.Replace(folderName.Trim(), string.Empty);
            if (name.Length == 0)
            {
                return null;
            }

            if (RegSpecial.IsMatch(name))
            {
                // 特典季（Season 0）
                return 0;
            }

            var match = RegSeason.Match(name);
            if (match.Success
                && int.TryParse(match.Groups[1].Value, out var seasonNumber)
                && seasonNumber > 0)
            {
                return seasonNumber;
            }

            return null;
        }
    }
}
