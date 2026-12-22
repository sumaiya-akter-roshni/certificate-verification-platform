using CertVerify.Application.BulkUploads;

namespace CertVerify.Application.Tests.BulkUploads;

/// <summary>A batch of no rows would never finish an import, so a wrong setting stops the API when it starts.</summary>
public class ImportSettingsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10_001)]
    public void A_batch_holds_at_least_one_row_and_at_most_a_whole_file(int batchSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImportSettings(batchSize));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ImportSettings.DefaultBatchSize)]
    [InlineData(10_000)]
    public void A_batch_from_one_row_to_a_whole_file_is_taken(int batchSize)
    {
        Assert.Equal(batchSize, new ImportSettings(batchSize).BatchSize);
    }
}
