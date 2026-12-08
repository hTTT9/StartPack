// Обход только для выбранных программ: ByeDPI (github.com/hufrea/byedpi) — маленький прокси на этом ПК, который
// обходит блокировки только для того, что идёт через него. Браузеры на Chromium (Chrome, Opera GX, Edge, Яндекс,
// Brave, Vivaldi) и Discord Старт-пак запускает с этим прокси; остальные программы ходят в интернет как обычно.
// Прокси слушает только 127.0.0.1 — с других устройств в сети к нему не подключиться.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace StartPack
{
    public class BypassPreset
    {
        public string Name, Args, About;
    }

    public class BypassResult
    {
        public BypassPreset Preset;
        public int Ok, Total, Ms;              // сколько сайтов открылось, среднее время, мс
        public List<string> Failed = new List<string>();
        public bool Started = true;           // ByeDPI с этим набором вообще запустился
    }

    public static class Bypass
    {
        public const int Port = 10801;
        // Проверенная версия ByeDPI: адрес и контрольная сумма (опубликована GitHub для этого файла).
        public const string Version = "0.17.3";
        public const string Url = "https://github.com/hufrea/byedpi/releases/download/v0.17.3/byedpi-17.3-x86_64-w64.zip";
        public const string Sha256 = "70d2c94147193cb915f9c6eb5144b8d404dacbcfa90bda2383b6b211afafa456";

        public static string Dir { get { return Path.Combine(Templates.AppsDir, "byedpi"); } }
        public static string Exe { get { return Path.Combine(Dir, "ciadpi.exe"); } }
        public static bool Installed { get { return File.Exists(Exe); } }

        // Для теста наборов — копия под другим именем: сторож следит за процессом «ciadpi» и иначе принял бы
        // закрывшийся тестовый ByeDPI за упавший настоящий и запустил бы его снова.
        public static string TestExe
        {
            get
            {
                string t = Path.Combine(Dir, "ciadpi-test.exe");
                try
                {
                    if (!File.Exists(t) || new FileInfo(t).Length != new FileInfo(Exe).Length) File.Copy(Exe, t, true);
                }
                catch { }
                return File.Exists(t) ? t : Exe;
            }
        }

        // Наборы приёмов обхода. Какой сработает, зависит от провайдера — его подбирает тест.
        public static readonly List<BypassPreset> Presets = new List<BypassPreset>
        {
            new BypassPreset { Name = "1 — от авторов ByeDPI", Args = "--split 1 --disorder 3+s --mod-http=h,d --auto=torst --tlsrec 1+s", About = "набор из примера ByeDPI" },
            new BypassPreset { Name = "2 — TLS-запись", Args = "--tlsrec 1+s --split 1+s", About = "делит приветствие TLS по имени сайта" },
            new BypassPreset { Name = "3 — обратный порядок", Args = "--disorder 1 --tlsrec 3+s", About = "отправляет части запроса в обратном порядке" },
            new BypassPreset { Name = "4 — срочные данные", Args = "--oob 1 --tlsrec 1+s", About = "вставляет байт «срочных данных»" },
            new BypassPreset { Name = "5 — ложный пакет", Args = "--fake -1 --ttl 8 --tlsrec 1+s", About = "ложный пакет, который не доходит до сайта" },
            new BypassPreset { Name = "6 — с перебором", Args = "--split 1+s --disorder 3+s --auto=torst,redirect,ssl_err --fake -1 --ttl 6 --tlsrec 1+s", About = "сам меняет приём, если сайт не ответил; медленнее" },
        };

        public static string ArgsFor(BypassPreset p) { return "-i 127.0.0.1 -p " + Port + " " + p.Args; }

        // Какой набор сейчас в карточке (по её параметрам); null — параметры свои.
        public static BypassPreset Current(Item bd)
        {
            string a = Regex.Replace((bd.Args ?? "").Trim(), @"\s+", " ");
            return Presets.FirstOrDefault(p => a == ArgsFor(p) || a.EndsWith(" " + p.Args));
        }

        public static Item Find(Config cfg) { return cfg.Items.FirstOrDefault(i => i.Special == "byedpi"); }

        // ---------------------------------------------------------------- какие программы умеют работать через прокси

        static readonly string[] ChromiumExes = { "chrome", "opera", "msedge", "brave", "vivaldi", "browser" };

        // "chromium", "discord" или null — программа не умеет брать прокси из командной строки.
        public static string ProxyKind(Item it)
        {
            if (it == null || it.Special.Length > 0 && it.Special != "") return null;
            string p = Core.Expand(it.Path ?? "");
            if (p.Length == 0 || Core.IsShell(p)) return null;
            string exe = (Path.GetFileNameWithoutExtension(p) ?? "").ToLowerInvariant();
            string dir = (Path.GetDirectoryName(p) ?? "").ToLowerInvariant();
            if (exe == "discord" || exe == "update" && dir.EndsWith("\\discord")) return "discord";
            if (exe == "browser" && dir.IndexOf("yandex", StringComparison.Ordinal) < 0) return null;   // «browser.exe» — только Яндекс
            if (exe == "launcher" && dir.IndexOf("opera", StringComparison.Ordinal) >= 0) return "chromium";
            return ChromiumExes.Contains(exe) ? "chromium" : null;
        }

        public static string ProxyUrl { get { return "socks5://127.0.0.1:" + Port; } }

        // Браузеры на Chromium, установленные на ПК: имя → путь.
        public static List<KeyValuePair<string, string>> DetectBrowsers()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var cands = new[]
            {
                new[] { "Google Chrome", Path.Combine(pf, @"Google\Chrome\Application\chrome.exe") },
                new[] { "Google Chrome", Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe") },
                new[] { "Google Chrome", Path.Combine(la, @"Google\Chrome\Application\chrome.exe") },
                new[] { "Opera GX", Path.Combine(la, @"Programs\Opera GX\opera.exe") },
                new[] { "Opera", Path.Combine(la, @"Programs\Opera\opera.exe") },
                new[] { "Microsoft Edge", Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe") },
                new[] { "Microsoft Edge", Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe") },
                new[] { "Яндекс Браузер", Path.Combine(la, @"Yandex\YandexBrowser\Application\browser.exe") },
                new[] { "Brave", Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe") },
                new[] { "Brave", Path.Combine(la, @"BraveSoftware\Brave-Browser\Application\brave.exe") },
                new[] { "Vivaldi", Path.Combine(la, @"Vivaldi\Application\vivaldi.exe") },
            };
            var list = new List<KeyValuePair<string, string>>();
            foreach (string[] c in cands)
                if (File.Exists(c[1]) && !list.Any(x => x.Key == c[0]))
                    list.Add(new KeyValuePair<string, string>(c[0], c[1]));
            return list;
        }

        // Параметры запуска программы «через обход».
        public static string WithProxy(Item it, string args)
        {
            args = args ?? "";
            if (!it.ViaBypass || !it.LaunchViaProxy) return args;
            string kind = ProxyKind(it);
            string exe = (Path.GetFileNameWithoutExtension(Core.Expand(it.Path)) ?? "").ToLowerInvariant();
            if (kind == "discord" && exe == "update")
                return (args + " --process-start-args \"--proxy-server=" + ProxyUrl + "\"").Trim();
            if (kind != null) return (args + " --proxy-server=\"" + ProxyUrl + "\"").Trim();
            return args;
        }

        // ---------------------------------------------------------------- установка

        // Распаковать проверенный архив ByeDPI: в папке Старт-пака окажется только ciadpi.exe.
        public static void InstallFromZip(string zip)
        {
            string sum;
            using (var s = File.OpenRead(zip))
            using (var sha = SHA256.Create())
                sum = BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
            if (sum != Sha256) throw new Exception("контрольная сумма ByeDPI не совпала — файл повреждён или подменён, ничего не поставлено");
            Directory.CreateDirectory(Dir);
            using (ZipArchive z = ZipFile.OpenRead(zip))
            {
                ZipArchiveEntry e = z.Entries.FirstOrDefault(x => x.Name.Equals("ciadpi.exe", StringComparison.OrdinalIgnoreCase));
                if (e == null) throw new Exception("в архиве ByeDPI нет ciadpi.exe");
                string tmp = Exe + ".new";
                e.ExtractToFile(tmp, true);
                if (File.Exists(Exe)) File.Delete(Exe);
                File.Move(tmp, Exe);
            }
        }

        public static Item Template()
        {
            return new Item
            {
                Name = "Обход для выбранных программ (ByeDPI)", Path = Exe, Args = ArgsFor(Presets[0]), ProcessName = "ciadpi",
                Special = "byedpi", Watch = true, Delay = 1, WaitReady = true,
                Enabled = false   // по умолчанию основной обход — zapret; ByeDPI включают вместо него
            };
        }

        // ---------------------------------------------------------------- проверка набора

        public static readonly string[][] Targets =
        {
            new[] { "YouTube", "https://www.youtube.com/generate_204" },
            new[] { "видео YouTube", "https://redirector.googlevideo.com/report_mapping" },
            new[] { "Discord", "https://discord.com/api/v9/gateway" },
            new[] { "Discord (чат)", "https://gateway.discord.gg/" },
        };

        public static string Curl
        {
            get
            {
                string c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "curl.exe");
                return File.Exists(c) ? c : null;
            }
        }

        // Один запрос через прокси (port > 0) или напрямую (port == 0). Возвращает время в мс или -1.
        public static int Fetch(string url, int port, int timeoutSec)
        {
            string curl = Curl;
            if (curl == null) throw new Exception("в Windows нет curl.exe (нужна Windows 10 1803 или новее)");
            var psi = new ProcessStartInfo(curl,
                "-s -o NUL -m " + timeoutSec + " -w \"%{http_code} %{time_total}\" " + (port > 0 ? "-x socks5h://127.0.0.1:" + port + " " : "") + "\"" + url + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit((timeoutSec + 5) * 1000);
                var m = Regex.Match(o, @"^(\d{3})\s+([\d.,]+)");
                if (!m.Success || m.Groups[1].Value == "000") return -1;
                double t;
                double.TryParse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t);
                return (int)Math.Round(t * 1000);
            }
        }

        // Запустить ByeDPI с набором на свободном порту, проверить сайты через него, остановить.
        public static BypassResult Test(BypassPreset preset, int port, string[][] targets = null)
        {
            targets = targets ?? Targets;
            var r = new BypassResult { Preset = preset, Total = targets.Length };
            var psi = new ProcessStartInfo(TestExe, "-i 127.0.0.1 -p " + port + " " + preset.Args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Dir };
            Process p = Process.Start(psi);
            try
            {
                System.Threading.Thread.Sleep(600);
                if (p.HasExited) { r.Started = false; r.Failed.AddRange(targets.Select(t => t[0])); return r; }
                int sum = 0;
                foreach (string[] t in targets)
                {
                    int ms = Fetch(t[1], port, 10);
                    if (ms >= 0) { r.Ok++; sum += ms; } else r.Failed.Add(t[0]);
                }
                r.Ms = r.Ok > 0 ? sum / r.Ok : -1;
                return r;
            }
            finally
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
                p.Dispose();
            }
        }

        // Лучший набор: больше открывшихся сайтов, при равенстве — быстрее.
        public static BypassResult Best(IEnumerable<BypassResult> results)
        {
            return results.Where(r => r.Ok > 0).OrderByDescending(r => r.Ok).ThenBy(r => r.Ms).FirstOrDefault();
        }

        public static bool Running(HashSet<string> running) { return running.Contains("ciadpi"); }

        // Процесс появляется раньше, чем прокси начинает принимать подключения: ждём, пока порт ответит.
        public static bool Listening(int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                try
                {
                    using (var c = new System.Net.Sockets.TcpClient())
                    {
                        var conn = c.ConnectAsync("127.0.0.1", Port);
                        if (conn.Wait(400) && c.Connected) return true;
                    }
                }
                catch { }
                System.Threading.Thread.Sleep(150);
            }
            return false;
        }
    }
}
