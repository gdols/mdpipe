using MdPipe.Core.Models;

namespace MdPipe.Core.Interfaces;

/// <summary>
/// Where the converter learns what the worker may do. Asked each time a worker starts, so a change
/// in Options applies from the next batch.
/// </summary>
public interface IWorkerOptionsSource
{
    WorkerOptions Current { get; }
}

/// <summary>Always private. What the CLI uses, and anything that never offers Options.</summary>
public sealed class PrivateWorkerOptions : IWorkerOptionsSource
{
    public WorkerOptions Current => WorkerOptions.Private;
}
