using System.Text;

namespace Typeshift.Tests.Telemetry.Support;

// A console that is gone, as a closed pipe leaves it: every write throws
public sealed class FailingWriter : TextWriter
{
    private int _writes;

    public int Writes => Volatile.Read(ref _writes);

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) => Fail();

    public override void WriteLine(string? value) => Fail();

    private void Fail()
    {
        Interlocked.Increment(ref _writes);
        throw new IOException("The pipe is closed.");
    }
}
