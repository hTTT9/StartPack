// «Почему не работает?» — нажатие на красную таблетку в строке «связь»: причина и одна кнопка, которая её исправит.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        bool diagBusy;

        async Task<DiagState> CollectDiag(NetTarget t)
        {
            RefreshVpn();
            var running = Core.RunningNames();
            var s = new DiagState { Target = t.Name, Error = t.Error ?? "" };

            // Интернет вообще есть? Google, Яндекс и Cloudflare в России открываются без обхода.
            // Не ответил никто — пробуем ещё раз: связь через VPN бывает пропадает на секунды.
            s.Internet = false;
            for (int attempt = 0; attempt < 2 && !s.Internet; attempt++)
            {
                if (attempt > 0) await Task.Delay(1500);
                var probes = new[]
                {
                    new NetTarget { Name = "Google", Url = "https://www.google.com/generate_204" },
                    new NetTarget { Name = "Яндекс", Url = "https://ya.ru/" },
                    new NetTarget { Name = "Cloudflare", Url = "https://www.cloudflare.com/cdn-cgi/trace" }
                };
                await Task.WhenAll(probes.Select(NetCheck.Check).ToArray());
                s.Internet = probes.Any(p => p.State == "ok");
            }

            s.Zapret = cfg.Items.FirstOrDefault(i => i.UpdateKind == "zapret");
            if (s.Zapret != null)
            {
                s.ZapretFound = Core.PathExists(s.Zapret.Path);
                s.ZapretRunning = Core.ZapretRunning(running);
                s.Strategy = ZapretCtl.Current(s.Zapret);
                if (s.ZapretFound) s.ForeignDrivers = ZapretCtl.Foreign(ZapretCtl.Dir(s.Zapret)).Count;
                s.BetterStrategy = Diagnosis.BetterStrategy(s.Zapret, t.Name, ZapretCtl.Strategies(s.Zapret));
            }
            s.VpnAll = cfg.Items.Where(v => VpnCtl.IsVpn(v) && Core.PathExists(v.Path)).ToList();
            s.VpnOn = cfg.Items.Where(v => VpnCtl.IsVpn(v) && VpnCtl.IsConnected(v, vpn)).ToList();
            s.TgProxy = cfg.Items.FirstOrDefault(i => i.Repo.Equals("Flowseal/tg-ws-proxy", StringComparison.OrdinalIgnoreCase));
            if (s.TgProxy != null) s.TgProxyRunning = Core.IsRunning(s.TgProxy, running);
            s.TgPort = NetCheck.TgWsPort();
            s.ByeDpi = Bypass.Find(cfg);
            if (s.ByeDpi != null) s.ByeDpiRunning = Bypass.Running(running);
            s.ViaBypassApps = cfg.Items.Count(i => i.ViaBypass && Bypass.ProxyKind(i) != null);
            s.Spotify = cfg.Items.FirstOrDefault(i => i.Special == "spotify");
            if (s.Spotify != null)
                try { s.SpotifyHostsIps = HostsFix.CurrentIps() ?? new List<string>(); } catch { }
            return s;
        }

        async Task ExplainNet(NetTarget t)
        {
            if (diagBusy || netChecking) return;
            diagBusy = true;
            try
            {
                Status("Ищу, почему не работает " + t.Name + "…");
                DiagState s = await CollectDiag(t);
                DiagFix f = Diagnosis.For(s);
                Journal.Write("связь", "почему не работает " + t.Name + ": " + f.Title + (f.Action != null ? " → " + f.Action : ""));
                Status(t.Name + ": " + f.Title + ".");
                if (testLog != null) { Log("подсказка для " + t.Name + ": " + f.Title + " | действие " + (f.Action ?? "-") + " | " + f.Text.Replace("\n", " ")); return; }

                string text = f.Text + (string.IsNullOrEmpty(s.Error) ? "" : "\n\nПроверка связи: " + s.Error + ".");
                bool act;
                using (var m = new MsgForm(f.Title, text, f.Label ?? "Понятно", f.Label != null ? "Закрыть" : null))
                    act = m.ShowDialog(this) == DialogResult.Yes && f.Action != null;
                if (act) await ApplyFix(f);
            }
            finally { diagBusy = false; }
        }

        async Task ApplyFix(DiagFix f)
        {
            Item z = f.Item;
            try
            {
                switch (f.Action)
                {
                    case "stop-zapret":
                        await ZapretStop(z);
                        if (!Core.ZapretRunning()) { zapretPausedForVpn = true; SetMsg(z, "на паузе, пока подключён VPN", false); }
                        break;
                    case "start-zapret":
                    case "start-item":
                        await RunOne(z, false);
                        break;
                    case "restart-item":
                        await StopItem(z);
                        await Task.Delay(800);
                        await RunOne(z, false);
                        break;
                    case "add-zapret":
                        await AddTemplate("zapret");
                        break;
                    case "install-zapret":
                        Item fresh = await DownloadZapretFresh(z);
                        z.Path = fresh.Path;
                        SaveCfg();
                        RefreshState();
                        break;
                    case "takeover":
                        await ZapretTakeOver(z);
                        break;
                    case "switch":
                        await ZapretSwitch(z, f.Bat);
                        break;
                    case "test":
                        await ZapretTest(z);
                        return;   // тест сам проверяет связь и предлагает стратегию
                    case "vpn-disconnect":
                        await VpnDisconnect(z);
                        Item zap = ZapretItem();
                        if (zap != null && !Core.ZapretRunning() && !AnyVpnConnected())
                        {
                            zapretPausedForVpn = false;
                            await RunOne(zap, false);
                        }
                        break;
                    case "vpn-connect":
                        await VpnConnect(z);
                        break;
                    case "bypass-test":
                        await BypassTest(z);
                        return;
                    case "bypass-apps":
                        ChooseBypassApps(z);
                        return;
                    case "fixhosts":
                        await FixHosts(z, Core.RunningNames().Contains("Spotify"));
                        break;
                }
            }
            catch (Win32Exception) { Status("Отменено — для этого нужны права администратора."); return; }
            catch (Exception ex) { Status("Не получилось: " + ex.Message); Journal.Write("связь", "исправление «" + f.Action + "» не удалось: " + ex.Message); return; }
            await Task.Delay(1500);
            await CheckNet(true);
        }
    }
}
