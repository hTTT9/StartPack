// «Почему не работает?»: по состоянию ПК находит самую вероятную причину, почему сервис не отвечает,
// и одно действие, которое её исправит. Здесь только решение — окно и кнопки в MainForm.Diag.cs.

using System;
using System.Collections.Generic;
using System.Linq;

namespace StartPack
{
    // Что известно о ПК в момент нажатия на красную таблетку.
    public class DiagState
    {
        public string Target = "";          // YouTube, Discord, Spotify, Telegram
        public string Error = "";           // что сказала проверка связи
        public bool Internet = true;        // открываются ли Google и Яндекс
        public Item Zapret;                 // карточка zapret (null — её нет в списке)
        public bool ZapretFound = true;     // папка zapret на месте
        public bool ZapretRunning;
        public int ForeignDrivers;          // драйвер zapret остался от другой папки
        public string Strategy = "";        // текущая стратегия (general (ALT).bat)
        public string BetterStrategy;       // другая стратегия, на которой этот сервис работал по замерам
        public List<Item> VpnOn = new List<Item>();    // подключённые VPN
        public List<Item> VpnAll = new List<Item>();   // VPN в списке, которые есть на ПК
        public Item TgProxy;
        public bool TgProxyRunning;
        public Item ByeDpi;                 // карточка «обход для выбранных программ»
        public bool ByeDpiRunning;
        public int ViaBypassApps;           // сколько программ отмечено «через обход»
        public Item Spotify;
        public List<string> SpotifyHostsIps = new List<string>();   // SpotifyHostsFix: адреса Spotify в hosts
        public int TgPort = 1443;
    }

    // Причина и действие. Action: recheck, stop-zapret, start-zapret, add-zapret, install-zapret, takeover,
    // switch, test, vpn-disconnect, vpn-connect, start-item, restart-item, fixhosts или null (только совет).
    public class DiagFix
    {
        public string Title, Text, Action, Label, Bat;
        public Item Item;
    }

    public static class Diagnosis
    {
        public static DiagFix For(DiagState s)
        {
            string t = s.Target;
            string vpns = string.Join(", ", s.VpnOn.Select(v => v.Name));

            if (t == "Telegram")
            {
                if (s.TgProxy != null && !s.TgProxyRunning)
                    return Fix("TG WS Proxy не запущен", "Telegram в России работает через TG WS Proxy, а он сейчас закрыт.", "start-item", "Запустить TG WS Proxy", s.TgProxy);
                if (!s.Internet) return NoInternet(s);
                return Fix("TG WS Proxy не достучался до серверов Telegram",
                    "Прокси работает, но сервер Telegram не отвечает. Перезапустите прокси. Если не поможет — проверьте в настройках Telegram, что подключение идёт через прокси 127.0.0.1:" + s.TgPort + ".",
                    s.TgProxy != null ? "restart-item" : "recheck", s.TgProxy != null ? "Перезапустить TG WS Proxy" : "Проверить ещё раз", s.TgProxy);
            }

            if (!s.Internet) return NoInternet(s);

            // zapret и VPN вместе ломают всё, что идёт через туннель
            if (s.VpnOn.Count > 0 && s.ZapretRunning && s.Zapret != null)
                return Fix("zapret и VPN включены вместе",
                    "Подключён " + vpns + ", и работает zapret. Вместе они ломают " + t + ": zapret портит пакеты, которые уже идут через VPN.\n\n" +
                    "Остановите zapret, пока подключён VPN. Когда VPN отключится, Старт-пак запустит zapret снова.",
                    "stop-zapret", "Остановить zapret", s.Zapret);

            if (t == "Spotify")
            {
                // Spotify идёт через подмену адресов в hosts (SpotifyHostsFix) — значит, не отвечает записанный сервер
                if (s.SpotifyHostsIps.Count > 0 && s.Spotify != null)
                    return Fix("Сервер Spotify из hosts не отвечает",
                        "Spotify у вас работает через подмену адресов в hosts (сервер " + string.Join(", ", s.SpotifyHostsIps.Take(2)) + "). " +
                        "Этот сервер сейчас не отвечает. SpotifyHostsFix найдёт живой и запишет его в hosts — Windows спросит права администратора." +
                        (s.VpnOn.Count > 0 ? "\n\nЕсли не поможет — отключите " + vpns + ": VPN может уводить этот адрес в свой туннель." : ""),
                        "fixhosts", "Починить hosts", s.Spotify);
                if (s.VpnOn.Count == 0)
                {
                    Item v = s.VpnAll.FirstOrDefault();
                    return Fix("Spotify работает в России только через VPN",
                        "Spotify ушёл из России и проверяет страну по адресу, с которого вы заходите. zapret тут не поможет: он не меняет адрес.\n\n" +
                        (v != null ? "Подключите VPN с зарубежным сервером." : "Добавьте в список VPN (Happ, WARP или другой) и подключите зарубежный сервер."),
                        v != null ? "vpn-connect" : null, v != null ? "Подключить " + v.Name : null, v);
                }
                return Fix("VPN подключён, но Spotify не отвечает",
                    "Похоже, трафик Spotify идёт мимо VPN: в " + vpns + " включено правило «российские сайты — напрямую» или выбран сервер в России.\n\n" +
                    "Выберите зарубежный сервер или добавьте spotify.com в маршрут через VPN, потом проверьте ещё раз.",
                    "recheck", "Проверить ещё раз", null);
            }

            // YouTube и Discord: обход только для выбранных программ (ByeDPI вместо zapret)
            if (s.ByeDpi != null && !s.ZapretRunning && s.VpnOn.Count == 0 && (s.Zapret == null || !s.Zapret.Enabled || s.ByeDpiRunning))
            {
                if (!s.ByeDpiRunning)
                    return Fix("ByeDPI не запущен", "Обход для выбранных программ делает ByeDPI, а он сейчас закрыт. Без него " + t + " в браузере не откроется.",
                        "start-item", "Запустить ByeDPI", s.ByeDpi);
                if (s.ViaBypassApps == 0)
                    return Fix("Ни одна программа не идёт через обход",
                        "ByeDPI работает, но ни один браузер не отмечен «через обход». Отметьте браузер или Discord — Старт-пак будет открывать их через ByeDPI.",
                        "bypass-apps", "Выбрать программы", s.ByeDpi);
                return Fix("Набор ByeDPI не пробивает " + t,
                    "ByeDPI работает, но " + t + " через него не открывается: провайдер научился распознавать этот приём. Тест по очереди попробует все наборы и предложит рабочий.",
                    "bypass-test", "Подобрать набор тестом", s.ByeDpi);
            }

            // YouTube и Discord
            if (s.Zapret != null && !s.ZapretFound)
                return Fix("Папка zapret не найдена",
                    "Карточка zapret указывает на папку, которой больше нет: её удалили или переименовали. Старт-пак может скачать zapret заново с GitHub, стратегия сохранится.",
                    "install-zapret", "Скачать zapret", s.Zapret);

            if (s.VpnOn.Count > 0)
            {
                Item v = s.VpnOn[0];
                return Fix(t + " не открывается через " + vpns,
                    "Сейчас интернет идёт через VPN, а zapret выключен. Скорее всего, не работает выбранный сервер VPN.\n\n" +
                    "Выберите в " + v.Name + " другой сервер или отключите VPN" + (s.Zapret != null ? " — тогда " + t + " откроет zapret, Старт-пак запустит его сам." : "."),
                    "vpn-disconnect", s.Zapret != null ? "Отключить VPN и включить zapret" : "Отключить VPN", v);
            }

            if (s.Zapret == null)
                return Fix("В списке нет zapret",
                    "В России " + t + " открывается через zapret или VPN. Добавьте zapret — Старт-пак скачает его с GitHub и сам выберет стратегию.",
                    "add-zapret", "Добавить zapret", null);

            if (!s.ZapretRunning)
                return Fix("zapret не запущен", "Без zapret " + t + " в России не открывается.", "start-zapret", "Запустить zapret", s.Zapret);

            if (s.ForeignDrivers > 0)
                return Fix("zapret работает со старым драйвером",
                    "Драйвер zapret остался от другой, старой папки, и обход может не работать. Старт-пак снимет его и запустит zapret из нужной папки.",
                    "takeover", "Перезапустить zapret", s.Zapret);

            string cur = ZapretCtl.Pretty(s.Strategy);
            if (!string.IsNullOrEmpty(s.BetterStrategy))
                return new DiagFix
                {
                    Title = "Стратегия «" + cur + "» не пробивает " + t,
                    Text = "zapret работает, но " + t + " не открывается: провайдер научился распознавать эту стратегию.\n\n" +
                           "По прошлым замерам " + t + " работал на «" + ZapretCtl.Pretty(s.BetterStrategy) + "». Если и она не поможет — «Подобрать тестом» на карточке zapret.",
                    Action = "switch", Label = "Переключить на «" + ZapretCtl.Pretty(s.BetterStrategy) + "»", Item = s.Zapret, Bat = s.BetterStrategy
                };
            return Fix("Стратегия «" + cur + "» не пробивает " + t,
                "zapret работает, но " + t + " не открывается: провайдер научился распознавать эту стратегию. " +
                "Тест по очереди попробует все стратегии и предложит ту, на которой " + t + " и Discord открываются.",
                "test", "Подобрать стратегию тестом", s.Zapret);
        }

        // Стратегия, на которой этот сервис работал по замерам (кроме текущей), — лучшая по надёжности и пингу.
        public static string BetterStrategy(Item z, string target, IList<string> existing)
        {
            if (z == null) return null;
            string cur = ZapretCtl.Current(z);
            bool yt = target == "YouTube";
            return z.Strategies
                .Where(x => !x.Bat.Equals(cur, StringComparison.OrdinalIgnoreCase) && existing.Contains(x.Bat, StringComparer.OrdinalIgnoreCase))
                .Where(x => yt ? x.YtOk : x.DcOk)
                .OrderByDescending(x => x.YtOk && x.DcOk)
                .ThenByDescending(x => x.Score)
                .ThenBy(x => yt ? x.YtMs : x.DcMs)
                .Select(x => x.Bat).FirstOrDefault();
        }

        static DiagFix NoInternet(DiagState s)
        {
            if (s.VpnOn.Count > 0)
            {
                string vpns = string.Join(", ", s.VpnOn.Select(v => v.Name));
                return Fix("Через " + vpns + " ничего не открывается",
                    "Даже Google и Яндекс не отвечают — похоже, не работает сервер VPN. Выберите в " + s.VpnOn[0].Name + " другой сервер или отключите VPN.",
                    "vpn-disconnect", s.Zapret != null ? "Отключить VPN и включить zapret" : "Отключить VPN", s.VpnOn[0]);
            }
            return Fix("Нет интернета",
                "Google и Яндекс тоже не открываются — дело не в блокировке. Проверьте Wi-Fi или кабель и роутер.",
                "recheck", "Проверить ещё раз", null);
        }

        static DiagFix Fix(string title, string text, string action, string label, Item item)
        {
            return new DiagFix { Title = title, Text = text, Action = action, Label = label, Item = item };
        }
    }
}
