using System;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AgentView.Hook;

/// <summary>
/// M1 helper: args = mode path count tag lineBytes. Waits for one stdin line (start gate), then opens, writes once and
/// closes per line like the hook does. Modes: plan1 (production AppendWriter), handle-stream (FILE_APPEND_DATA handle
/// wrapped in FileStream, single Write), file-append (FileMode.Append, single Write).
/// </summary>
internal static class BenchProgram
{
    public static int Main(string[] args)
    {
        string mode = args[0];
        string path = args[1];
        int count = int.Parse(args[2], CultureInfo.InvariantCulture);
        string tag = args[3];
        int lineBytes = int.Parse(args[4], CultureInfo.InvariantCulture);
        Console.In.ReadLine();
        int failures = 0;
        for (int i = 0; i < count; i++)
        {
            byte[] line = Line(tag, i, lineBytes);
            bool ok = mode switch
            {
                "plan1" => AppendWriter.Append(path, line),
                "handle-stream" => HandleStream(path, line),
                "file-append" => FileAppend(path, line),
                _ => throw new ArgumentException("unknown mode " + mode),
            };
            if (!ok)
            {
                failures++;
            }
        }

        Console.Out.Write(failures.ToString(CultureInfo.InvariantCulture));
        return 0;
    }

    private static byte[] Line(string tag, int index, int lineBytes)
    {
        string head = "{\"p\":\"" + tag + "\",\"i\":" + index.ToString(CultureInfo.InvariantCulture) + ",\"pad\":\"";
        const string Tail = "\"}\n";
        int pad = Math.Max(0, lineBytes - head.Length - Tail.Length);
        return Encoding.UTF8.GetBytes(head + new string((char)('a' + (index % 26)), pad) + Tail);
    }

    private static bool HandleStream(string path, byte[] line)
    {
        try
        {
            SafeFileHandle handle = NativeMethods.CreateFile(
                path,
                NativeMethods.FileAppendData,
                NativeMethods.FileShareRead | NativeMethods.FileShareWrite | NativeMethods.FileShareDelete,
                IntPtr.Zero,
                NativeMethods.OpenAlways,
                NativeMethods.FileAttributeNormal,
                IntPtr.Zero);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return false;
            }

            using var stream = new FileStream(handle, FileAccess.Write, 1);
            stream.Write(line, 0, line.Length);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool FileAppend(string path, byte[] line)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 1);
            stream.Write(line, 0, line.Length);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
