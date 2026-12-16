using Volo.Abp;
using Volo.Abp.ExceptionHandling;

namespace Volo.Docs
{
    public class ResourceNotFoundException : BusinessException, IHasHttpStatusCode
    {
        public string ResourceName { get; set; }

        public int HttpStatusCode => (int)System.Net.HttpStatusCode.NotFound;

        public ResourceNotFoundException(string resourceName)
        {
            ResourceName = resourceName;
        }
    }
}