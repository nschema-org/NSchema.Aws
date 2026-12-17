using System.Security.Cryptography;
using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace NSchema.Aws.Tests.Fixtures;

/// <summary>A real S3-compatible endpoint (Versity Gateway) in a container, with one bucket.</summary>
public sealed class S3Fixture : IAsyncLifetime
{
    private const ushort Port = 7070;

    private readonly string _accessKey = RandomNumberGenerator.GetHexString(20);
    private readonly string _secretKey = RandomNumberGenerator.GetHexString(40);
    private readonly IContainer _container;

    public S3Fixture()
    {
        _container = new ContainerBuilder("versity/versitygw:v1.12.0")
            .WithEnvironment("ROOT_ACCESS_KEY", _accessKey)
            .WithEnvironment("ROOT_SECRET_KEY", _secretKey)
            .WithTmpfsMount("/data")
            .WithCommand("posix", "/data")
            .WithPortBinding(Port, assignRandomHostPort: true)
            // Any HTTP answer means the gateway is serving; an anonymous request is refused, not unanswered.
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(Port).ForStatusCodeMatching(_ => true)))
            .Build();
    }

    public IAmazonS3 S3 { get; private set; } = null!;
    public string BucketName { get; } = $"nschema-test-{Guid.NewGuid():N}";

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        S3 = new AmazonS3Client(
            new BasicAWSCredentials(_accessKey, _secretKey),
            new AmazonS3Config
            {
                ServiceURL = $"http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}",
                ForcePathStyle = true,
                AuthenticationRegion = "us-east-1",
            });

        await S3.PutBucketAsync(BucketName);
    }

    public async ValueTask DisposeAsync()
    {
        S3.Dispose();
        await _container.DisposeAsync();
    }
}
