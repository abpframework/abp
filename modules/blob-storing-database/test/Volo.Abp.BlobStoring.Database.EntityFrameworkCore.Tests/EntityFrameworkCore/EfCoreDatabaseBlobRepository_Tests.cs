using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace Volo.Abp.BlobStoring.Database.EntityFrameworkCore;

public class EfCoreDatabaseBlobRepository_Tests : BlobStoringDatabaseEntityFrameworkCoreTestBase
{
    private readonly IDatabaseBlobRepository _blobRepository;
    private readonly IDatabaseBlobContainerRepository _containerRepository;

    public EfCoreDatabaseBlobRepository_Tests()
    {
        _blobRepository = GetRequiredService<IDatabaseBlobRepository>();
        _containerRepository = GetRequiredService<IDatabaseBlobContainerRepository>();
    }

    [Fact]
    public async Task FindAsync_Should_Read_Asynchronously_On_Non_SqlServer_Databases()
    {
        var containerId = Guid.NewGuid();
        var content = new byte[] { 1, 2, 3 };

        await WithUnitOfWorkAsync(async () =>
        {
            await _containerRepository.InsertAsync(new DatabaseBlobContainer(containerId, "test-container"));
            await _blobRepository.InsertAsync(new DatabaseBlob(Guid.NewGuid(), containerId, "test-blob", content));
        });

        await WithUnitOfWorkAsync(async () =>
        {
            using (ReaderExecutionCapture.Begin(out var executions))
            {
                var blob = await _blobRepository.FindAsync(containerId, "test-blob");
                var missingBlob = await _blobRepository.FindAsync(containerId, "missing-blob");

                blob.ShouldNotBeNull();
                blob.Content.ShouldBe(content);
                missingBlob.ShouldBeNull();
                executions.Count.ShouldBe(2);
                executions.ShouldAllBe(isAsync => isAsync);
            }
        });
    }
}
