namespace Relay.Core;

// New transports cannot change the in-memory or on-disk 8.x queue.
public sealed record TransferRequest(Uri Source, string Destination, string? ExpectedSha256,
                                     int Connections = 1, bool Resume = false,
                                     long FileBytesPerSecond = 0, RateBudget? QueueBudget = null,
                                     int Retries = 0, bool Split = false, string? CheckpointOrigin = null);
public enum TransferStage { Inspecting, Transferring, Checkpointed, Verifying, Completed }
public readonly record struct ProgressSnapshot(TransferStage Stage, long Bytes, long? Total);
public sealed record VerifiedFile(long Length, string Sha256);
public interface ITransferEngine
{
    Task<VerifiedFile> DownloadAsync(TransferRequest request, IProgress<ProgressSnapshot>? progress,
                                     CancellationToken cancellation);
}
