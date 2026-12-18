using System.Diagnostics;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Zapret2Launcher.Services;

public sealed record CheckResult(string Target, bool Ok, string Detail, long Ms);

public static class ConnectivityTester
{
    public static async Task<bool> PingAsync(string host, int timeoutMs = 2000)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs);
            return reply.Status == IPStatus.Success;
        }
        catch { return false; }
    }

    public static async Task<bool> TcpConnectAsync(string host, int port = 443, int timeoutMs = 3000)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(timeoutMs);
            await client.ConnectAsync(host, port, cts.Token);
            return client.Connected;
        }
        catch { return false; }
    }

    public static async Task<CheckResult> HttpCheckAsync(string url, int timeoutMs = 5000)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            };
            using var http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMilliseconds(timeoutMs)
            };
            using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            sw.Stop();
            return new CheckResult(url, true, $"HTTP {(int)resp.StatusCode}", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new CheckResult(url, false, ex.GetType().Name + ": " + ex.Message, sw.ElapsedMilliseconds);
        }
    }

    public static async Task<List<CheckResult>> CheckServiceAsync(
        ServiceDef def, CancellationToken ct = default)
    {
        var results = new List<CheckResult>();

        foreach (var host in def.PingHosts)
        {
            ct.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();
            var ok = await PingAsync(host);
            sw.Stop();
            results.Add(new CheckResult($"ping:{host}", ok, ok ? "ok" : "fail", sw.ElapsedMilliseconds));
        }

        foreach (var url in def.CheckUrls)
        {
            ct.ThrowIfCancellationRequested();
            results.Add(await HttpCheckAsync(url));
        }

        return results;
    }
}