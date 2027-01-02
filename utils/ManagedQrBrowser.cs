using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace dy.net.utils;

internal static class ManagedQrBrowser
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private static string _directory;
    private static volatile bool _installing;
    private static volatile string _installError;
    private sealed record InstallProgress(string Stage, long DownloadedBytes = 0, long? TotalBytes = null);
    private static volatile InstallProgress _progress;

    public static bool Supported => _directory != null && OperatingSystem.IsLinux() &&
        RuntimeInformation.OSArchitecture == Architecture.X64 &&
        string.Equals(Appsettings.Configuration?["deploy"], "fn", StringComparison.OrdinalIgnoreCase);

    public static void Configure(string dataRoot)
    {
        if (!string.IsNullOrWhiteSpace(dataRoot))
            _directory = Path.Combine(Path.GetFullPath(dataRoot), "qr-browser");
    }

    private static string Executable => Path.Combine(_directory, "chrome-linux64", "chrome");
    public static bool Installed => Supported && File.Exists(Executable);
    public static object Status() => new
    {
        supported = Supported, installed = Installed, installing = _installing,
        error = _installError, progress = _progress
    };

    public static void StartInstall(string source)
    {
        RequireSupported();
        var (metadataUrl, downloadBase) = source switch
        {
            "mirror" => ("https://cdn.npmmirror.com/binaries/chrome-for-testing/last-known-good-versions.json",
                         "https://cdn.npmmirror.com/binaries/chrome-for-testing"),
            "official" => ("https://googlechromelabs.github.io/chrome-for-testing/last-known-good-versions.json",
                            "https://storage.googleapis.com/chrome-for-testing-public"),
            _ => throw new InvalidOperationException("请选择有效的 Chrome 下载线路。")
        };
        Enter();
        if (Installed)
        {
            Gate.Release();
            return;
        }
        _installError = null;
        _progress = new InstallProgress("connecting");
        _installing = true;
        _ = Task.Run(async () =>
        {
            try { await InstallAsync(metadataUrl, downloadBase); }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "安装扫码浏览器失败，来源 {Source}", source);
                _installError = ex switch
                {
                    OperationCanceledException => "下载或检查超时，可以换一条线路重试。",
                    HttpRequestException => "无法从所选线路下载 Chrome，可以换一条线路重试。",
                    IOException => "无法写入浏览器组件，请检查 NAS 存储空间和应用权限。",
                    _ => "Chrome 安装或试启动失败，请查看系统日志，检查 NAS 的浏览器依赖。"
                };
            }
            finally
            {
                _installing = false;
                Gate.Release();
            }
        });
    }

    private static async Task InstallAsync(string metadataUrl, string downloadBase)
    {
        var staging = _directory + ".installing";
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(8));
            var installToken = timeout.Token;
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);
            using var metadata = await Http.GetFromJsonAsync<JsonDocument>(metadataUrl, installToken);
            var version = metadata.RootElement.GetProperty("channels").GetProperty("Stable").GetProperty("version").GetString();
            if (!Regex.IsMatch(version ?? "", @"\A[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+\z"))
                throw new InvalidOperationException("Chrome 官方版本信息无效。");

            var url = $"{downloadBase}/{version}/linux64/chrome-linux64.zip";
            var archive = Path.Combine(staging, "chrome.zip");
            using (var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, installToken))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength;
                long downloaded = 0;
                _progress = new InstallProgress("downloading", downloaded, total);
                await using var input = await response.Content.ReadAsStreamAsync(installToken);
                await using var file = File.Create(archive);
                var buffer = new byte[128 * 1024];
                int count;
                while ((count = await input.ReadAsync(buffer.AsMemory(), installToken)) != 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, count), installToken);
                    downloaded += count;
                    _progress = new InstallProgress("downloading", downloaded, total);
                }
            }
            _progress = new InstallProgress("extracting");
            ZipFile.ExtractToDirectory(archive, staging);
            File.Delete(archive);
            installToken.ThrowIfCancellationRequested();
            var chromeDirectory = Path.Combine(staging, "chrome-linux64");
            var executable = Path.Combine(chromeDirectory, "chrome");
            var chmod = new ProcessStartInfo("/bin/chmod") { UseShellExecute = false };
            chmod.ArgumentList.Add("700");
            chmod.ArgumentList.Add(executable);
            chmod.ArgumentList.Add(Path.Combine(chromeDirectory, "chrome_crashpad_handler"));
            using (var process = Process.Start(chmod))
            {
                await process.WaitForExitAsync(installToken);
                if (process.ExitCode != 0) throw new InvalidOperationException("无法设置 Chrome 执行权限。");
            }
            _progress = new InstallProgress("checking");
            await using (var browser = await QrBrowserProvider.LaunchLocalAsync(executable, installToken))
            await using (var client = await CdpClient.ConnectAsync(browser.WebSocketUrl, installToken))
            {
                await client.SendAsync("Browser.getVersion", timeoutMs: 3000);
            }
            installToken.ThrowIfCancellationRequested();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
            Directory.Move(staging, _directory);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    public static void Remove()
    {
        RequireSupported();
        Enter();
        try
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
            var staging = _directory + ".installing";
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        finally { Gate.Release(); }
    }

    public static async Task<QrBrowserHandle> AcquireAsync(CancellationToken token)
    {
        Enter();
        try
        {
            if (!Installed) throw new InvalidOperationException("请先在抖音授权页安装扫码浏览器。");
            return await QrBrowserProvider.LaunchLocalAsync(Executable, token, () => Gate.Release());
        }
        catch
        {
            Gate.Release();
            throw;
        }
    }

    private static void RequireSupported()
    {
        if (!Supported) throw new InvalidOperationException("浏览器组件仅支持飞牛 x86_64 安装包。");
    }

    private static void Enter()
    {
        if (!Gate.Wait(0)) throw new InvalidOperationException("扫码浏览器正在使用或安装，请稍后再试。");
    }
}
