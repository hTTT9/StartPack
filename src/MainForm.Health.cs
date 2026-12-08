// Плашка «как дела» под заголовком: одна строка — всё ли работает, а если нет — что именно и что нажать.

using System;
using System.Drawing;
using System.Linq;

namespace StartPack
{
    public partial class MainForm
    {
        // Под заголовком раздела: сколько в нём работает (для VPN — что подключено).
        string SectionNote(string section)
        {
            var run = running ?? Core.RunningNames();
            var items = cfg.Items.Where(i => Sections.Of(i) == section && Core.PathExists(i.Path)).ToList();
            if (items.Count == 0) return null;
            if (section == Sections.Vpn)
            {
                var on = items.Where(v => VpnCtl.IsConnected(v, vpn)).Select(v => v.Name).ToList();
                return on.Count > 0 ? "подключён " + string.Join(", ", on) : "не подключены";
            }
            int up = items.Count(i => Core.IsRunning(i, run));
            return up == 0 ? "ничего не запущено" : "работает " + up + " из " + items.Count;
        }

        // Звёздочка на карточке zapret, ByeDPI, TG WS Proxy: страница проекта на GitHub — спасибо авторам.
        void OpenCredit(Item it)
        {
            Credits.Project p = Credits.For(it);
            if (p == null) return;
            try { Core.ShellOpen(p.Url); }
            catch (Exception ex) { Status("Не открылось: " + ex.Message + " — " + p.Url); return; }
            Journal.Write("спасибо", "открыта страница: " + p.Url);
            Status("Открыл страницу «" + p.Who + "» на GitHub. Звезда ⭐ там вверху справа — простой способ сказать авторам спасибо.");
        }

        void UpdateHealth()
        {
            if (health == null) return;
            Theme t = Theme.Current;
            var run = running ?? Core.RunningNames();
            // что должно работать: включённые в «Запустить всё», установленные, с процессом; VPN подключают по желанию
            var should = cfg.Items.Where(i => i.Enabled && Core.PathExists(i.Path) && Core.ProcNames(i).Length > 0 && !VpnCtl.IsVpn(i)).ToList();
            // пока подключён VPN, zapret на паузе нарочно (вместе они ломают Discord и YouTube) — это не «не запущен»
            var vpnOn = cfg.Items.Where(v => VpnCtl.IsVpn(v) && VpnCtl.IsConnected(v, vpn)).Select(v => v.Name).ToList();
            string note = "";
            if (vpnOn.Count > 0 && cfg.ZapretPauseForVpn && should.RemoveAll(i => i.UpdateKind == "zapret" && !Core.IsRunning(i, run)) > 0)
                note = " · zapret на паузе, пока подключён " + string.Join(", ", vpnOn);
            int up = should.Count(i => Core.IsRunning(i, run));
            var fails = netTargets.Where(x => x.State == "fail").ToList();
            var errs = cfg.Items.Where(i => i.MessageIsError && !string.IsNullOrEmpty(i.Message) && !i.Busy).ToList();

            if (runningAll)
            {
                healthAction = null;
                health.Set("Запускаю всё по очереди…", t.Blue, false, null);
            }
            else if (netChecking)
            {
                healthAction = null;
                health.Set("Проверяю связь…", t.Blue, false, null);
            }
            else if (fails.Count > 0)
            {
                NetTarget first = fails[0];
                healthAction = async () => await ExplainNet(first);
                health.Set("Не открывается: " + string.Join(", ", fails.Select(x => x.Name)) + " — нажмите, подскажу почему", t.Red, true,
                    "Старт-пак проверит, в чём дело, и предложит исправить одной кнопкой");
            }
            else if (errs.Count > 0)
            {
                Item e = errs[0];
                healthAction = () => { int i = cfg.Items.IndexOf(e); cards.Selected = e; cards.ScrollTo(i); cards.Focus(); };
                health.Set(e.Name + ": " + e.Message, t.Amber, true, "Показать карточку");
            }
            else if (should.Count > 0 && up == should.Count)
            {
                healthAction = null;
                bool netOk = netTargets.Count > 0 && netTargets.All(x => x.State == "ok");
                health.Set("Всё работает" + (netOk ? " — связь в порядке" : "") + note, t.Green, false, null);
            }
            else if (up > 0)
            {
                healthAction = null;
                health.Set("Работает " + up + " из " + should.Count + " — «Запустить всё» откроет остальное" + note, t.TextFaint, false,
                    "Не запущены: " + string.Join(", ", should.Where(i => !Core.IsRunning(i, run)).Select(i => i.Name)));
            }
            else
            {
                healthAction = null;
                health.Set(cfg.Items.Count == 0 ? "Список пуст — добавьте программы кнопкой «Добавить» внизу" : "Нажмите «Запустить всё», чтобы начать", t.TextFaint, false, null);
            }
        }
    }
}
