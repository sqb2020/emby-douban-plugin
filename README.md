# Emby 豆瓣元数据插件

> **本仓库 fork 自 [cxfksword/jellyfin-plugin-metashark](https://github.com/cxfksword/jellyfin-plugin-metashark)**，
> 在其基础上完成 **Emby 4.9 / 4.10 适配**，并新增扫码登录、配置迁移与配置页改版。
>
> 原作者与版权：cxfksword ｜ 本仓库改造作者：sqb_whu ｜ 许可：GPL-3.0（见 [LICENSE](LICENSE) 与 [NOTICE.md](NOTICE.md)）

## 这是什么

一个给 **Emby** 用的元数据插件：**影片信息以豆瓣为主源**，缺失的剧集数据（分集剧照、集数、简介等）
由 **TMDB** 补全，并兼容动漫命名格式。

## 功能

- **豆瓣元数据**：电影 / 剧集 / 季 / 单集的标题、简介、演职员、评分、类型、海报、剧照
- **TMDB 补全**：剧集信息、分级、合集系列，以及豆瓣缺失时的兜底匹配
- **豆瓣 App 扫码登录**：插件在服务端代为登录，扫码即完成，Cookie 自动写入配置，无需手工复制 Cookie
- **配置导出 / 导入**：把全部配置（含 Cookie）导出为 JSON，在另一台设备上直接导入，导入后立即生效、无需重启
- **动漫命名兼容**：基于 AnitomySharp 与 Emby 命名库解析文件名
- **图片代理**：带 Referer 代理豆瓣图床，规避防盗链
- **自动合集**：按 TMDB 系列信息自动在媒体库中创建合集
- **风控保护**：三级限流 + 抖音同款风控挑战页自动求解，降低被封 IP 概率

## 相对上游的改动

上游是 Jellyfin 插件，本仓库为它补齐了 Emby 侧的全部适配：

| # | 改动 | 说明 |
| --- | --- | --- |
| 1 | **DI 适配** | Emby 4.10 用 SimpleInjector，不做接口的隐式注册。原插件构造函数依赖 `ILoggerFactory` 会被直接拒绝创建。改用 Emby 的 `ILogManager` 加自写适配器桥接成 `Microsoft.Extensions.Logging` |
| 2 | **配置页重写** | Emby 4.10 的插件配置页是「HTML 片段 + 独立 JS 控制器」双资源机制，不能沿用 Jellyfin 的整页文档 |
| 3 | **图片代理路由** | 代理地址改为 Emby 的 `/emby/Plugins/DoubanPlugin/Image`，并标注 `[Unauthenticated]`（Emby 下载图片时不带令牌） |
| 4 | **前端 API 差异** | Emby 的 `ApiClient.ajax` 返回 Response 对象而非 JSON，且 ServiceStack 字段为 PascalCase，均已适配 |
| 5 | **命名库差异** | Emby 4.9 的命名库 API 与 Jellyfin 不同，`NameParser` 按 Emby 重写，季目录解析改为自实现 |
| 6 | **扫码登录**（新） | 走豆瓣 `/j/mobile/login/qrlogin_code` 与 `qrlogin_status` 接口，服务端代登录并自动写入 Cookie |
| 7 | **配置导出/导入**（新） | 新增 `ConfigImport` 接口，服务端合并配置并立即刷新 Cookie |
| 8 | **配置页 UI**（新） | 拆成「豆瓣 / TMDB / 配置备份」三个页签（自绘胶囊页签，跟随宿主明暗主题），Cookie 掩码显示加登录状态徽标 |
| 9 | **剧集目录名兜底** | 目录名形如 `Season 1` / `S01` / `第一季` 时改用上级目录名检索，避免匹配到无关作品 |
| 10 | **合集分组方式** | Emby 无 `CollectionName` 字段，改按 TMDB 合集 ID 分组 |
| 11 | **自包含** | 抓取层、模型、工具内联进本仓库，不再跨工程链接上游 Jellyfin 工程 |
| 12 | **品牌更名** | 插件显示名、配置页、导出文件名与导出内容统一为「豆瓣元数据插件 / emby-douban-plugin」；插件启动时自动把旧媒体库里保存的下载器名称（MetaShark）迁移为新名称，升级后无需重新勾选 |
| 13 | **全量改名** | 程序集与 dll 改为 `Emby.Plugin.DoubanPlugin`、API 路由改为 `/emby/Plugins/DoubanPlugin/*`、ProviderId 改为 `DoubanPluginID`、计划任务 Key 改为 `DoubanPlugin*`。**这是破坏性升级**：旧插件 dll 需删除，媒体库需重新添加并重新刮削（旧图片代理链接会失效） |

## 安装

> **Emby 4.10 没有「添加第三方插件仓库」的功能**（那是 Jellyfin 的仓库机制），本插件需要手动安装。

1. 从 [Releases](https://gitee.com/sqb_whu/emby-douban-plugin/releases) 下载 `emby-douban-plugin_1.0.0.zip`（压缩包内只有 `Emby.Plugin.DoubanPlugin.dll`）；
2. 把 `Emby.Plugin.DoubanPlugin.dll` 复制到 Emby 的插件目录 `<Emby 数据目录>/plugins/`
   （Windows 默认 `%ProgramData%\Emby Server\plugins\`）；
3. 重启 Emby；
4. `控制台 -> 插件` 确认 **豆瓣元数据插件** 为 Active；
5. `控制台 -> 媒体库` → 媒体库设置 → **元数据下载器**，勾选 **豆瓣元数据插件** 并置顶。

> 仓库根目录的 `manifest.json` 是 Jellyfin 仓库格式的插件元信息（名称、版本、下载地址、校验和），
> Emby 不会读取它，仅供第三方工具或自行部署仓库时使用。

> 安装包内只有 `Emby.Plugin.DoubanPlugin.dll`（依赖已通过 ILRepack 合并进 dll），无需拷贝宿主程序集。

## 使用

- **登录豆瓣**：插件配置页 → 「豆瓣」页签 → 「用豆瓣 App 扫码登录」→ 手机豆瓣 App 扫码确认。
- **换设备**：「配置备份」页签 → 导出配置 → 在新设备导入。
- **抓不到图**：在「豆瓣」页签填写「豆瓣图片代理地址」为 Emby 对外可访问的地址（反代 / 容器 / 远程访问时必填）。
- **要单集剧照与合集**：在「TMDB」页签打开总开关并填写 API Key。

> 升级插件后若配置页按钮无响应，按 `Ctrl+F5` 强制刷新——Emby 前端会缓存插件的页面与脚本。

## 环境要求

| 项 | 要求 |
| --- | --- |
| Emby | 4.9 / 4.10（targetAbi 4.10.0.0） |
| 运行时 | Emby 自带（4.10 为 .NET 8，4.9 为 .NET 6） |
| 构建 | .NET SDK 6.0+ |

## 构建

```powershell
./build.ps1
```

产物在 `artifacts/emby-douban-plugin_<版本>.zip`，压缩包内只有 `Emby.Plugin.DoubanPlugin.dll`。

## 目录结构

```
emby-douban-plugin/
├─ Emby.Plugin.DoubanPlugin/     # 插件工程（net6.0）
│  ├─ Api/                     # 豆瓣 / TMDB / 扫码登录客户端
│  ├─ Model/                   # 数据模型
│  ├─ Core/                    # 文件名解析、通用工具
│  ├─ Providers/               # 各类型元数据与图片 Provider
│  ├─ Controllers/             # 图片代理、扫码登录、配置导入
│  ├─ Configuration/           # 配置页 HTML 与 JS
│  └─ ScheduledTasks/          # 定时任务
└─ docs/                       # 适配方案与实施记录
```

## 致谢

- [cxfksword/jellyfin-plugin-metashark](https://github.com/cxfksword/jellyfin-plugin-metashark) —— 原项目
- [kookxiang/jellyfin-plugin-bangumi](https://github.com/kookxiang/jellyfin-plugin-bangumi) —— 双端插件结构参考
- [chu-shen/AnitomySharp](https://github.com/chu-shen/AnitomySharp) —— 动漫文件名解析

## 免责声明

本项目仅用于学习交流编程技术，下载后请勿用于商业用途。