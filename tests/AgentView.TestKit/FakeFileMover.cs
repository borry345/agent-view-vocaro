using System;
using System.Collections.Generic;
using AgentView.Save;

namespace AgentView.TestKit;

/// <summary>IFileMover that throws queued exceptions first and then delegates to a real mover (TA14-3).</summary>
public sealed class FakeFileMover : IFileMover
{
    private readonly IFileMover _inner;
    private readonly Queue<Exception> _failures = new();

    /// <summary>Delegates successful moves to inner (default: the production FileMover).</summary>
    public FakeFileMover(IFileMover? inner = null)
    {
        _inner = inner ?? new FileMover();
    }

    /// <summary>Number of Move calls, failed or not.</summary>
    public int MoveCalls { get; private set; }

    /// <summary>Number of failures still queued.</summary>
    public int PendingFailures => _failures.Count;

    /// <summary>Queues an exception for the next Move call.</summary>
    public void EnqueueFailure(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        _failures.Enqueue(failure);
    }

    /// <summary>Throws the next queued failure, otherwise performs the move.</summary>
    public void Move(string source, string destination)
    {
        MoveCalls++;
        if (_failures.Count > 0)
        {
            throw _failures.Dequeue();
        }

        _inner.Move(source, destination);
    }
}
