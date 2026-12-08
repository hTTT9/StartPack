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

        // Нашлась новая версия: один раз за версию показать, что в ней, и предложить обновиться.
        async Task OfferSelfUpdate(SelfUpdate.Info i)
        {
            if (testLog != null || !Visible || newsOpen || i == null || !i.Newer) return;
            if ((cfg.OfferedVersion ?? "") == i.Version) return;
            cfg.OfferedVersion = i.Version;
            SaveCfg();
            List<NewsItem> notes = WhatsNew.FromNotes(i.Notes);
            if (notes.Count == 0) notes.Add(new NewsItem { Glyph = Glyph.Check, Short = "Подробности — на странице выпуска на GitHub." });
            bool go;
            newsOpen = true;
            using (var f = new WhatsNewForm("Вышел Старт-пак " + i.Version,
                "У вас " + Core.Version + ". Обновление займёт несколько секунд: Старт-пак скачает новую версию с GitHub, проверит её и перезапустится. Список программ и настройки сохранятся.",
                notes, "Обновить сейчас", "Позже", "Подробнее на GitHub", SelfUpdate.ReleasesPage))
                go = f.ShowDialog(this) == DialogResult.Yes;
            newsOpen = false;
            Journal.Write("обновление", "предложено " + i.Version + ": " + (go ? "обновить сейчас" : "позже"));
            if (go) await RunSelfUpdate(true);
            else Status("Новая версия " + i.Version + " — когда будет удобно, кнопка «Обновить» вверху.");
        }
    }
}
