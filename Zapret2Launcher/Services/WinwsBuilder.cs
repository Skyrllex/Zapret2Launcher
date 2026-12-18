using System.IO;
using System.Text;

namespace Zapret2Launcher.Services;

public static class WinwsBuilder
{
    public static string WriteHostlist(Catalog cat, string name, ServiceDef def)
    {
        var dir = Path.Combine(cat.ZapretDir, "lists");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{name}.txt");
        File.WriteAllLines(path, def.Domains, Encoding.UTF8);
        return path;
    }

    public static List<string> Build(
        Catalog cat, Dictionary<string, StrategyDef> strategyPerService)
    {
        var sel = strategyPerService.Keys.Distinct().ToList();
        if (sel.Count == 0) throw new ArgumentException("Не выбрано сервисов");

        var tcpOut = new HashSet<string>(cat.WfTcpOut);
        var udpOut = new HashSet<string>(cat.WfUdpOut);
        foreach (var s in sel)
            foreach (var p in cat.Services[s].ExtraTcpOut)
                tcpOut.Add(p);

        var args = new List<string>
        {
            Path.Combine(cat.ZapretDir, cat.WinwsExe),
            $"--wf-tcp-out={string.Join(",", tcpOut)}",
            $"--wf-udp-out={string.Join(",", udpOut)}",
            $"--lua-init=@{cat.ZapretPath(cat.LuaLib)}",
            $"--lua-init=@{cat.ZapretPath(cat.LuaAntidpi)}",
        };

        foreach (var lua in cat.GlobalLuaInit)
            args.Add($"--lua-init={lua}");


        foreach (var kv in cat.Blobs)
        {
            var full = cat.ZapretPath(kv.Value);
            if (!File.Exists(full))
            {
                Log.Warn($"Блоб не найден: {full} — пропускаю");
                continue;
            }

            args.Add($"--blob={kv.Key}:@{kv.Value}");
        }

        foreach (var rp in sel.SelectMany(s => cat.Services[s].WfRawParts).Distinct())
            args.Add($"--wf-raw-part=@{cat.ZapretPath(rp)}");


        bool first = true;
        foreach (var s in sel)
        {
            var def = cat.Services[s];
            var strat = strategyPerService[s];
            string? hl = def.Domains.Count > 0 ? WriteHostlist(cat, s, def) : null;

            foreach (var prof in strat.Profiles)
            {
                if (!first) args.Add("--new");
                first = false;
                foreach (var part in prof.Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    args.Add(part);

                if (prof.Hostlist && hl != null) args.Add($"--hostlist={hl}");
                args.AddRange(prof.Body);
            }
        }


        args.Add("--new");
        args.Add("--filter-tcp=443");
        args.Add("--filter-l7=tls");
        args.Add("--out-range=-d10");
        args.Add("--payload=tls_client_hello");
        args.Add("--lua-desync=fake:blob=fake_default_tls:tcp_md5:tcp_seq=-10000:repeats=6");
        args.Add("--lua-desync=multidisorder:pos=midsld");

        return args;
    }
}