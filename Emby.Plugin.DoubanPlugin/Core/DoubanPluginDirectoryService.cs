using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;

namespace Emby.Plugin.DoubanPlugin.Core
{
    /// <summary>
    /// 基于 System.IO 的 <see cref="IDirectoryService"/> 实现。
    /// </summary>
    /// <remarks>
    /// Emby 插件没有可靠的服务注册入口，直接依赖宿主注入 <c>IFileSystem</c> 存在风险，
    /// 因此这里自行实现目录访问，避免定时任务因依赖缺失而无法实例化。
    /// </remarks>
    public class DoubanPluginDirectoryService : IDirectoryService
    {
        private readonly Dictionary<string, object> _cache = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<long, BaseItem[]> _validChildren = new Dictionary<long, BaseItem[]>();
        private readonly HashSet<long> _taggedRefreshed = new HashSet<long>();

        public void AddOrUpdateCache(string key, object item)
        {
            lock (_cache)
            {
                _cache[key] = item;
            }
        }

        public bool TryGetFromCache<T>(string key, out T result) where T : class
        {
            lock (_cache)
            {
                if (_cache.TryGetValue(key, out var value) && value is T typed)
                {
                    result = typed;
                    return true;
                }
            }

            result = default!;
            return false;
        }

        public BaseItem[] GetCachedValidChildren(long id)
        {
            lock (_validChildren)
            {
                return _validChildren.TryGetValue(id, out var children) ? children : Array.Empty<BaseItem>();
            }
        }

        public void SetCachedValidChildren(long id, BaseItem[] children)
        {
            lock (_validChildren)
            {
                _validChildren[id] = children;
            }
        }

        public bool IsTaggedItemRefreshed(long id)
        {
            lock (_taggedRefreshed)
            {
                return _taggedRefreshed.Contains(id);
            }
        }

        public void MarkTaggedItemRefreshed(long id)
        {
            lock (_taggedRefreshed)
            {
                _taggedRefreshed.Add(id);
            }
        }

        public FileSystemMetadata GetFile(string path)
        {
            return GetFileSystemInfo(path, false);
        }

        public FileSystemMetadata GetFile(string directory, string filename, bool caseSensitive)
        {
            var path = Path.Combine(directory, filename);
            if (!caseSensitive && !File.Exists(path))
            {
                // 忽略大小写再试一次
                var match = Directory.Exists(directory)
                    ? Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                        .FirstOrDefault(p => string.Equals(Path.GetFileName(p), filename, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (match != null)
                {
                    path = match;
                }
            }

            return GetFileSystemInfo(path, false);
        }

        public List<string> GetFilePaths(string path)
        {
            return GetFilePaths(path, true);
        }

        public List<string> GetFilePaths(string path, bool clearCache)
        {
            var result = new List<string>();
            if (!Directory.Exists(path))
            {
                return result;
            }

            result.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly));
            result.AddRange(Directory.EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly));
            return result;
        }

        public List<FileSystemMetadata> GetFiles(string path)
        {
            var result = new List<FileSystemMetadata>();
            if (!Directory.Exists(path))
            {
                return result;
            }

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly))
            {
                result.Add(GetFileSystemInfo(file, false));
            }

            return result;
        }

        public FileSystemMetadata[] GetFileSystemEntries(string path)
        {
            return GetFileSystemEntries(path, true);
        }

        public FileSystemMetadata[] GetFileSystemEntries(string path, bool clearCache)
        {
            var result = new List<FileSystemMetadata>();
            if (!Directory.Exists(path))
            {
                return result.ToArray();
            }

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly))
            {
                result.Add(GetFileSystemInfo(file, false));
            }

            foreach (var dir in Directory.EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly))
            {
                result.Add(GetFileSystemInfo(dir, true));
            }

            return result.ToArray();
        }

        public FileSystemMetadata GetFileSystemInfo(string path, bool isDirectory)
        {
            var info = new FileSystemMetadata
            {
                Exists = false,
                FullName = path,
                Name = System.IO.Path.GetFileName(path),
                Extension = System.IO.Path.GetExtension(path),
                IsDirectory = isDirectory,
            };

            try
            {
                if (isDirectory)
                {
                    if (Directory.Exists(path))
                    {
                        info.Exists = true;
                        info.CreationTimeUtc = Directory.GetCreationTimeUtc(path);
                        info.LastWriteTimeUtc = Directory.GetLastWriteTimeUtc(path);
                    }
                }
                else
                {
                    if (File.Exists(path))
                    {
                        var fileInfo = new FileInfo(path);
                        info.Exists = true;
                        info.Length = fileInfo.Length;
                        info.CreationTimeUtc = fileInfo.CreationTimeUtc;
                        info.LastWriteTimeUtc = fileInfo.LastWriteTimeUtc;
                    }
                }
            }
            catch (Exception)
            {
                // 忽略文件系统异常，返回 Exists=false 的元数据
            }

            return info;
        }
    }
}
