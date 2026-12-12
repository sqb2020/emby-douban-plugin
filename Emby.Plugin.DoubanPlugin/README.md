# 豆瓣元数据插件（Emby 版）

[jellyfin-plugin-metashark](https://github.com/cxfksword/jellyfin-plugin-metashark) 的 **Emby 适配版**。
影片元数据以豆瓣为主源，缺失的剧集数据由 TMDB 补全，并兼容动漫命名格式。

> 与 Jellyfin 版共用同一份抓取层与数据模型源码（`Api/`、`Model/`、`Core/`），
> 差异与适配点详见 [`docs/Emby适配重写方案.md`](../docs/Emby适配重写方案.md)。

## 环境要求

| 项 | 要求 |
| --- | --- |
| Emby | **4.10.x**（targetAbi 4.10.0.0；4.9 亦可运行） |
| 运行时 | Emby 4.10 自带 .NET 8；4.9 为 .NET 6 |
| 构建 | .NET SDK 6.0+（`LangVersion` 设为 10.0，SDK 6 即可编译） |

## 安装

1. 下载 `emby-douban-plugin_1.0.0.zip`；
2. 解压到 Emby 的插件目录 `<emby 数据目录>/plugins/`，得到 `plugins/Emby.Plugin.DoubanPlugin.dll`；
3. 重启 Emby；
4. 进入 `控制台 -> 插件`，确认 **豆瓣元数据插件** 为 **Active** 状态。

> 安装包内只有 `Emby.Plugin.DoubanPlugin.dll`（依赖已由 ILRepack 合并进 dll），
> **不要**把 `bin/Release/net6.0` 下的 `MediaBrowser.*.dll` 等宿主程序集一起拷进去，否则会与 Emby 自带版本冲突。

## 使用

1. `控制台 -> 媒体库`，进入任一媒体库的配置页，在**元数据下载器**中勾选 **豆瓣元数据插件** 并排到第一位；
2. `控制台 -> 插件 -> 豆瓣元数据插件` 打开配置页，填写**豆瓣 Cookie**（可选，但强烈建议，见下）；
3. 影片库刷新元数据即可。

## 配置项说明

| 配置项 | 说明 |
| --- | --- |
| 豆瓣网站 Cookie | 未登录时豆瓣只返回有限信息，且更容易触发风控。配置页提供「检查登录状态」按钮 |
| 开启防封禁 | 开启后优先走 suggest 接口，减少对搜索页的访问，降低被封 IP 概率 |
| 海报使用大图 | 竖版海报使用豆瓣原图，清晰度更高但体积更大 |
| 豆瓣图片代理地址 | **部署在反代 / 容器 / 远程访问时必填**，填 Emby 对外可访问的地址（如 `https://emby.example.com`），否则图片与头像无法显示 |
| 启用 TMDB 相关项 | TMDB 用于补全剧集信息、分级、系列（合集）与部分图片，需要填写 TMDB API Key |

### 关于图片代理地址

Emby 4.10 没有 Jellyfin 的 `IHttpContextAccessor`，插件无法在运行时取到当前请求的 Host，
因此**对外地址需要手工配置**。未配置时插件会退回到服务器本地地址（`127.0.0.1:8096`），
服务端自取图片正常，但**远程客户端**上搜索结果缩略图与人物头像可能无法显示。

### 配置页打不开时

Emby 4.10 的前端会**缓存加载失败的配置页视图**。如果升级插件后配置页仍然打不开，
请按 `Ctrl+F5` 强制整页刷新（或在新标签页打开），即可重建视图。

同时注意：Emby 4.10 的插件配置页采用「HTML 片段 + 独立 JS 控制器」双资源机制，
本插件已按官方 Cinema Intros 插件的同款约定实现（页面 `doubanplugin` + 控制器 `doubanpluginjs`）。

## 定时任务

| 任务 | 说明 |
| --- | --- |
| 重新刮削失败的影片 | 重新刮削缺少豆瓣 ID 且没有主图的影片 |
| 扫描自动创建合集 | 依据 TMDB 合集信息自动创建 Emby 合集（需先开启「根据电影系列自动创建合集」） |

## 与 Jellyfin 版的功能差异

| 能力 | Jellyfin | Emby 4.10 | 说明 |
| --- | --- | --- | --- |
| 豆瓣搜索 / 元数据 / 图片 | 支持 | 支持 | 完全一致 |
| TMDB 补全剧集 / 分级 / 合集 | 支持 | 支持 | 完全一致 |
| 文件名解析（Anitomy + 命名库） | 支持 | 支持 | Emby 侧按 4.10 API 单独实现 |
| 豆瓣人物元数据 | 支持 | 支持 | 人物使用独立的 ProviderId `DoubanPersonID`（Emby 的 `IExternalId` 没有类型判别位） |
| 合集（BoxSet）搜索 | 支持 | 部分支持 | Emby 的 `BoxSet` 未实现 `IHasLookupInfo<BoxSetInfo>`，合集改为刷新时自动补全 |
| 影片 `CollectionName` 字段 | 支持 | 不支持 | Emby 无此字段，自动建组改按 TMDB 合集 ID（`TmdbCollection`）分组 |
| `HomePageUrl` 字段 | 支持 | 不支持 | Emby 无此字段，豆瓣外链改由 `IExternalId.UrlFormatString` 生成 |
| 图片代理自动取 Host | 支持 | 不支持 | 需手工配置「豆瓣图片代理地址」 |
| 配置热更新 Cookie | 支持 | 不支持 | Emby 的 `BasePlugin` 无 `ConfigurationChanged` 事件，改 Cookie 后需重启 Emby |

## 构建

```sh
dotnet build Emby.Plugin.DoubanPlugin/Emby.Plugin.DoubanPlugin.csproj -c Release
```

产物：`Emby.Plugin.DoubanPlugin/bin/Release/net6.0/Emby.Plugin.DoubanPlugin.dll`（已合并 TMDbLib / AngleSharp / RateLimiter / AnitomySharp / Newtonsoft.Json）。

> 注意：共享源码目录 `Jellyfin.Plugin.MetaShark/` 的工程目标是 `net9.0`，
> 用 .NET 6 SDK 构建整个解决方案会失败；只构建 Emby 工程即可。

## 免责声明

本项目代码仅用于学习交流编程技术，下载后请勿用于商业用途。
> ### 剧集目录名请勿使用「Season 1」这类名字
>
> 若剧集目录名为 `Season 1` / `S01` / `第一季`，目录名本身不含片名。
> 插件已做回退处理（自动改用上级目录名检索），但更推荐把媒体库根目录设为片名的上一级，
> 让 Emby 直接把片名目录识别为剧集。
>
> ### 图片不显示时
>
> 1. 确认插件配置里的「豆瓣图片代理地址」已填写为 Emby 对外可访问的地址；
> 2. 若条目上已有图片记录却仍不显示，先删除该条目的图片（`DELETE /emby/Items/{id}/Images/Primary`）再刷新，
>    以清掉早期失败（401/404）留下的脏记录。
> ### 豆瓣登录：扫码即可，无需手工复制 Cookie
>
> 配置页点击「用豆瓣 App 扫码登录」，用手机上的豆瓣 App 扫一下二维码并确认，
> 插件会**在服务端完成登录**并自动把 Cookie 写入配置，下方的 Cookie 输入框会同步显示。
>
> 实现要点：豆瓣网页登录已改为 accounts.douban.com 的单页应用，常规表单登录接口需要 App 端 apikey，
> 因此插件走其 `/j/mobile/login/qrlogin_code` + `qrlogin_status` 扫码登录接口（无需 apikey），
> 整条链路由服务端发起，Cookie 落在服务端，因此无需用户手工从浏览器复制。
>
> 仍保留手动 Cookie 输入框作为备选（如无豆瓣 App 时）。
>
> ### 升级插件后配置页无响应？
>
> Emby 前端会缓存插件的页面与脚本。升级插件后若配置页按钮点了没反应，
> 请按 `Ctrl+F5` 强制刷新页面（或新开标签页）以重建视图。
> ### 配置页说明
>
> 配置页分为「豆瓣」与「TMDB」两个页签：
>
> - **豆瓣**：扫码登录、Cookie（默认掩码，可点「显示」查看）、登录状态徽标，以及防封禁/大图/图片代理地址等抓取选项；
> - **TMDB**：TMDB 总开关、搜索、自动匹配、背景图/商标/分级/合集等启用项，以及 API Key、主机地址与代理设置。
>
> 扫描到 TMDB 收藏后若需要单集剧照与合集，请打开「启用 TMDB 元数据」并填写 API Key。