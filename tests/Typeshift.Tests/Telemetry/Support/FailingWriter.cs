using System.Text;

namespace Typeshift.Tests.Telemetry.Support;

// A console that is gone, as a closed pipe leaves it: every write after the lines it takes throws
public sealed class FailingWriter(int takes = 0) : TextWriter
{
    private int _writes;

    public int Writes => Volatile.Read(ref _writes);

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) => Take();

    public override void WriteLine(string? value) => Take();

    private void Take()
    {
        if (Interlocked.Increment(ref _writes) > takes) throw new IOException("The pipe is closed.");
    }
}
