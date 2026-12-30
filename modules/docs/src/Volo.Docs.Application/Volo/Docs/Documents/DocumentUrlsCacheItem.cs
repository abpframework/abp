using System;
using System.Collections.Generic;

namespace Volo.Docs.Documents
{
    [Serializable]
    public class DocumentUrlsCacheItem
    {
        public const string CacheKey = "All";

        public List<string> Urls { get; set; }
    }
}
