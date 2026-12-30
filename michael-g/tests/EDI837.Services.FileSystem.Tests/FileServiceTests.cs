using EDI837.Services.File.Interfaces.Settings;
using EDI837.Services.File.Services;
using Microsoft.Extensions.Logging;
using Moq;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.Text;

namespace EDI837.Services.AWS.Tests;

[TestFixture]
public class FileServiceTests
{
    private static FileService CreateSystemUnderTest(
        IFileSettings settings,
        IFileSystem fileSystem
    )
        => new(
            settings,
            fileSystem,
            Mock.Of<ILogger<FileService>>()
        );

    public class When_invoking_service()
    {
        [Test]
        public async Task Then_should_fail_given_no_configured_source_directory()
        {
            // Arrange
            var settings = Mock.Of<IFileSettings>(
                s => s.IsEnabled == true
            );

            var fileSystem = new MockFileSystem(new ());

            var service = CreateSystemUnderTest(settings, fileSystem);

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    Assert.That(result.IsFailure, Is.True);
                    Assert.That(result.Errors[0], Does.Contain("The source directory could not be found or was not specified"));
                }
            );
        }

        [Test]
        public async Task Then_should_return_successfully_given_no_edi_file_found()
        {
            // Arrange
            var directory = new DirectoryInfo(@"C:\Test");
            var file = new FileInfo(Path.Combine(directory.FullName, "837.txt"));
            var fileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
                {
                    { file.FullName, new MockFileData("") }
                }
            );

            var settings = Mock.Of<IFileSettings>(
                s => s.IsEnabled == true
                    && s.SourceDirectory == directory
                    && s.BatchLimit == 1
            );

            var service = CreateSystemUnderTest(settings, fileSystem); ;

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

        [Test]
        public async Task Then_should_return_successfully_when_disabled()
        {
            // Arrange
            var directory = new DirectoryInfo(@"C:\Test");
            var file = new FileInfo(Path.Combine(directory.FullName, "837.edi"));
            var fileSystem = new MockFileSystem(
                new Dictionary<string, MockFileData>
                {
                    { file.FullName, new MockFileData("") }
                }
            );

            var settings = Mock.Of<IFileSettings>(
                s => s.IsEnabled == false
                    && s.SourceDirectory == directory
                    && s.BatchLimit == 1
            );

            var service = CreateSystemUnderTest(settings, fileSystem); ;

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

        [Test]
        public async Task Then_should_read_file_successfully()
        {
            // Arrange
            var directory = new DirectoryInfo(@"C:\Test");
            var file = new FileInfo(Path.Combine(directory.FullName, "837.edi"));
            var fileSystem = new MockFileSystem(
                new Dictionary<string, MockFileData>
                {
                    { file.FullName, new MockFileData("This is mock data") }
                }
            );

            var settings = Mock.Of<IFileSettings>(
                s => s.IsEnabled == true
                    && s.SourceDirectory == directory
                    && s.BatchLimit == 1
            );

            var service = CreateSystemUnderTest(settings, fileSystem); ;

            // Act
            var result = await service.GetNextBatchAsync(CancellationToken.None);

            // Assert
            Assert.Multiple(
                () =>
                {
                    var responseText = Encoding.UTF8.GetString(result.Value.First().RawData);
                    Assert.That(result.IsFailure, Is.False);
                    Assert.That(responseText, Is.EqualTo("This is mock data"));
                }
            );
        }
    }
}
