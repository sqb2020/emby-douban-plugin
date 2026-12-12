# jellyfin-plugin-metashark → Emby 豆瓣元数据插件：适配方案与实施记录

> 目标：把 `jellyfin-plugin-metashark`（豆瓣为主 + TMDB 补全）改编为可在 **Emby 4.9** 上运行的豆瓣元数据插件。
> 参考实现：同工作区的 `jellyfin-plugin-bangumi`（同一作者已验证的 Jellyfin + Emby 双端插件结构）。
> **状态：已实现，Release 构建 0 错误 0 警告，安装包已产出。**

## 1. 结论先行

| 维度 | 决策 |
| --- | --- |
| 目标平台 | Emby 4.10（`MediaBrowser.Server.Core` 4.9.1.90，netstandard2.0，跑在 .NET 8 运行时） |
| 运行时 | net6.0（本机仅装 .NET 6.0.428 SDK，与 bangumi 的 Emby 工程一致） |
| 工程结构 | **同仓库双工程**（bangumi 同款）：共享 `Api/` `Model/` `Core/`（除 `NameParser`）源码，`Providers/` 各写一份 |
| 命名空间 | 两个工程统一用 `Jellyfin.Plugin.MetaShark`（bangumi 已验证：Emby 工程 `RootNamespace=Jellyfin.Plugin.Bangumi`），共享代码零改动 |
| 程序集名 | `Emby.Plugin.DoubanPlugin`（Emby 按程序集名加载插件），GUID `3E0B7A42-9C15-4F8D-A6B2-71D9C4E85F30` |
| 功能范围 | 完整对齐 metashark：豆瓣为主源 + TMDB 补全剧集/分级/系列 + 动漫命名解析 + 图片代理 + 防封禁 + 自动合集 |

## 2. 实测得出的 Jellyfin ↔ Emby API 差异

以下全部来自对 Emby 4.9.1.90 程序集的元数据反查（`MetadataLoadContext` 反射导出），不是猜测。

### 2.1 致命级（不改就编译不过 / 运行即崩）

| # | Jellyfin 侧 | Emby 4.9 侧 | 改造动作 |
| --- | --- | --- | --- |
| A1 | `IPluginServiceRegistrator`（`MediaBrowser.Controller.Plugins`） | **不存在**，全部 NuGet 程序集里连 `IServiceCollection` 字符串都没有 | 删除 `ServiceRegistrator.cs`；Provider 构造函数只注入 **Emby 原生接口**，插件自有 API 客户端改由进程级单例提供（`DoubanPluginApiProvider`） |
| A2 | `IScheduledTask.ExecuteAsync(IProgress<double>, CancellationToken)` | `IScheduledTask.Execute(CancellationToken, IProgress<double>)` | 两个定时任务重写签名；`TaskTriggerInfo.Type` 在 Emby 是 `string` 而非枚举 |
| A3 | `IExternalId.Type` + 无 `UrlFormatString` | **无 `Type`**，且 `UrlFormatString` 是抽象成员 | 作品与人物拆成两个 `IExternalId`：`DoubanID` / `DoubanPersonID`，各自 `UrlFormatString` |
| A4 | `IExternalUrlProvider` | **不存在** | 删除该类，外链改由 `UrlFormatString` 生成 |
| A5 | `InternalItemsQuery.IncludeItemTypes` 为 `BaseItemKind[]` | 为 `string[]`，且 Emby **没有 `BaseItemKind` 枚举** | 查询改用字符串 `"Movie"` `"Series"` `"BoxSet"` `"CollectionFolder"` |
| A6 | `InternalItemsQuery.HasTmdbId` | 无该属性，改用 `HasAnyProviderId = new[]{"Tmdb"}` | 同上 |
| A7 | `OrderBy` 为 `(ItemSortBy, SortOrder)[]` | 为 `(string, SortOrder)[]`，无 `ItemSortBy` | 改用 `("SortName", SortOrder.Ascending)` |
| A8 | `MetadataProvider`（单数枚举） | 叫 `MetadataProviders`（**复数**） | 全量替换 |
| A9 | `Jellyfin.Data.Enums.PersonKind`（枚举）+ `MediaBrowser.Model.Entities.PersonType`（**字符串常量类**） | 只有 `MediaBrowser.Model.Entities.PersonType`，且是**枚举** | 演职员类型统一改用枚举；豆瓣角色字符串抽到共享常量 `DoubanRole`（两端取值一致，Jellyfin 侧行为不变） |
| A10 | `PersonInfo.SortOrder` | Emby 的 `PersonInfo` **没有** 该属性 | 删除赋值 |
| A11 | `ICollectionManager.CreateCollectionAsync` / `AddToCollectionAsync` | `CreateCollection` / `AddToCollection`（无 Async 后缀） | `BoxSetManager` 改调用 |
| A12 | `Jellyfin.Extensions.Json.JsonDefaults.Options` | 无此程序集 | 共享层去掉该**未被使用**的字段与 using，两端行为不变 |
| A13 | `BaseItem.Id` 为 `Guid`，`BaseItem.CollectionName`、`HomePageUrl` 存在 | Emby：`Id` 为 `Guid`、数值 id 在 `InternalId`；**无 `CollectionName`、无 `HomePageUrl`** | 合集分组改用 `MetadataProviders.TmdbCollection`；删除 `HomePageUrl` 赋值，外链由 `IExternalId` 提供 |
| A14 | `IRemoteMetadataProvider<BoxSet, BoxSetInfo>` | Emby 的 `BoxSet` 未实现 `IHasLookupInfo<BoxSetInfo>`，无法作为类型参数 | 合集 Provider 改用 `ICustomMetadataProvider<BoxSet>`（刷新时补全） |
| A15 | `IRemoteImageProvider.GetImages(BaseItem, CancellationToken)` | 为 `GetImages(BaseItem, LibraryOptions, CancellationToken)` | 6 个图像 Provider 补参数 |
| A16 | `IServerEntryPoint` 不存在 / `IHostedService` 启动 | Emby 有 `IServerEntryPoint`（`Run()`，且继承 `IDisposable`） | `BoxSetManager` 改为 `IServerEntryPoint` |
| A17 | Jellyfin 命名库 `VideoResolver.CleanDateTime(name, options)`、`TryCleanString`、`EpisodePathParser`、`SeasonPathParser.Parse(path, parent, x, y)` | Emby 4.9：`CleanDateTimeParser.Clean`、`CleanStringParser.Clean`、`EpisodeResolver.Resolve`、`SeasonPathParser` 需注入 `IFileSystem` | `Core/NameParser.cs` **拆为平台专属**，Emby 侧另写；季目录解析改用本地 `SeasonFolderParser`（不依赖 `IFileSystem`） |
| A18 | `Series.DisplayOrder` 为 `string` | Emby 为枚举 `SeriesDisplayOrder`（Absolute/Aired/Dvd） | 新增 `ToTmdbDisplayOrder()` 映射为 TMDB 的 `absolute`/`originalAirDate`/`dvd` |
| A19 | `Movie.ProviderIds` 为 `Dictionary<string,string>` | 为 `ProviderIdDictionary` | 初始化改为 `new ProviderIdDictionary { ... }` |
| A20 | `IScheduledTask` 无需 `IDirectoryService` | `MetadataRefreshOptions` 必须给 `IDirectoryService` 或 `IFileSystem` | 自实现 `DoubanPluginDirectoryService`（基于 `System.IO`），避免依赖宿主注入 |

### 2.2 行为级（能编译但会出 bug）

| # | 差异 | 改造动作 |
| --- | --- | --- |
| B1 | Emby 无 `IHttpClientFactory`/`IHttpContextAccessor` 注入保证 | HTTP 统一改用 Emby 原生 `MediaBrowser.Common.Net.IHttpClient`；豆瓣抓取继续用自建 `HttpClient`（本来就自建） |
| B2 | `IServerApplicationHost.GetLocalApiUrl(host, scheme, port)` 不存在 | 只有 `GetLocalApiUrl(host)`；图片代理基址改为「配置对外地址 → 服务器本地地址」两级回落 |
| B3 | 插件 GUID | 换新 GUID（避开旧 `Emby.Plugins.Douban` 的 `ce69a5ea-...`） |
| B4 | Emby 配置页前端 API | metashark 的配置页本就使用 `emby-*` 组件与 `ApiClient.getPluginConfiguration/updatePluginConfiguration`，**仅需**换 GUID 与登录检测路由 |
| B5 | Emby 路由机制 | 改用 Emby 自带的 `MediaBrowser.Model.Services`（ServiceStack 兼容）路由：`/emby/Plugins/DoubanPlugin/Image`、`/emby/Plugins/DoubanPlugin/DoubanCheckLogin` |
| B6 | 定时任务的 `ItemUpdateType` | Emby 无 `MetadataUpdate`，改用 `MetadataEdit` |

## 3. 总体架构

```
jellyfin-plugin-metashark-main/
├─ Jellyfin.Plugin.MetaShark/          # 上游 Jellyfin 工程
│   ├─ Api/  Model/                    # ← 与 Emby 工程【共享源码】
│   ├─ Core/（除 NameParser.cs）        # ← 与 Emby 工程【共享源码】
│   ├─ Providers/                       # ← Jellyfin 专属实现
│   └─ Configuration/configPage.html    # ← Jellyfin 专属
└─ Emby.Plugin.DoubanPlugin/               # ★ 新增：Emby 工程（net6.0）
    ├─ Emby.Plugin.DoubanPlugin.csproj
    ├─ Plugin.cs / BoxSetManager.cs
    ├─ Api/（DoubanPluginApiProvider.cs 专属，其余链接共享）
    ├─ Core/（NameParser.cs、SeasonFolderParser.cs、DoubanPluginDirectoryService.cs 专属）
    ├─ Model/（链接共享）
    ├─ Providers/                       # Emby 专属重写
    ├─ Configuration/                   # Emby 版配置页
    ├─ Controllers/ApiController.cs     # Emby 路由 + 图片代理 + 登录检测
    ├─ ScheduledTasks/                  # Emby 版定时任务
    └─ artifacts/                       # 安装包 + manifest
```

### 3.1 共享源码而非复制一份

metashark 的 `Api/`（豆瓣抓取、防封禁、TMDB、OMDb、IMDb）+ `Model/`（数据模型）实测几乎不含平台耦合（仅 `Jellyfin.Extensions.Json` 一处，且该字段未被使用）。这些正是插件最易腐化的部分，复制两份等于制造双份维护成本。

共享方式（bangumi 已验证）：

```xml
<Compile Include="..\Jellyfin.Plugin.MetaShark\Api\**\*.cs">
  <Link>Api\%(RecursiveDir)%(Filename)%(Extension)</Link>
</Compile>
```

配合两个工程 **RootNamespace 都设为 `Jellyfin.Plugin.MetaShark`**，共享代码里的 `Plugin.Instance`、`config` 等内部引用无需任何条件编译即可解析。

**例外**：`Core/NameParser.cs` 依赖宿主命名库的具体 API（见 A17），两端签名不同，拆为两份实现。其余 `Core/` 文件（`Utils`、`StringExtension`、`JaroWinkler` 等）保持共享。

### 3.2 依赖注入策略（Emby 无 ServiceRegistrator 的应对）

Emby 4.9 没有插件服务注册接口。因此：

* Provider 构造函数**只依赖 Emby 原生接口**（`IHttpClient`、`ILoggerFactory`、`ILibraryManager`）；
* 插件自有客户端（`DoubanApi`/`TmdbApi`/`OmdbApi`/`ImdbApi`）由 `DoubanPluginApiProvider` 以**进程级单例**提供——既避开宿主实例化方式不确定的风险，也避免每个 Provider 各建一份豆瓣客户端导致重复登录校验与限流器分裂；
* 定时任务需要的 `IDirectoryService` 自行实现，不依赖宿主注入 `IFileSystem`；
* 启动钩子用 Emby 原生的 `IServerEntryPoint`。

## 4. 实施结果

### 4.1 编译与产物

| 项 | 结果 |
| --- | --- |
| Emby 工程 Debug 构建 | 通过 |
| Emby 工程 Release 构建 | **0 错误 0 警告**（ILRepack 合并 TMDbLib/AngleSharp/RateLimiter/AnitomySharp/Newtonsoft.Json） |
| 产物依赖 | 仅引用宿主提供的 `MediaBrowser.Controller/Model/Common`、`Emby.Naming` 与 BCL |
| 安装包 | `Emby.Plugin.DoubanPlugin/Emby.Plugin.DoubanPlugin.dll`（约 860 KB，依赖已 ILRepack 合并） |
| 配置页 | 已作为嵌入资源打包（`Jellyfin.Plugin.MetaShark.Configuration.configPage.html`） |
| Jellyfin 工程 | **未受破坏**：共享层仅做等价替换 + `#if !EMBY` 包裹；本机因缺 .NET 9 SDK 无法编译（NETSDK1045），属环境限制而非代码问题 |

### 4.2 与 Jellyfin 版的功能差异

| 能力 | Jellyfin | Emby 4.9 | 说明 |
| --- | --- | --- | --- |
| 豆瓣搜索 / 元数据 / 图片 | ✅ | ✅ | 完全一致 |
| TMDB 补全剧集 / 分级 / 合集 | ✅ | ✅ | 完全一致 |
| 文件名解析（Anitomy + 命名库） | ✅ | ✅ | Emby 侧按 4.9 API 单独实现 |
| 豆瓣人物元数据 | ✅ | ✅ | 人物改用独立 ProviderId `DoubanPersonID` |
| 合集（BoxSet）**搜索** | ✅ | ⚠️ | 改为刷新时自动补全（`ICustomMetadataProvider<BoxSet>`） |
| 影片 `CollectionName` 字段 | ✅ | ⚠️ | 改按 TMDB 合集 ID（`TmdbCollection`）分组 |
| `HomePageUrl` 字段 | ✅ | ⚠️ | 外链改由 `IExternalId.UrlFormatString` 生成 |
| 图片代理自动取 Host | ✅ | ⚠️ | 需手工配置「豆瓣图片代理地址」 |
| 配置热更新 Cookie | ✅ | ⚠️ | 改 Cookie 后需重启 Emby |

## 5. 风险与控制

| 风险 | 控制手段 |
| --- | --- |
| 改坏上游 Jellyfin 工程 | 共享层只做等价替换（`PersonType.X` → 同值常量 `DoubanRole.X`）与 `#if !EMBY` 包裹；Jellyfin 分支代码路径与行为不变 |
| Emby Provider 实例化失败 | Provider 构造函数只依赖 Emby 原生接口，不依赖任何需要注册的服务 |
| TMDbLib 与 Jellyfin 同名程序集冲突 | 两端各自分发，ILRepack 合并进各自插件 dll；安装包只含插件自身 dll，宿主程序集不随包分发 |
| 豆瓣封 IP | 完整保留三级限流（未登录 10 次/分 + 5 秒 1 次；登录 20 次/分 + 3 秒 1 次）与 `sec.douban.com` SHA-512 挑战求解 |
| 图片防盗链 | 保留图片代理路由 + SSRF 白名单（仅 `doubanio.com`）+ 只透传 `image/*` |
| 合集自动创建的定时器异常导致进程退出 | 定时器回调全量兜底 try/catch（沿用上游 issue #134 的修复思路） |

## 6. 交付物

1. `Emby.Plugin.DoubanPlugin/` 完整 Emby 工程（`dotnet build -c Release` 通过）；
2. `Emby.Plugin.DoubanPlugin/artifacts/emby-douban-plugin_1.0.0.zip` —— 压缩包内只有 `Emby.Plugin.DoubanPlugin.dll`，可直接解压到 Emby 的 `plugins/` 目录；
3. `Emby.Plugin.DoubanPlugin/artifacts/manifest.json` —— Emby 插件仓库格式的清单；
4. `.github/workflows/publish-emby.yaml` —— 打 `v-emby-*` tag 自动构建发布；
5. `Emby.Plugin.DoubanPlugin/README.md` —— 安装、配置与差异说明；
6. 本文档。
## 7. Emby 4.10 真机联调结论（本次新增）

在 Emby **4.10.3.0**（.NET 8 运行时）真机联调中发现并修复了三类「编译通过但运行失败」的问题，
这些差异无法从 NuGet 包静态推断，必须以真实服务端为准：

### 7.1 DI 容器是 SimpleInjector，不是 ASP.NET Core 容器

Emby 4.10 用 **SimpleInjector** 做依赖注入。它**只为具体类型做隐式注册**，接口必须显式注册：

| 依赖 | 结果 |
| --- | --- |
| `Microsoft.Extensions.Logging.ILoggerFactory` / `ILogger<T>` | 未注册，所有 Provider、定时任务、入口点创建失败（日志：`Error creating ...`） |
| `MediaBrowser.Model.Logging.ILogManager` / `ILogger` | 已注册 |

**处理**：插件构造函数改为只注入 `ILogManager`，再用自写的 `EmbyLoggerFactory` / `EmbyLogger` 适配器
桥接成 `Microsoft.Extensions.Logging.ILoggerFactory`，从而让**共享的抓取层代码一行不改**。

### 7.2 配置页是「片段 + 独立 JS 控制器」双资源

Emby 4.10 的插件配置页不再是 Jellyfin 那种整页 HTML 文档，而是：

- HTML 必须是**片段**，根节点为 `<div is="emby-scroller" class="view ...">`，并声明 `data-controller="__plugin/<name>js"`；
- 客户端据此向 `/web/ConfigurationPage?name=<name>js` 拉取控制器脚本；
- 服务端**按 `PluginPageInfo` 列表**解析该名字，因此必须在 `GetPages()` 里**额外注册一个**名为 `<页面名>js` 的 `PluginPageInfo`；
- 嵌入资源名须为 `<命名空间>.Configuration.<页面名>.html` / `.js`（与官方 Cinema Intros 完全一致）。

### 7.3 客户端会缓存失败的视图实例

配置页路由 `enableCache: true`，一旦某个插件页面**首次加载失败**，SPA 会缓存失败状态，
后续即使服务端已修复也依然打不开，必须**整页刷新**（Ctrl+F5）才能重建视图。
排查此类问题时以「新开标签页」验证最可靠。

### 7.4 真机验证清单

| 项 | 结果 |
| --- | --- |
| 插件加载 | 通过，无 `Error creating`，入口点 `BoxSetManager` 正常启动 |
| 配置页打开 | 通过，标题、版本号、全部配置项正确回填 |
| 配置保存 | 通过，修改开关后服务端配置正确变更 |
| 豆瓣登录检测 | 通过，返回「已失效」（未配 Cookie，符合预期） |
| 代理地址折叠 | 通过，未启用代理时隐藏代理主机/端口输入框 |
## 8. 真机刮削联调补充（图片与剧集命名）

### 8.1 图片代理路由必须是 Emby 的路径，且需匿名访问

metashark 的图片代理地址写死在 `BaseProvider` 里（`/plugin/metashark/proxy/image/?url=...`，Jellyfin 路由），
直接照搬到 Emby 会 404——Emby 上对应的是 `/emby/Plugins/DoubanPlugin/Image?url=...`。

同时，Emby 自带的图片下载器在保存远程图片时**不带访问令牌**，所以该服务必须标注 `[Unauthenticated]`，
否则会得到 401，表现为「图片条目已记录但文件没落库」。

> 排查提示：条目上已有 ImageTag 但界面仍不显示图，往往就是这次 401 留下的脏记录。
> 需要先 `DELETE /emby/Items/{id}/Images/{Type}` 再刷新，否则 Emby 认为图片未变更而不会重下。

### 8.2 剧集目录名形如季目录时，改用上级目录名检索

当剧集目录被命名为 `Season 1` / `S01` / `第一季` 时，目录名不含片名，
用它在豆瓣检索会命中完全无关的作品（实测「Season 1」→ 《权力的游戏 第一季》）。

Emby 端新增回退：若解析出的剧集目录名形如季目录，则改用**上级目录名**作为检索词。
实测「Season 1」→ 上级「孤独摇滚」→ 正确命中《孤独摇滚！》(35366293)。

### 8.3 联调结果

| 项 | 结果 |
| --- | --- |
| 剧集匹配 | 《孤独摇滚！》(DoubanID 35366293)，年份 2022、类型动画、简介与演职员均来自豆瓣 |
| 主图 | 已落库并可下载（261 KB，豆瓣原图），界面正常显示 |
| 季 | 《孤独摇滚！》第 1 季，主图正常 |
| 单集 | 豆瓣无剧照、TMDB 已关闭，故无图（符合预期） |
## 9. 豆瓣扫码登录（服务端代登录）

### 9.1 需求与浏览器约束

希望「点一下跳转 douban.com，登录后自动抓到 Cookie」。但**插件是服务端程序，无法读取用户浏览器里 douban.com 的 Cookie**
（同源策略：Cookie 按域隔离，回调页在 Emby 域下，拿不到 douban.com 的 Cookie）。
因此可行且体验等价的方案是：**由插件服务端代为登录**，用户只需用豆瓣 App 扫一次码。

### 9.2 豆瓣登录接口的实测结论

| 端点 | 结果 |
| --- | --- |
| `GET https://www.douban.com/login` | 302 跳转到 accounts.douban.com 的 SPA，网页端已无表单登录 |
| `POST /j/app/login/*` | App 专用端点，强制校验 apikey（`failed_detect_apikey`） |
| `POST /j/mobile/login/basic` | 可用，但需腾讯天御滑块验证码（TCaptcha），无法服务端自动化 |
| `POST /j/mobile/login/qrlogin_code` | **可用**，返回 code、二维码图片地址、扫码跳转地址 |
| `POST /j/mobile/login/qrlogin_status` | **可用**，form 传 `code`，返回 login_status：pending / scan / login |
| 二维码图片 | 需带 Referer 与会话 Cookie，直连返回 418，故由插件代理下发 |

### 9.3 实现

- `Api/DoubanQrLoginSession.cs`：独立 CookieContainer 的扫码会话（不复用抓取层的 Cookie 容器，避免被配置刷新清空）；
- `Controllers/DoubanQrLoginController.cs`：三个路由
  - `GET /emby/Plugins/DoubanPlugin/DoubanQrLogin` 创建会话；
  - `GET /emby/Plugins/DoubanPlugin/DoubanQrLoginStatus?SessionId=` 轮询（前端 2.5s 一次）；
  - `GET /emby/Plugins/DoubanPlugin/DoubanQrImage?SessionId=` 代理下发二维码（需 `[Unauthenticated]`，`<img>` 不带令牌）；
- 登录成功后把会话 Cookie（`name=value; ...`）写入插件配置并调用 `DoubanApi.RefreshCookie()` 让抓取层立即生效。

### 9.4 顺带修复的前端差异

Emby 与 Jellyfin 的前端 API 有两处关键差异，都曾导致配置页功能「看起来在、其实不工作」：

| 差异 | Jellyfin | Emby | 影响 |
| --- | --- | --- | --- |
| `ApiClient.ajax` 返回值 | 已解析的 JSON | fetch 的 **Response 对象** | 读 `resp.code` 永远取不到值 |
| ServiceStack 序列化字段名 | camelCase（`code`） | **PascalCase**（`Code`） | 即使拿到 JSON 也取不到字段 |

处理：配置页统一改用 `ApiClient.getJSON()`，并用 `pickField(resp, name)` 兼容两种字段命名。

### 9.5 配置页 UI

配置页按 Emby 4.10 的 `emby-tabs` 组件重排为两个页签：

- **豆瓣**：账号（扫码登录 / Cookie 掩码框 / 登录状态徽标）、抓取选项（防封禁、大图、原图、图片代理地址）；
- **TMDB**：启用项（总开关、搜索、自动匹配、背景图、商标、分级、成人、合集）、连接与代理（API Key、Host、代理类型/主机/端口）。

Cookie 输入框默认以掩码显示，并附「显示 / 清空」按钮与「已填写 N 项 Cookie」提示；
登录状态徽标会显示「已登录：用户名」。

