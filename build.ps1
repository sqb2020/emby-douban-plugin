param(
    [string]$Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root 'Emby.Plugin.DoubanPlugin\Emby.Plugin.DoubanPlugin.csproj'
$outDir = Join-Path $root 'artifacts'
$stage = Join-Path $outDir 'stage\Emby.Plugin.DoubanPlugin'

Write-Host '==> 构建 Release' -ForegroundColor Cyan
dotnet build $project -c Release -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw '构建失败' }

New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item (Join-Path $root 'Emby.Plugin.DoubanPlugin\bin\Release\net6.0\Emby.Plugin.DoubanPlugin.dll') $stage -Force

# 1.0.0.0 -> 1.0.0，用于发行版文件名
$shortVersion = if ($Version -match '^(.*)\.\d+$') { $Matches[1] } else { $Version }

# 压缩包内只放 dll（Emby 的 plugins 目录里插件就是一个 dll），不放 meta.json
$zip = Join-Path $outDir ("emby-douban-plugin_{0}.zip" -f $shortVersion)
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage 'Emby.Plugin.DoubanPlugin.dll') -DestinationPath $zip

Write-Host ("==> 产物: {0}" -f $zip) -ForegroundColor Green
Write-Host '    压缩包内只有 Emby.Plugin.DoubanPlugin.dll，解压到 Emby 的 plugins 目录即可。' -ForegroundColor DarkGray
