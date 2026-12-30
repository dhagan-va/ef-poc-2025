using Amazon.S3;
using Amazon.S3.Model;
using EDI837.Services.AWS.Interfaces.Factories;
using EDI837.Services.AWS.Interfaces.Settings;
using EDI837.Services.AWS.Services;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using System.Text;

namespace EDI837.Services.AWS.Tests;

[TestFixture]
public class AwsServiceTests
{
    private static AwsService CreateSystemUnderTest(
        IAwsClientFactory clientFactory,
        IAwsSettings settings
    )
        => new(
            clientFactory,
            settings,
            Mock.Of<ILogger<AwsService>>()
        );

    public class When_invoking_service()
    {
        [Test]
        public async Task Then_should_fail_given_no_credentials()
        {
            // Arrange 
            var fakeContent = "Sample EDI 837 payload";
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(fakeContent));

            var clientFactory = Mock.Of<IAwsClientFactory>();
            Mock.Get(clientFactory)
                .Setup(cf => cf.CreateClient())
                .Returns((IAmazonS3?)null);

            var settings = Mock.Of<IAwsSettings>(
                s => s.ServiceUri == new Uri("http://localhost:5000")
                    && s.IsEnabled == true
                    && s.BucketName == "my-bucket"
            );

            var service = CreateSystemUnderTest(clientFactory, settings);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Errors[0], Does.Contain("An AWS client could not be created"));
                }
            );
        }

        [Test]
        public async Task Then_should_return_successfully_given_no_file_found()
        {
            var bucketName = "my-bucket";

            var client = Mock.Of<IAmazonS3>();
            Mock.Get(client)
                .Setup(c => c.ListObjectsV2Async(
                    It.IsAny<ListObjectsV2Request>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    new ListObjectsV2Response
                    {
                        S3Objects = [],
                        HttpStatusCode = System.Net.HttpStatusCode.OK
                    }
                );

            var clientFactory = Mock.Of<IAwsClientFactory>();
            Mock.Get(clientFactory)
                .Setup(cf => cf.CreateClient())
                .Returns(client);

            var settings = Mock.Of<IAwsSettings>(
                s => s.ServiceUri == new Uri("http://localhost:5000")
                    && s.IsEnabled == true
                    && s.BucketName == bucketName
                    && s.BatchLimit == 10
            );

            var service = CreateSystemUnderTest(clientFactory, settings);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(result.Value, Is.Empty);
                    Mock.Get(client).Verify(
                        c => c.GetObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                        Times.Never
                    );
                }
            );
        }

        [Test]
        public async Task Then_should_return_successfully_when_disabled()
        {
            var bucketName = "my-bucket";

            var client = Mock.Of<IAmazonS3>();

            var clientFactory = Mock.Of<IAwsClientFactory>();
            Mock.Get(clientFactory)
                .Setup(cf => cf.CreateClient())
                .Returns(client);

            var settings = Mock.Of<IAwsSettings>(
                s => s.ServiceUri == new Uri("http://localhost:5000")
                    && s.IsEnabled == false
                    && s.BucketName == bucketName
                    && s.BatchLimit == 10
            );

            var service = CreateSystemUnderTest(clientFactory, settings);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(result.Value, Is.Empty);
                    Mock.Get(client).Verify(
                        c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()),
                        Times.Never
                    );
                }
            );
        }

        [Test]
        public async Task Then_should_read_file_successfully()
        {
            var keyName = "837.edi";
            var bucketName = "my-bucket";
            var fakeContent = "Sample EDI 837 payload";
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(fakeContent));

            var client = Mock.Of<IAmazonS3>();
            Mock.Get(client)
                .Setup(c => c.ListObjectsV2Async(
                    It.IsAny<ListObjectsV2Request>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    new ListObjectsV2Response
                    {
                        S3Objects = [Mock.Of<S3Object>(obj => obj.Key == keyName && obj.BucketName == bucketName)],
                        HttpStatusCode = System.Net.HttpStatusCode.OK
                    }
                );
            Mock.Get(client)
                .Setup(c => c.GetObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    Mock.Of<GetObjectResponse>(
                        r => r.BucketName == bucketName
                            && r.Key == keyName
                            && r.ResponseStream == stream
                    )
                );

            var clientFactory = Mock.Of<IAwsClientFactory>();
            Mock.Get(clientFactory)
                .Setup(cf => cf.CreateClient())
                .Returns(client);

            var settings = Mock.Of<IAwsSettings>(
                s => s.ServiceUri == new Uri("http://localhost:5000")
                    && s.IsEnabled == true
                    && s.BucketName == bucketName
                    && s.BatchLimit == 10
            );

            var service = CreateSystemUnderTest(clientFactory, settings);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    var responseText = Encoding.UTF8.GetString(result.Value.First().RawData);
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(responseText, Is.EqualTo(fakeContent));
                }
            );
        }

        [Test]
        public async Task Then_should_return_successfully_given_no_edi_file_found()
        {
            var keyName = "837.txt";
            var bucketName = "my-bucket";
            var fakeContent = "Sample Other file";
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(fakeContent));

            var client = Mock.Of<IAmazonS3>();
            Mock.Get(client)
                .Setup(c => c.ListObjectsV2Async(
                    It.IsAny<ListObjectsV2Request>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    new ListObjectsV2Response
                    {
                        S3Objects = [Mock.Of<S3Object>(obj => obj.Key == keyName && obj.BucketName == bucketName)],
                        HttpStatusCode = System.Net.HttpStatusCode.OK
                    }
                );
            Mock.Get(client)
                .Setup(c => c.GetObjectAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    Mock.Of<GetObjectResponse>(
                        r => r.BucketName == bucketName
                            && r.Key == keyName
                            && r.ResponseStream == stream
                    )
                );

            var clientFactory = Mock.Of<IAwsClientFactory>();
            Mock.Get(clientFactory)
                .Setup(cf => cf.CreateClient())
                .Returns(client);

            var settings = Mock.Of<IAwsSettings>(
                s => s.ServiceUri == new Uri("http://localhost:5000")
                    && s.IsEnabled == true
                    && s.BucketName == bucketName
                    && s.BatchLimit == 10
            );

            var service = CreateSystemUnderTest(clientFactory, settings);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(result.Value, Is.Empty);
                }
            );
        }
    }
}
