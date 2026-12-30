using EDI837.Services.Interfaces.Settings;
using Microsoft.Extensions.Logging;
using Moq;

namespace EDI837.Services.Tests;

[TestFixture]
public class EdiFabricServiceTests
{
    private static EdiFabricService CreateSystemUnderTest(
        IEdiFabricSettings? settings = null
    )
        => new(
            settings ?? Mock.Of<IEdiFabricSettings>(),
            Mock.Of<ILogger<EdiFabricService>>()
        );

    public class When_invoking_service()
    {
        [Test]
        public void Then_should_fail_when_invalid_license()
        {
            // Arrange
            var invalidKey = "123912391283458234123";
            var service = CreateSystemUnderTest(
                Mock.Of<IEdiFabricSettings>(efs => efs.LicenseKey == invalidKey)
            );

            // Act
            var result = service.LoadLicense();

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Exception, Is.Not.Null);
                }
            );
        }

        [Test]
        public void Then_should_fail_when_missing_license()
        {
            // Arrange
            var emptyKey = "";
            var service = CreateSystemUnderTest(
                Mock.Of<IEdiFabricSettings>(efs => efs.LicenseKey == emptyKey)
            );

            // Act
            var result = service.LoadLicense();

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Exception, Is.Null);
                    Assert.That(result.Errors, Does.Contain("There was no configured EdiFabric license key found"));
                }
            );
        }
    }
}
