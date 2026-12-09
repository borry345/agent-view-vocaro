using System;

namespace AgentView.TestKit;

/// <summary>Thrown by JsonTreeAssert.Equal when two JSON trees differ; Message names the first differing path.</summary>
public sealed class JsonTreeAssertException : Exception
{
    /// <summary>Creates an exception without a message.</summary>
    public JsonTreeAssertException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public JsonTreeAssertException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and inner exception.</summary>
    public JsonTreeAssertException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
