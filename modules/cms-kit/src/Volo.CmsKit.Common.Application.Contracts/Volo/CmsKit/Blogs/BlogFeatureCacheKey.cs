using JetBrains.Annotations;
using System;
using Volo.Abp;

namespace Volo.CmsKit.Blogs;

public class BlogFeatureCacheKey
{
    public BlogFeatureCacheKey(Guid id, [NotNull] string featureName)
    {
        Id = id;
        FeatureName = Check.NotNullOrEmpty(featureName, nameof(featureName));
    }

    public Guid Id { get; set; }

    public string FeatureName { get; set; }

    public override string ToString()
    {
        // Not the key of earlier versions, which also cached the features of the blogs of other tenants.
        return $"BlogFeatureOfBlog_{Id}_{FeatureName}";
    }
}
