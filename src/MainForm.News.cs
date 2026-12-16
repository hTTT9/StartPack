// Когда показывать «Что нового», знакомство и «Вышла новая версия».

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        bool newsOpen;

        // После обновления — «Что нового» один раз; при самом первом запуске — знакомство.
        void MaybeShowWhatsNew()
        {
            if (testLog != null || !Visible || newsOpen) return;
            string seen = cfg.SeenVersion ?? "";
            if (seen == Core.Version) return;
            cfg.SeenVersion = Core.Version;
            SaveCfg();
            if (Core.FirstRun) { ShowWelcome(); return; }
            // Обновились с версии, где этого окна ещё не было, — показать только текущую.
            if (seen.Length == 0) seen = "3.9.3";
            List<NewsRelease> rel = WhatsNew.Since(seen);
            if (rel.Count > 0) ShowWhatsNew(rel, true);
        }

        void ShowWhatsNew(List<NewsRelease> rel, bool afterUpdate)
        {
            if (rel == null || rel.Count == 0) return;
            List<NewsItem> items = rel.SelectMany(r => r.Items).ToList();
            string title = rel.Count == 1 ? "Что нового в " + rel[0].Version : "Что нового: " + rel.Last().Version + " → " + rel[0].Version;
            string sub = afterUpdate
                ? "Старт-пак обновлён до " + Core.Version + " — список программ и настройки на месте. Нажмите «Подробнее», чтобы узнать, как пользоваться новым."
                : "Нажмите «Подробнее», чтобы узнать, как пользоваться новым.";
            ShowNews(new WhatsNewForm(title, sub, items, "Понятно", null, "Все изменения на GitHub", SelfUpdate.ReleasesPage));
        }

        void ShowWelcome()
        {
            ShowNews(new WhatsNewForm("Добро пожаловать в Старт-пак",
                "Старт-пак запускает нужные программы одной кнопкой и следит, чтобы YouTube, Discord, Telegram и Spotify работали. Пять вещей, которые стоит знать:",
                WhatsNew.Welcome, "Начать", null, null, null));
        }

        void ShowNews(WhatsNewForm f)
        {
            newsOpen = true;
            string act;
            using (f)
            {
                f.ShowDialog(this);
                act = f.ChosenAction;
            }
            newsOpen = false;
            if (act != null) BeginInvoke(new Action(async () => await NewsAction(act)));
        }

        async Task NewsAction(string act)
        {
            Journal.Write("что нового", "нажато «" + act + "»");
            switch (act)
            {
                case "add-byedpi": await AddByeDpi(); break;
                case "check-net": await CheckNet(true); break;
                case "help": ShowHelp(); break;
            }
        }

        // Нашлась новая версия: окно «Вышел Старт-пак …» сразу, а после «Позже» — не чаще раза в 3 дня, пока не обновятся.
        // Всё это время в шапке видна кнопка «Обновить».
        public const int OfferEveryDays = 3;

        public static bool OfferDue(string offeredVersion, string offeredAt, string version, DateTime now)
        {
            if ((offeredVersion ?? "") != version) return true;          // новая версия — предложить сразу
            DateTime at;
            if (!DateTime.TryParse(offeredAt ?? "", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out at)) return true;
            return (now - at).TotalDays >= OfferEveryDays;
        }

        bool loadingOffer;
        async Task OfferSelfUpdate(SelfUpdate.Info i)
        {
            if (testLog != null || Program.Preview || !Visible || newsOpen || loadingOffer || i == null || !i.Newer) return;
            if (!OfferDue(cfg.OfferedVersion, cfg.OfferedAt, i.Version, DateTime.Now)) return;
            List<NewsItem> items;
            loadingOffer = true;
            try { items = await NewsOf(i); }
            finally { loadingOffer = false; }
            // Пока загружали описание, окно могли снова свернуть в трей.
            if (IsDisposed || !Visible || newsOpen) return;
            bool go = ShowOffer(i.Version, items);
            cfg.OfferedVersion = i.Version;
            cfg.OfferedAt = DateTime.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            SaveCfg();
            Journal.Write("обновление", "предложено " + i.Version + ": " + (go ? "обновить сейчас" : "позже, напомню через " + OfferEveryDays + " дня"));
            if (go) await RunSelfUpdate(true);
            else Status("Хорошо, напомню через " + OfferEveryDays + " дня. Обновиться можно в любой момент — кнопка «Обновить» вверху.");
        }

        // Что будет в обновлении: подробные новинки из whatsnew.json выпуска, а если его нет — строки описания выпуска.
        async Task<List<NewsItem>> NewsOf(SelfUpdate.Info i)
        {
            if (i.NewsUrl != null)
            {
                try
                {
                    string json;
                    using (var wc = Core.NewClient())
                    {
                        var dl = wc.DownloadStringTaskAsync(i.NewsUrl);
                        if (await Task.WhenAny(dl, Task.Delay(6000)) != dl) throw new TimeoutException();
                        json = dl.Result;
                    }
                    List<NewsItem> rich = WhatsNew.FromJson(json, i.Version);
                    if (rich.Count > 0) return rich;
                }
                catch (Exception ex) { Journal.Write("обновление", "whatsnew.json не прочитан: " + ex.Message); }
            }
            List<NewsItem> notes = WhatsNew.FromNotes(i.Notes);
            if (notes.Count == 0) notes.Add(new NewsItem { Glyph = Glyph.Check, Short = "Подробности — на странице выпуска на GitHub." });
            return notes;
        }

        bool ShowOffer(string version, List<NewsItem> items)
        {
            newsOpen = true;
            bool go;
            bool rich = items.Any(x => x.HasMore);
            using (var f = new WhatsNewForm("Вышел Старт-пак " + version,
                Program.Preview ? "Пример окна обновления. В тестовой сборке кнопка «Обновить сейчас» не устанавливает программу." :
                "У вас " + Core.Version + ". " + (rich ? "Вот что изменится — «Подробнее» расскажет о каждой новинке. " : "") +
                "Обновление займёт несколько секунд: Старт-пак скачает новую версию с GitHub, проверит её и перезапустится. Список программ и настройки сохранятся.",
                items, "Обновить сейчас", "Позже", "Подробнее на GitHub", SelfUpdate.ReleasesPage))
                go = f.ShowDialog(this) == DialogResult.Yes;
            newsOpen = false;
            return go;
        }
    }
}
