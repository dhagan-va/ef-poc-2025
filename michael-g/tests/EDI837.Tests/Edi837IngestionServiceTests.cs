using EDI837.Common.Enums;
using EDI837.Common.Models;
using EDI837.Common.Repositories;
using EDI837.Common.Services;
using EDI837.Services.Tests.Helpers;
using EdiFabric.Core.Model.Edi;
using Microsoft.Extensions.Logging;
using Moq;
using System.IO.Abstractions.TestingHelpers;
using System.Text;

namespace EDI837.Services.Tests;

[TestFixture]
public class Edi837IngestionServicesTests
{
    private static Edi837IngestionService CreateSystemUnderTest(
        IEdi837Repository repository,
        IEdiFabricService ediService
    )
        => new(
            repository,
            ediService,
            Mock.Of<ILogger<Edi837IngestionService>>()
        );

    public class When_invoking_service()
    {
        [Test]
        public async Task Then_should_fail_give_no_data()
        {
            // Arrange
            var invalidFile = new FileInfo(@"C:\BadPath\837.edi");
            var repo = Mock.Of<IEdi837Repository>();
            var ediService = Mock.Of<IEdiFabricService>();

            var candidate = new Edi837Candidate()
            {
                Name = "837.edi",
                Source = invalidFile.FullName,
                SourceSystem = SourceSystemCode.FileSystem,
                RawData = []
            };

            var service = CreateSystemUnderTest(
                repo,
                ediService
            );

            // Act
            var result = await service.IngestAsync(candidate, CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Errors[0], Does.Contain("No file data was found"));
                }
            );
        }

        [Test]
        public async Task Then_should_ingest_file_successfully()
        {
            // Arrange
            var file = new FileInfo(@"C:\test\837.edi"); // This is mocked by IFileSystem, does not need to exist
            var (isa, gs, tx) = Test837PBuilder.CreateValidTransaction(); // Generate test models for GS, ISA, and TS837P
            var expectedSummary = new ParseSummary(
                TransactionId: 1,
                IsDuplicateTransaction: false,
                InsertedClaimsCount: 1,
                DuplicateClaimsCount: 0,
                DuplicatePatientControlNumbers: []
            );
            var mappedTransaction = default(Edi837Transaction?);

            var repo = Mock.Of<IEdi837Repository>();
            Mock.Get(repo)
                .Setup(r => r.SaveTransactionAsync(It.IsAny<Edi837Transaction>(), It.IsAny<CancellationToken>()))
                .Callback<Edi837Transaction, CancellationToken>((t, _) => mappedTransaction = t)
                .ReturnsAsync(expectedSummary);

            var ediService = Mock.Of<IEdiFabricService>();
            Mock.Get(ediService)
                .Setup(svc => svc.ReadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([isa, gs, tx]);
            Mock.Get(ediService)
                .Setup(svc => svc.ValidateAsync(It.IsAny<EdiMessage>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Result.Success());

            var candidate = new Edi837Candidate()
            {
                Name = "837.edi",
                Source = file.FullName,
                SourceSystem = SourceSystemCode.FileSystem,
                RawData = Encoding.UTF8.GetBytes(Test837PBuilder.RawEdi)
            };

            var fileSystem = new MockFileSystem(
                new Dictionary<string, MockFileData>
                {
                    { file.FullName, new MockFileData(Test837PBuilder.RawEdi) }
                }
            );
            
            var service = CreateSystemUnderTest(
                repo,
                ediService
            );

            // Act
            var result = await service.IngestAsync(candidate, CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    var summaries = result.Value;
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(result.Exception, Is.Null);
                    Assert.That(summaries, Does.Contain(expectedSummary));
                    Assert.That(tx.ST.TransactionSetControlNumber_02, Is.EqualTo(mappedTransaction!.StControlNumber));
                    Assert.That(mappedTransaction.Claims, Has.Count.EqualTo(1));
                }
            );
        }
    }
}
