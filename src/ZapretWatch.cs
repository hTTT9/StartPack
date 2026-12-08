// Сторож zapret: StartPack.exe /zapretcheck <latest | метка выпуска | архив .zip | папка> <лог> [/live]
// Проходит тот же путь, что обновление в Старт-паке (выпуск на GitHub → .zip → распаковка → перенос настроек),
// и проверяет всё, на что Старт-пак опирается в папке zapret. С /live ещё запускает стратегию и останавливает её
// (нужны права администратора — на GitHub они есть). Код выхода 0 — всё в порядке, 1 — что-то сломалось.
// Каждый день это делает GitHub (.github/workflows/zapret-watch.yml), чтобы новая версия Flowseal не ломала Старт-пак тихо.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace StartPack
{
    public static class ZapretWatch
    {
        const string Repo = "Flowseal/zapret-discord-youtube";
        static StreamWriter log;
        static int passed, failed;

        static void Ok(bool cond, string what, string detail = null)
        {
            string line = (cond ? "PASS  " : "FAIL  ") + what + (string.IsNullOrEmpty(detail) ? "" : " — " + detail);
            if (cond) passed++; else failed++;
            log.WriteLine(line);
            log.Flush();
        }

        static void Note(string s) { log.WriteLine("      " + s); log.Flush(); }

        public static int Run(string source, string logFile, bool live)
        {
            passed = 0; failed = 0;
            string work = Path.Combine(Path.GetTempPath(), "StartPack", "zapretcheck-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            using (log = new StreamWriter(logFile, false, new UTF8Encoding(false)))
            {
                Note("Старт-пак " + Core.Version + " — проверка zapret «" + source + "»" + (live ? " с запуском" : ""));
                try
                {
                    Directory.CreateDirectory(work);
                    string dir = Prepare(source, work);
                    if (dir != null) CheckDir(dir, work, live);
                }
                catch (Exception ex) { Ok(false, "проверка упала", ex.ToString()); }
                Note("итог: прошло " + passed + ", не прошло " + failed);
            }
            try { Directory.Delete(work, true); } catch { }
            return failed == 0 ? 0 : 1;
        }

        // Источник → папка zapret (как после обновления в Старт-паке).
        static string Prepare(string source, string work)
        {
            if (Directory.Exists(source)) { Note("папка: " + source); return source; }
            string zip = source;
            if (!File.Exists(source))
            {
                Release r = source.Equals("latest", StringComparison.OrdinalIgnoreCase)
                    ? Core.LatestRelease(Repo).GetAwaiter().GetResult()
                    : ReleaseByTag(source);
                Note("выпуск " + r.Tag + ": " + string.Join(", ", r.Assets.Select(a => a.Key)));
                string url = Core.PickAsset(new Item { UpdateKind = "zapret" }, r);
                Ok(url != null, "в выпуске есть .zip, который выбирает обновление Старт-пака", url);
                if (url == null) return null;
                zip = Path.Combine(work, "zapret.zip");
                using (WebClient wc = Core.NewClient()) wc.DownloadFile(url, zip);
                Note("скачан: " + new FileInfo(zip).Length / 1024 + " КБ");
            }
            string dir = null;
            try { dir = Core.InstallZapret(zip, null, Path.Combine(work, "zapret-discord-youtube-new")); }
            catch (Exception ex) { Ok(false, "архив распаковывается как при обновлении", ex.Message); return null; }
            Ok(Directory.Exists(dir), "архив распаковывается как при обновлении", dir);
            return dir;
        }

        static Release ReleaseByTag(string tag)
        {
            using (WebClient wc = Core.NewClient())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                Core.ApiToken(wc);
                string s = wc.DownloadString("https://api.github.com/repos/" + Repo + "/releases/tags/" + Uri.EscapeDataString(tag));
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(s);
                var r = new Release { Tag = Convert.ToString(d["tag_name"]) };
                var assets = d["assets"] as System.Collections.IEnumerable;
                if (assets != null)
                    foreach (object o in assets)
                    {
                        var a = o as Dictionary<string, object>;
                        if (a != null) r.Assets.Add(new KeyValuePair<string, string>(Convert.ToString(a["name"]), Convert.ToString(a["browser_download_url"])));
                    }
                return r;
            }
        }

        static void CheckDir(string dir, string work, bool live)
        {
            // 1. Папка узнаётся как zapret: так Старт-пак решает, что у карточки обновления zapret и пилюля YouTube
            Ok(Core.IsZapretDir(dir), "папка узнаётся как zapret (service.bat и bin\\winws*.exe)",
                string.Join(", ", SafeFiles(Path.Combine(dir, "bin"), "*.exe").Select(Path.GetFileName)));
            string ver = Core.ZapretVersion(dir);
            Ok(!string.IsNullOrEmpty(ver), "версия читается из service.bat", ver);

            // 2. Стратегии
            List<string> bats = SafeFiles(dir, "general*.bat").Select(Path.GetFileName).ToList();
            Ok(bats.Count >= 5, "стратегий general*.bat достаточно", bats.Count.ToString());
            string main = bats.Contains("general (ALT).bat") ? "general (ALT).bat" : bats.Contains("general.bat") ? "general.bat" : null;
            Ok(main != null, "есть стратегия, которую Старт-пак берёт по умолчанию (general (ALT).bat или general.bat)", main);
            if (main != null)
                Ok(Core.KindFromPath(Path.Combine(dir, main)) == "zapret", "карточка на " + main + " получает тип zapret");

            // 3. Каждая стратегия запускает программу, которую Старт-пак видит как zapret, и она есть в bin
            var bad = new List<string>();
            var exes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string b in bats)
            {
                string text = File.ReadAllText(Path.Combine(dir, b));
                var m = Regex.Match(text, @"(?:%BIN%|bin\\)""?([^""\s\\]+\.exe)", RegexOptions.IgnoreCase);
                if (!m.Success) { bad.Add(b + ": не нашёл, что запускает"); continue; }
                string exe = m.Groups[1].Value;
                exes.Add(exe);
                if (!Core.IsZapretProc(exe)) bad.Add(b + ": запускает " + exe + " — Старт-пак такое не узнаёт");
                else if (!File.Exists(Path.Combine(dir, "bin", exe))) bad.Add(b + ": " + exe + " нет в bin");
            }
            Ok(bad.Count == 0, "стратегии запускают программу, которую Старт-пак видит как zapret (" + string.Join(", ", exes) + ")",
                bad.Count > 0 ? string.Join("; ", bad.Take(5)) : null);

            // 4. Тест стратегий: где лежит и в каком виде пишет результаты (их читает «Подобрать тестом»)
            string ps1 = Path.Combine(dir, "utils", "test zapret.ps1");
            Ok(File.Exists(ps1), "есть тест стратегий utils\\test zapret.ps1");
            if (File.Exists(ps1))
            {
                string t = File.ReadAllText(ps1);
                Ok(t.Contains("\"test results\""), "результаты теста — в utils\\test results");
                Ok(t.Contains("Config: $config (Type: $type)"), "в результатах есть строки «Config: … (Type: …)»");
                Ok(Regex.IsMatch(t, @"\$name\s*:\s*\$http\s*\|\s*Ping:\s*\$ping"), "в результатах есть строки «сайт : HTTP… | Ping: …»");
            }
            string targets = Path.Combine(dir, "utils", "targets.txt");
            if (File.Exists(targets))
            {
                string tt = File.ReadAllText(targets);
                Ok(Regex.IsMatch(tt, @"(?m)^\s*YouTube\w*\s*=") && Regex.IsMatch(tt, @"(?m)^\s*Discord\w*\s*="),
                    "тест проверяет сайты YouTube… и Discord… (по ним Старт-пак считает качество)");
            }
            // разбор результатов на образце в формате нового теста
            var sample = new[]
            {
                "Config: " + (main ?? "general.bat") + " (Type: standard)",
                "  YouTubeWeb            : HTTP:OK      TLS1.2:OK    TLS1.3:OK    | Ping: 51 ms",
                "  DiscordMain           : HTTP:OK      TLS1.2:OK    TLS1.3:OK    | Ping: 40 ms",
                "  DiscordGateway        : HTTP:ERROR   TLS1.2:ERROR TLS1.3:ERROR | Ping: Timeout",
            };
            var parsed = StrategyQuality.ParseTest(sample, DateTime.Now);
            Ok(parsed.Count == 1 && parsed[0].YtOk && parsed[0].YtMs == 51 && parsed[0].DcMs == 40, "Старт-пак читает результаты теста");

            // 5. Перенос настроек при обновлении: свои списки, флажки utils\*.enabled, режим ipset
            Ok(File.Exists(Path.Combine(dir, "lists", "ipset-all.txt")), "есть lists\\ipset-all.txt (режим ipset переносится)");
            string svc = File.ReadAllText(Path.Combine(dir, "service.bat"));
            foreach (string flag in Regex.Matches(svc, @"utils\\([\w-]+\.enabled)").Cast<Match>().Select(x => x.Groups[1].Value).Distinct())
                Note("флажок настроек: utils\\" + flag);
            string oldDir = Path.Combine(work, "old"), newDir = Path.Combine(work, "migrated");
            CopyDir(dir, oldDir);
            CopyDir(dir, newDir);
            Directory.CreateDirectory(Path.Combine(oldDir, "utils"));
            File.WriteAllText(Path.Combine(oldDir, "lists", "list-general-user.txt"), "example-startpack.org\r\n");
            File.WriteAllText(Path.Combine(oldDir, "utils", "game_filter.enabled"), "all\r\n");
            Core.MigrateZapret(oldDir, newDir);
            Ok(File.Exists(Path.Combine(newDir, "lists", "list-general-user.txt")) &&
               File.ReadAllText(Path.Combine(newDir, "lists", "list-general-user.txt")).Contains("example-startpack.org"),
               "свои списки переносятся в новую версию");
            Ok(!Directory.Exists(Path.Combine(newDir, "utils")) || File.Exists(Path.Combine(newDir, "utils", "game_filter.enabled")),
               "флажки настроек (игровой фильтр и др.) переносятся");

            // 6. YouTube WS (с 2.0): Старт-пак читает режимы из service.bat и пишет «mode=…» в utils\youtube_ws.enabled
            if (svc.IndexOf("youtube_ws", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ZapretCtl.WsInfo w = ZapretCtl.YoutubeWs(newDir);
                Ok(w != null && w.Modes.Contains("disabled") && w.Modes.Contains(w.Default), "Старт-пак понимает настройку YouTube WS",
                    w == null ? "режимы не нашлись" : "режимы: " + string.Join(", ", w.Modes) + ", по умолчанию " + w.Default + ", файл " + Path.GetFileName(w.File));
                Ok(svc.Contains("mode=[a-z][a-z0-9-]*") && svc.Contains("echo mode=%YoutubeWSMode%"), "service.bat хранит YouTube WS строкой «mode=…»");
                if (w != null)
                {
                    string other = w.Modes.FirstOrDefault(m => m != w.Current && m != "disabled") ?? "disabled";
                    ZapretCtl.SetYoutubeWs(newDir, other);
                    ZapretCtl.WsInfo back = ZapretCtl.YoutubeWs(newDir);
                    Ok(back != null && back.Current == other, "переключение YouTube WS сохраняется", other);
                    ZapretCtl.SetYoutubeWs(oldDir, "disabled");
                    File.Delete(Path.Combine(newDir, "utils", Path.GetFileName(w.File)));
                    Core.MigrateZapret(oldDir, newDir);
                    ZapretCtl.WsInfo moved = ZapretCtl.YoutubeWs(newDir);
                    Ok(moved != null && moved.Current == "disabled", "выбранный YouTube WS переносится при обновлении");
                }
            }
            else Note("настройки YouTube WS в этой версии нет");

            if (live) LiveRun(dir, main);
        }

        // Запустить стратегию, как это делает карточка, убедиться, что Старт-пак видит zapret, и остановить его.
        static void LiveRun(string dir, string bat)
        {
            if (bat == null) return;
            bool wasRunning = Core.ZapretRunning();
            if (wasRunning) { Note("zapret уже работает на этом ПК — запуск не проверяю"); return; }
            var psi = new ProcessStartInfo("cmd.exe", "/c \"call \"" + Path.Combine(dir, bat) + "\" < nul\"")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir
            };
            using (Process p = Process.Start(psi)) p.WaitForExit(60000);
            bool up = false;
            for (int i = 0; i < 60 && !up; i++) { up = Core.ZapretRunning(); if (!up) Thread.Sleep(500); }
            var names = Core.ZapretProcesses().Select(x => { string n = x.ProcessName; x.Dispose(); return n; }).ToList();
            Ok(up, "стратегия запускается, и Старт-пак видит zapret запущенным", string.Join(", ", names));
            var item = Templates.ZapretAt(Path.Combine(dir, bat));
            Ok(Core.IsRunning(item, Core.RunningNames()), "карточка zapret показывает «работает»");

            var kill = new ProcessStartInfo("cmd.exe", "/c " + Core.KillZapret) { UseShellExecute = false, CreateNoWindow = true };
            using (Process k = Process.Start(kill)) k.WaitForExit(20000);
            bool down = false;
            for (int i = 0; i < 20 && !down; i++) { down = !Core.ZapretRunning(); if (!down) Thread.Sleep(500); }
            Ok(down, "«Остановить» закрывает zapret");
        }

        static List<string> SafeFiles(string dir, string mask)
        {
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, mask).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }
}
