using System.Collections.Generic;
using UnityEngine;
using YooAsset;

namespace Launcher
{
    /// <summary>
    /// 远端资源地址查询服务，把包裹内的文件名映射为候选下载地址。
    /// </summary>
    public class HostRemoteService : IRemoteService
    {
        private readonly string _primaryUrl;
        private readonly string _fallbackUrl;

        public HostRemoteService(string primaryUrl, string fallbackUrl)
        {
            _primaryUrl = primaryUrl.TrimEnd('/');
            _fallbackUrl = string.IsNullOrEmpty(fallbackUrl) ? string.Empty : fallbackUrl.TrimEnd('/');
        }

        public IReadOnlyList<string> GetRemoteUrls(string fileName)
        {
            var urls = new List<string>(2) { $"{_primaryUrl}/{fileName}" };

            if (string.IsNullOrEmpty(_fallbackUrl) == false)
                urls.Add($"{_fallbackUrl}/{fileName}");

            return urls;
        }
    }
}
