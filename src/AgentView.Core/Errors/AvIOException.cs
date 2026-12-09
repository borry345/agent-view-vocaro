using System.IO;
using System;

namespace AgentView.Core.Errors;

/// <summary>Wraps file I/O failures for callers; deliberately not derived from IOException (cause kept as inner exception).</summary>
public sealed class AvIOException : Exception
{
    /// <summary>Creates an exception without a message.</summary>
    public AvIOException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public AvIOException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and the original cause.</summary>
    public AvIOException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
