param(
    [string]$Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root 'Emby.Plugin.MetaShark\Emby.Plugin.MetaShark.csproj'
$outDir = Join-Path $root 'artifacts'
$stage = Join-Path $outDir 'stage\Emby.Plugin.MetaShark'

Write-Host '==> 构建 Release' -ForegroundColor Cyan
dotnet build $project -c Release -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw '构建失败' }

New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item (Join-Path $root 'Emby.Plugin.MetaShark\bin\Release\net6.0\Emby.Plugin.MetaShark.dll') $stage -Force

$meta = [ordered]@{
    category = 'Metadata'
    changelog = 'Emby 豆瓣元数据插件：豆瓣为主源，TMDB 补全；支持扫码登录与配置导入导出。'
    description = '豆瓣元数据插件：影片信息以豆瓣为主源，缺失的剧集数据由 TMDB 补全；支持豆瓣 App 扫码登录与配置导入导出。'
    guid = '3e0b7a42-9c15-4f8d-a6b2-71d9c4e85f30'
    name = 'MetaShark'
    overview = '豆瓣元数据插件（MetaShark for Emby）'
    owner = 'sqb_whu'
    targetAbi = '4.10.0.0'
    timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    version = $Version
}
$meta | ConvertTo-Json | Set-Content -Path (Join-Path $stage 'meta.json') -Encoding UTF8

$zip = Join-Path $outDir ("metashark_emby_{0}.zip" -f $Version)
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip

Write-Host ("==> 产物: {0}" -f $zip) -ForegroundColor Green