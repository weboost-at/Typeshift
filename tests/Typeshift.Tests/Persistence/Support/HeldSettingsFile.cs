namespace Typeshift.Tests.Persistence.Support;

// A settings file that a reader holds open, which Windows refuses to replace until the reader lets go
public sealed class HeldSettingsFile
{
    private volatile bool _held = true;

    public void LetGo() => _held = false;

    public void Move(string written, string path)
    {
        if (_held) throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");

        File.Move(written, path, overwrite: true);
    }
}
