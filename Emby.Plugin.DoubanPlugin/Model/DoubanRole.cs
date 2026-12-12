namespace Emby.Plugin.DoubanPlugin.Model
{
    /// <summary>
    /// 豆瓣演职员角色类型常量。
    /// </summary>
    /// <remarks>
    /// 豆瓣接口返回的 role 字段是字符串，宿主的 <c>PersonType</c> 在 Jellyfin 中是字符串常量类、
    /// 在 Emby 中是枚举，两端取值一致，因此单独定义常量，避免与宿主类型耦合。
    /// </remarks>
    public static class DoubanRole
    {
        /// <summary>导演。</summary>
        public const string Director = "Director";

        /// <summary>编剧。</summary>
        public const string Writer = "Writer";

        /// <summary>演员。</summary>
        public const string Actor = "Actor";
    }
}
