using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zapret2Launcher.Services;

public sealed class Profile
{
    [JsonPropertyName("filter")] public string Filter { get; set; } = "";
    [JsonPropertyName("hostlist")] public bool Hostlist { get; set; } = true;
    [JsonPropertyName("body")] public List<string> Body { get; set; } = new();
}

public sealed class StrategyDef
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("profiles")] public List<Profile> Profiles { get; set; } = new();
}

public sealed class ServiceDef
{
    [JsonPropertyName("domains")] public List<string> Domains { get; set; } = new();
    [JsonPropertyName("pingHosts")] public List<string> PingHosts { get; set; } = new();
    [JsonPropertyName("checkUrls")] public List<string> CheckUrls { get; set; } = new();
    [JsonPropertyName("wfRawParts")] public List<string> WfRawParts { get; set; } = new();
    [JsonPropertyName("extraTcpOut")] public List<string> ExtraTcpOut { get; set; } = new();
    [JsonPropertyName("strategies")] public List<string> Strategies { get; set; } = new();
}

public sealed class Catalog
{
    [JsonPropertyName("zapretDir")] public string ZapretDir { get; set; } = "";
    [JsonPropertyName("winwsExe")] public string WinwsExe { get; set; } = "winws2.exe";
    [JsonPropertyName("luaLib")] public string LuaLib { get; set; } = @"lua\zapret-lib.lua";
    [JsonPropertyName("luaAntidpi")] public string LuaAntidpi { get; set; } = @"lua\zapret-antidpi.lua";
    [JsonPropertyName("globalLuaInit")] public List<string> GlobalLuaInit { get; set; } = new();
    [JsonPropertyName("blobs")] public Dictionary<string, string> Blobs { get; set; } = new();
    [JsonPropertyName("wfTcpOut")] public List<string> WfTcpOut { get; set; } = new() { "80", "443" };
    [JsonPropertyName("wfUdpOut")] public List<string> WfUdpOut { get; set; } = new() { "443", "50000-50099" };

    [JsonPropertyName("strategies")] public Dictionary<string, StrategyDef> Strategies { get; set; } = new();
    [JsonPropertyName("services")] public Dictionary<string, ServiceDef> Services { get; set; } = new();

    [JsonPropertyName("selected")]
    public Dictionary<string, string> SelectedStrategies { get; set; } = new();

    [JsonPropertyName("selectedServices")]
    public List<string> SelectedServices { get; set; } = new();

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string DefaultPath =>
        Path.Combine(AppContext.BaseDirectory, "config", "services.json");

    public static Catalog LoadOrCreate()
    {
        var p = DefaultPath;
        if (!File.Exists(p))
        {
            var cat = CreateDefault();
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            cat.Save();
            Log.Info($"Создан дефолтный {p}");
            return cat;
        }
        var loaded = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(p), Opts)
                     ?? throw new InvalidOperationException("Не удалось разобрать services.json");
        if (loaded.Services.Count == 0 || loaded.Strategies.Count == 0)
        {
            Log.Warn("services.json пуст — заполняю дефолтами");
            var def = CreateDefault();
            def.ZapretDir = loaded.ZapretDir;
            def.Save();
            return def;
        }
        return loaded;
    }

    public void Save() =>
        File.WriteAllText(DefaultPath, JsonSerializer.Serialize(this, Opts));

    public string ZapretPath(string rel) => Path.Combine(ZapretDir, rel);

    public IReadOnlyList<StrategyDef> GetServiceStrategies(string serviceName)
    {
        if (!Services.TryGetValue(serviceName, out var def))
            throw new ArgumentException($"Нет сервиса {serviceName}");
        var list = new List<StrategyDef>();
        if (def.Strategies.Count == 0)
            list.AddRange(Strategies.Values);
        else
            foreach (var name in def.Strategies)
                if (Strategies.TryGetValue(name, out var st))
                    list.Add(st);

        if (list.Count == 0)
            throw new InvalidOperationException($"У сервиса {serviceName} нет стратегий");
        return list;
    }

    public StrategyDef GetDefaultStrategy(string serviceName)
    {
        var all = GetServiceStrategies(serviceName);
        if (SelectedStrategies.TryGetValue(serviceName, out var saved))
        {
            var found = all.FirstOrDefault(s => s.Name == saved);
            if (found != null) return found;
        }
        return all[0];
    }


    public static Catalog CreateDefault()
    {
        var cat = new Catalog
        {
            ZapretDir = "",
            WinwsExe = "winws2.exe",
            LuaLib = @"lua\zapret-lib.lua",
            LuaAntidpi = @"lua\zapret-antidpi.lua",
            GlobalLuaInit = new List<string>
            {
                "fake_default_tls = tls_mod(fake_default_tls,'rnd,rndsni')"
            },


            Blobs = new Dictionary<string, string>
            {
                ["quic_google"] = @"files\fake\quic_initial_www_google_com.bin",
                ["quic_facebook"] = @"files\fake\quic_initial_facebook_com.bin",
                ["quic_vk"] = @"files\fake\quic_initial_vk_com.bin",
                ["quic_rutracker"] = @"files\fake\quic_initial_rutracker_org.bin",
                ["tls_google"] = @"files\fake\tls_clienthello_www_google_com.bin",
                ["tls_iana"] = @"files\fake\tls_clienthello_iana_org.bin",
                ["tls_vk"] = @"files\fake\tls_clienthello_vk_com.bin",
                ["tls_sberbank"] = @"files\fake\tls_clienthello_sberbank_ru.bin",
                ["tls_gosuslugi"] = @"files\fake\tls_clienthello_gosuslugi_ru.bin",
                ["tls_rutracker"] = @"files\fake\tls_clienthello_rutracker_org_kyber.bin",
                ["stun"] = @"files\fake\stun.bin",
                ["discord_ip_without_port"] = @"files\fake\discord-ip-discovery-without-port.bin",
                ["wireguard_init"] = @"files\fake\wireguard_initiation.bin",
                ["http_iana"] = @"files\fake\http_iana_org.bin",
            },

            WfTcpOut = new List<string> { "80", "443", "5222", "5223" },
            WfUdpOut = new List<string> { "443", "50000-50099" },
        };

        // TLS
        cat.Strategies["tls-fake-md5-split"] = new StrategyDef
        {
            Name = "tls-fake-md5-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-md5-disorder"] = new StrategyDef
        {
            Name = "tls-fake-md5-disorder",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:tcp_seq=-10000:repeats=6",
                    "--lua-desync=multidisorder:pos=midsld"
                }
            }}
        };
        cat.Strategies["tls-fakedsplit"] = new StrategyDef
        {
            Name = "tls-fakedsplit",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fakedsplit:pos=1:ip_autottl=-2,3-20:ip6_autottl=-2,3-20"
                }
            }}
        };

        cat.Strategies["tls-split2"] = new StrategyDef
        {
            Name = "tls-split2",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-disorder-midsld"] = new StrategyDef
        {
            Name = "tls-disorder-midsld",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=multidisorder:pos=midsld"
                }
            }}
        };

        cat.Strategies["tls-fake-badseq-split"] = new StrategyDef
        {
            Name = "tls-fake-badseq-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_seq=-66000:repeats=6",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-altorder"] = new StrategyDef
        {
            Name = "tls-fake-altorder",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,rndsni,dupsid,altorder=1",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-padencap"] = new StrategyDef
        {
            Name = "tls-fake-padencap",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,rndsni,dupsid,padencap",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-seqovl"] = new StrategyDef
        {
            Name = "tls-fake-seqovl",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6",
                    "--lua-desync=multisplit:pos=1:seqovl=5"
                }
            }}
        };

        cat.Strategies["tls-wssize-split"] = new StrategyDef
        {
            Name = "tls-wssize-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=wssize:wsize=1:scale=6",
                    "--lua-desync=multisplit:pos=midsld"
                }
            }}
        };


        cat.Strategies["tls-hostfakesplit"] = new StrategyDef
        {
            Name = "tls-hostfakesplit",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=hostfakesplit:pos=host+1:ip_autottl=-2,3-20"
                }
            }}
        };


        cat.Strategies["tls-syndata-split"] = new StrategyDef
        {
            Name = "tls-syndata-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=syndata",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        // SNI
        cat.Strategies["tls-fake-sni-google"] = new StrategyDef
        {
            Name = "tls-fake-sni-google",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=11:" +
                                    "tls_mod=rnd,dupsid,sni=www.google.com",
                    "--lua-desync=multidisorder:pos=1,midsld"
                }
            }}
        };

        cat.Strategies["tls-fake-sni-iana"] = new StrategyDef
        {
            Name = "tls-fake-sni-iana",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,dupsid,sni=iana.org",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-sni-sberbank"] = new StrategyDef
        {
            Name = "tls-fake-sni-sberbank",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,dupsid,sni=sberbank.ru",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-sni-vk"] = new StrategyDef
        {
            Name = "tls-fake-sni-vk",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,dupsid,sni=vk.com",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tls-fake-sni-rutracker"] = new StrategyDef
        {
            Name = "tls-fake-sni-rutracker",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443 --filter-l7=tls", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=tls_client_hello",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6:" +
                                    "tls_mod=rnd,dupsid,sni=rutracker.org",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        // QUIC
        cat.Strategies["quic-google"] = new StrategyDef
        {
            Name = "quic-google",
            Profiles = new() { new()
            {
                Filter = "--filter-udp=443 --filter-l7=quic", Hostlist = true,
                Body = new()
                {
                    "--payload=quic_initial",
                    "--lua-desync=fake:blob=fake_default_quic:repeats=11"
                }
            }}
        };

        cat.Strategies["quic-default"] = new StrategyDef
        {
            Name = "quic-default",
            Profiles = new() { new()
            {
                Filter = "--filter-udp=443 --filter-l7=quic", Hostlist = false,
                Body = new()
                {
                    "--payload=quic_initial",
                    "--lua-desync=fake:blob=fake_default_quic:repeats=11"
                }
            }}
        };

        cat.Strategies["quic-fake-split"] = new StrategyDef
        {
            Name = "quic-fake-split",
            Profiles = new() { new()
            {
                Filter = "--filter-udp=443 --filter-l7=quic", Hostlist = false,
                Body = new()
                {
                    "--payload=quic_initial",
                    "--lua-desync=fake:blob=fake_default_quic:repeats=6",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        // Telegram
        cat.Strategies["tg-fake-split"] = new StrategyDef
        {
            Name = "tg-fake-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443,5222,5223", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--lua-desync=fake:blob=fake_default_tls:repeats=6",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tg-fake-disorder"] = new StrategyDef
        {
            Name = "tg-fake-disorder",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443,5222,5223", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_md5:repeats=6",
                    "--lua-desync=multidisorder:pos=midsld"
                }
            }}
        };

        cat.Strategies["tg-fakedsplit"] = new StrategyDef
        {
            Name = "tg-fakedsplit",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443,5222,5223", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--lua-desync=fakedsplit:pos=1:ip_autottl=-2,3-20"
                }
            }}
        };
        cat.Strategies["tg-split2"] = new StrategyDef
        {
            Name = "tg-split2",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443,5222,5223", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        cat.Strategies["tg-fake-badseq"] = new StrategyDef
        {
            Name = "tg-fake-badseq",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=443,5222,5223", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--lua-desync=fake:blob=fake_default_tls:tcp_seq=-66000:repeats=6",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };

        //  Discord 
        cat.Strategies["discord-voice"] = new StrategyDef
        {
            Name = "discord-voice",
            Profiles = new() { new()
            {
                Filter = "--filter-l7=discord,stun", Hostlist = false,
                Body = new()
                {
                    "--payload=discord_ip_discovery,stun",
                    "--lua-desync=fake:blob=discord_ip_without_port:repeats=2"
                }
            }}
        };

        cat.Strategies["discord-voice-zero"] = new StrategyDef
        {
            Name = "discord-voice-zero",
            Profiles = new() { new()
            {
                Filter = "--filter-l7=discord,stun", Hostlist = false,
                Body = new()
                {
                    "--payload=discord_ip_discovery,stun",
                    "--lua-desync=fake:blob=0x00000000000000000000000000000000:repeats=2"
                }
            }}
        };

        //  HTTP 
        cat.Strategies["http-fake-split"] = new StrategyDef
        {
            Name = "http-fake-split",
            Profiles = new() { new()
            {
                Filter = "--filter-tcp=80 --filter-l7=http", Hostlist = true,
                Body = new()
                {
                    "--out-range=-d10",
                    "--payload=http_req",
                    "--lua-desync=fake:blob=fake_default_http:tcp_md5",
                    "--lua-desync=multisplit:pos=1"
                }
            }}
        };


        // Service
     
        cat.Services["youtube"] = new ServiceDef
        {
            Domains = new() { "youtube.com", "youtu.be", "googlevideo.com", "ytimg.com",
                              "ggpht.com", "googleusercontent.com", "youtube-nocookie.com" },
            PingHosts = new() { "youtube.com", "googlevideo.com" },
            CheckUrls = new() { "https://www.youtube.com/", "https://i.ytimg.com/" },
            Strategies = new() { "tls-fake-sni-google", "tls-fake-md5-disorder",
                                 "tls-fake-md5-split", "tls-fakedsplit", "tls-fake-seqovl",
                                 "tls-wssize-split", "tls-hostfakesplit", "tls-syndata-split",
                                 "quic-google", "quic-default" }
        };

        cat.Services["discord"] = new ServiceDef
        {
            Domains = new() { "discord.com", "discord.gg", "discordapp.com", "discordapp.net",
                              "discord.media", "gateway.discord.gg", "cdn.discordapp.com" },
            PingHosts = new() { "discord.com", "gateway.discord.gg" },
            CheckUrls = new() { "https://discord.com/" },
            WfRawParts = new()
            {
                @"windivert.filter\windivert_part.discord_media.txt",
                @"windivert.filter\windivert_part.stun.txt"
            },
            Strategies = new() { "tls-fake-md5-disorder", "tls-fake-md5-split",
                                 "tls-fakedsplit", "tls-disorder-midsld", "tls-fake-badseq-split",
                                 "tls-wssize-split", "tls-hostfakesplit", "tls-syndata-split",
                                 "discord-voice", "discord-voice-zero" }
        };

        cat.Services["telegram"] = new ServiceDef
        {
            Domains = new() { "telegram.org", "t.me", "telegram.me", "tdesktop.com",
                              "telegram-cdn.org", "web.telegram.org" },
            PingHosts = new() { "telegram.org", "t.me" },
            CheckUrls = new() { "https://web.telegram.org/", "https://t.me/" },
            ExtraTcpOut = new() { "5222", "5223" },
            Strategies = new() { "tg-fake-split", "tg-fake-disorder", "tg-fakedsplit",
                                 "tg-split2", "tg-fake-badseq",
                                 "tls-fake-md5-disorder", "tls-fake-md5-split" }
        };

        cat.Services["x"] = new ServiceDef
        {
            Domains = new() { "x.com", "twitter.com", "twimg.com", "t.co", "abs.twimg.com" },
            PingHosts = new() { "x.com", "abs.twimg.com" },
            CheckUrls = new() { "https://x.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-disorder-midsld", "tls-fake-altorder",
                                 "tls-fake-padencap", "tls-wssize-split", "tls-hostfakesplit",
                                 "tls-syndata-split", "tls-split2" }
        };

        cat.Services["instagram"] = new ServiceDef
        {
            Domains = new() { "instagram.com", "cdninstagram.com", "fbcdn.net" },
            PingHosts = new() { "instagram.com", "cdninstagram.com" },
            CheckUrls = new() { "https://www.instagram.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-fake-altorder", "tls-fake-sni-iana",
                                 "tls-wssize-split", "tls-hostfakesplit", "tls-split2" }
        };

        cat.Services["facebook"] = new ServiceDef
        {
            Domains = new() { "facebook.com", "fbcdn.net", "fb.com", "messenger.com" },
            PingHosts = new() { "facebook.com", "fbcdn.net" },
            CheckUrls = new() { "https://www.facebook.com/" },
            Strategies = new() { "tls-fake-md5-disorder", "tls-fake-md5-split",
                                 "tls-fake-sni-iana", "tls-fakedsplit", "tls-disorder-midsld",
                                 "tls-wssize-split", "tls-hostfakesplit" }
        };

        cat.Services["github"] = new ServiceDef
        {
            Domains = new() { "github.com", "githubusercontent.com", "githubassets.com",
                              "objects.githubusercontent.com", "raw.githubusercontent.com" },
            PingHosts = new() { "github.com", "raw.githubusercontent.com" },
            CheckUrls = new() { "https://github.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-disorder-midsld",
                                 "tls-fake-badseq-split", "tls-split2" }
        };

        cat.Services["rutracker"] = new ServiceDef
        {
            Domains = new() { "rutracker.org", "rutracker.net", "rutracker.cc" },
            PingHosts = new() { "rutracker.org" },
            CheckUrls = new() { "https://rutracker.org/" },
            Strategies = new() { "tls-fake-sni-rutracker", "tls-fake-md5-disorder",
                                 "tls-fake-md5-split", "tls-fakedsplit", "tls-split2",
                                 "tls-wssize-split" }
        };


        cat.Services["whatsapp"] = new ServiceDef
        {
            Domains = new() { "whatsapp.com", "whatsapp.net", "wa.me" },
            PingHosts = new() { "whatsapp.com", "whatsapp.net" },
            CheckUrls = new() { "https://www.whatsapp.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-split2", "tls-disorder-midsld" }
        };

        cat.Services["twitch"] = new ServiceDef
        {
            Domains = new() { "twitch.tv", "ttvnw.net", "jtvnw.net" },
            PingHosts = new() { "twitch.tv" },
            CheckUrls = new() { "https://www.twitch.tv/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-split2" }
        };

        cat.Services["spotify"] = new ServiceDef
        {
            Domains = new() { "spotify.com", "scdn.co", "spotifycdn.com" },
            PingHosts = new() { "spotify.com" },
            CheckUrls = new() { "https://www.spotify.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["reddit"] = new ServiceDef
        {
            Domains = new() { "reddit.com", "redd.it", "redditmedia.com", "redditstatic.com" },
            PingHosts = new() { "reddit.com" },
            CheckUrls = new() { "https://www.reddit.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder",
                                 "tls-fakedsplit", "tls-split2" }
        };

        cat.Services["steam"] = new ServiceDef
        {
            Domains = new() { "steampowered.com", "steamcommunity.com", "steamstatic.com" },
            PingHosts = new() { "steampowered.com", "steamcommunity.com" },
            CheckUrls = new() { "https://store.steampowered.com/", "https://steamcommunity.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["proton"] = new ServiceDef
        {
            Domains = new() { "proton.me", "protonmail.com", "protonvpn.com", "protonmail.ch" },
            PingHosts = new() { "proton.me", "protonmail.com" },
            CheckUrls = new() { "https://proton.me/", "https://mail.proton.me/" },
            Strategies = new() { "tls-fake-md5-disorder", "tls-fake-md5-split",
                                 "tls-fakedsplit", "tls-fake-altorder", "tls-fake-padencap" }
        };

        cat.Services["soundcloud"] = new ServiceDef
        {
            Domains = new() { "soundcloud.com", "sndcdn.com" },
            PingHosts = new() { "soundcloud.com" },
            CheckUrls = new() { "https://soundcloud.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["medium"] = new ServiceDef
        {
            Domains = new() { "medium.com", "mediumcdn.com" },
            PingHosts = new() { "medium.com" },
            CheckUrls = new() { "https://medium.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["patreon"] = new ServiceDef
        {
            Domains = new() { "patreon.com", "patreonusercontent.com" },
            PingHosts = new() { "patreon.com" },
            CheckUrls = new() { "https://www.patreon.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };
        cat.Services["dropbox"] = new ServiceDef
        {
            Domains = new() { "dropbox.com", "dropboxusercontent.com" },
            PingHosts = new() { "dropbox.com" },
            CheckUrls = new() { "https://www.dropbox.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["cloudflare"] = new ServiceDef
        {
            Domains = new() { "cloudflare.com", "cloudflare-dns.com", "1.1.1.1" },
            PingHosts = new() { "cloudflare.com", "1.1.1.1" },
            CheckUrls = new() { "https://www.cloudflare.com/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        cat.Services["wikipedia"] = new ServiceDef
        {
            Domains = new() { "wikipedia.org", "wikimedia.org", "wiktionary.org" },
            PingHosts = new() { "wikipedia.org" },
            CheckUrls = new() { "https://www.wikipedia.org/" },
            Strategies = new() { "tls-fake-md5-split", "tls-fake-md5-disorder", "tls-fakedsplit" }
        };

        // browser — others TLS
        cat.Services["browser"] = new ServiceDef
        {
            Domains = new(),
            PingHosts = new() { "example.com" },
            CheckUrls = new() { "https://example.com/" },
            Strategies = new() { "tls-fake-md5-disorder", "tls-fake-md5-split",
                                 "tls-fakedsplit", "tls-fake-sni-iana", "tls-disorder-midsld",
                                 "tls-fake-altorder", "tls-fake-padencap", "tls-fake-seqovl",
                                 "tls-wssize-split", "tls-hostfakesplit", "tls-syndata-split",
                                 "tls-split2", "quic-default", "quic-fake-split" }
        };

        return cat;
    }
}