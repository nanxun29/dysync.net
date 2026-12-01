namespace dy.net.Tests.TestInfrastructure;

internal sealed class TemporaryDirectory : IDisposable
{
    public TemporaryDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dysync-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose() => DeleteDirectory(Path);

    internal static void DeleteDirectory(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            // SQLite pools retain file handles after clients are disposed on Windows.
            if (OperatingSystem.IsWindows()) Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                return;
            }
            catch (IOException) when (OperatingSystem.IsWindows() && attempt < 4)
            {
                // Release abandoned client copies without hiding cleanup failures.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Thread.Sleep(100);
            }
        }
    }
}
