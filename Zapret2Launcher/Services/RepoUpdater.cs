using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace Zapret2Launcher.Services;

public static class RepoUpdater
{
    private const string Owner = "bol-van";
    private const string Repo = "zapret2";
    private const string Branch = "master";
    private static readonly HttpClient Http = CreateHttp();

    public static async Task UpdateAllAsync(string zapretRoot, IProgress<string>? progress = null)
    {
        Directory.CreateDirectory(zapretRoot);

        await DownloadBinariesFromReleaseAsync(zapretRoot, progress);
        await DownloadScriptsFromMasterAsync(zapretRoot, progress);
        CopyWindivertExamples(zapretRoot, progress);

        Directory.CreateDirectory(Path.Combine(zapretRoot, "lists"));
        progress?.Report("Обновление завершено.");
    }

    private static async Task DownloadBinariesFromReleaseAsync(string zapretRoot, IProgress<string>? progress)
    {
        progress?.Report("Запрашиваю последний релиз...");
        var relUrl = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";
        string relJson;
        try { relJson = await Http.GetStringAsync(relUrl); }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось получить релиз: {ex.Message}");
            progress?.Report($"[!] Релиз недоступен: {ex.Message}");
            return;
        }

        using var rdoc = JsonDocument.Parse(relJson);
        var root = rdoc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : "?";
        progress?.Report($"Релиз: {tag}");

        if (!root.TryGetProperty("assets", out var assets))
        {
            progress?.Report("[!] В релизе нет assets");
            return;
        }


        progress?.Report("Ассеты релиза:");
        foreach (var a in assets.EnumerateArray())
            progress?.Report("  " + a.GetProperty("name").GetString());

        string? assetUrl = null, assetName = null;
        foreach (var a in assets.EnumerateArray())
        {
            var name = a.GetProperty("name").GetString()!;
            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;

            assetUrl = a.GetProperty("browser_download_url").GetString();
            assetName = name;
            if (name.Contains("64") || name.Contains("x64")) break;
        }

        if (assetUrl == null)
        {
            progress?.Report("[!] В релизе нет zip-ассета");
            return;
        }

        var tmp = Path.Combine(Path.GetTempPath(), "zapret2_rel_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        var archive = Path.Combine(tmp, assetName!);

        try
        {
            progress?.Report($"Скачиваю {assetName}...");
            var bytes = await Http.GetByteArrayAsync(assetUrl);
            await File.WriteAllBytesAsync(archive, bytes);
            progress?.Report($"Скачано {bytes.Length / 1024} КБ");

            var extract = Path.Combine(tmp, "extract");
            ZipFile.ExtractToDirectory(archive, extract);
            progress?.Report("Архив распакован, содержимое (первые 50 файлов):");
            int shown = 0;
            foreach (var f in Directory.EnumerateFiles(extract, "*", SearchOption.AllDirectories))
            {
                if (shown++ >= 50) break;
                progress?.Report("  " + Path.GetRelativePath(extract, f));
            }


            var binDir = Directory.EnumerateDirectories(extract, "binaries", SearchOption.AllDirectories)
                .FirstOrDefault(d =>
                {
                    var win = Directory.EnumerateDirectories(d, "windows*", SearchOption.TopDirectoryOnly)
                        .FirstOrDefault();
                    return win != null;
                });

            string? srcDir = null;
            if (binDir != null)
            {

                srcDir = Directory.EnumerateDirectories(binDir, "windows*", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(d => d.Contains("64") || d.Contains("x64"))
                    .FirstOrDefault();
            }

            if (srcDir == null)
            {
                var foundExe = Directory.EnumerateFiles(extract, "winws2*", SearchOption.AllDirectories)
                    .FirstOrDefault(f => Path.GetFileName(f).StartsWith("winws2", StringComparison.OrdinalIgnoreCase));
                if (foundExe != null)
                    srcDir = Path.GetDirectoryName(foundExe);
            }

            if (srcDir == null)
            {
                progress?.Report("[!] В архиве нет папки binaries\\windows* и нет winws2.exe");
                return;
            }

            progress?.Report($"Бинарники найдены: {srcDir}");
            var dstDir = Path.Combine(zapretRoot, "windows-x86_64");
            CopyDirAll(srcDir, dstDir, progress);
            progress?.Report($"[+] Бинарники скопированы в {dstDir}");
        }
        catch (Exception ex)
        {
            Log.Error("Загрузка релиза", ex);
            progress?.Report($"[!] Ошибка: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }
    private static void CopyDirAll(string srcDir, string dstDir, IProgress<string>? progress)
    {
        Directory.CreateDirectory(dstDir);
        int n = 0;
        foreach (var f in Directory.EnumerateFiles(srcDir, "*", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(f);
            File.Copy(f, Path.Combine(dstDir, name), overwrite: true);
            n++;
        }
        progress?.Report($"[+] {dstDir}: скопировано {n} файлов из {srcDir}");
    }

    private static async Task DownloadScriptsFromMasterAsync(string zapretRoot, IProgress<string>? progress)
    {
        progress?.Report("Получаю дерево master...");
        var treeUrl = $"https://api.github.com/repos/{Owner}/{Repo}/git/trees/{Branch}?recursive=1";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(treeUrl));
        var root = doc.RootElement;
        if (!root.TryGetProperty("tree", out var tree))
        {
            progress?.Report("[!] GitHub не вернул tree");
            return;
        }

        var wanted = new List<(string path, string? blobUrl)>();
        foreach (var el in tree.EnumerateArray())
        {
            if (el.GetProperty("type").GetString() != "blob") continue;
            var path = el.GetProperty("path").GetString()!;

            bool take =
                path.StartsWith("lua/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("files/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("init.d/windivert.filter.examples/", StringComparison.OrdinalIgnoreCase);

            if (take)
                wanted.Add((path, el.GetProperty("url").GetString()));
        }

        progress?.Report($"Скриптов к загрузке: {wanted.Count}");

        int i = 0;
        foreach (var (path, blobUrl) in wanted)
        {
            i++;
            var target = Path.Combine(zapretRoot, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);

            progress?.Report($"[{i}/{wanted.Count}] {path}");
            try
            {
                var blobJson = await Http.GetStringAsync(blobUrl);
                using var bdoc = JsonDocument.Parse(blobJson);
                var content = bdoc.RootElement.GetProperty("content").GetString()!;
                var encoding = bdoc.RootElement.GetProperty("encoding").GetString()!;
                byte[] bytes = encoding.Equals("base64", StringComparison.OrdinalIgnoreCase)
                    ? Convert.FromBase64String(content.Replace("\n", "").Replace("\r", ""))
                    : System.Text.Encoding.UTF8.GetBytes(content);
                await File.WriteAllBytesAsync(target, bytes);
            }
            catch (Exception ex)
            {
                Log.Error($"Не удалось скачать {path}", ex);
                progress?.Report($"[!] Пропуск {path}: {ex.Message}");
            }
        }
    }

    private static void CopyWindivertExamples(string zapretRoot, IProgress<string>? progress)
    {
        var examplesDir = Path.Combine(zapretRoot, "init.d", "windivert.filter.examples");
        var targetDir = Path.Combine(zapretRoot, "windivert.filter");
        if (!Directory.Exists(examplesDir))
        {
            progress?.Report("[!] init.d/windivert.filter.examples не найден — пропускаю");
            return;
        }
        CopyDirAll(examplesDir, targetDir, progress);
    }

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("zapret2launcher/1.0");
        return c;
    }
}