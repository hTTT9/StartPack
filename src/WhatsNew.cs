// «Что нового»: что показать после обновления (по версиям), знакомство при первом запуске и предложение обновиться.
// У каждой новинки — короткая строка для списка и, если нужно, объяснение, шаги «как пользоваться» и кнопка «Попробовать».

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace StartPack
{
    public class NewsItem
    {
        public string Glyph = StartPack.Glyph.Star, Title = "", Short = "", Details = "";
        public string[] Steps = new string[0];
        public string Action, ActionLabel;   // действие в Старт-паке: add-byedpi, check-net, help
        public bool HasMore { get { return Details.Length > 0 || Steps.Length > 0; } }
    }

    public class NewsRelease
    {
        public string Version;
        public List<NewsItem> Items = new List<NewsItem>();
    }

    public static class WhatsNew
    {
        // Сначала самые новые. Каждый выпуск — новинки, ради которых стоит открыть окно (мелкие правки — только в CHANGELOG).
        public static readonly List<NewsRelease> Releases = new List<NewsRelease>
        {
            new NewsRelease
            {
                Version = "3.9.7",
                Items =
                {
                    new NewsItem {Title="Подбор стратегии zapret", Short="Выберите сервисы и сравните стратегии прямо в Старт-паке. История и подробности сохраняются.", Details="Быстрая проверка сравнивает до пяти стратегий, полная — все доступные. В конце программа возвращает прежнее состояние. Применить рекомендацию можно отдельно."},
                    new NewsItem {Title="SpotifyHostsFix в комплекте", Short="Нажмите «Установить фикс» на карточке Spotify. Для изменения hosts отдельно выберите «Починить hosts»."},
                    new NewsItem {Title="Цвета фона и статусов", Short="Выберите отдельные цвета запущенных и остановленных программ. Настроенный фон применяется сразу при открытии."},
                    new NewsItem {Title="VPN и zapret", Short="В меню мини-панели можно скрыть лишние клиенты и переключиться с VPN на zapret."},
                    new NewsItem {Title="Мини-панель", Short="Сразу виден результат настройки. Перетаскивайте кнопки с Ctrl или меняйте порядок в списке. Исправлен показ оверлея при открытии."}
                }
            },
            new NewsRelease
            {
                Version = "3.9.5",
                Items =
                {
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Download, Title = "Уведомления об обновлениях",
                        Short = "В версии 3.9.5 исправлен показ окна обновления при открытии из трея.",
                        Details = "Если новая версия найдена в фоне, Старт-пак предложит её при открытии окна. После выбора «Позже» напоминание появится не раньше чем через три дня."
                    },
                    new NewsItem
                    {
                        Title = "Поддержка авторов на GitHub",
                        Short = "У TG WS Proxy, zapret и ByeDPI появилась звезда на карточке.",
                        Details = "Нажмите звезду, чтобы открыть страницу проекта. Если хотите поддержать авторов, нажмите Star на GitHub."
                    },
                    new NewsItem
                    {
                        Title = "Ровные строки в списке",
                        Short = "Статусы выровнены в одну колонку. Кнопки запуска разделов и меню стоят точно над переключателями и меню программ."
                    }
                }
            },
            new NewsRelease
            {
                Version = "3.9.4",
                Items =
                {
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Star, Title = "3.9.4 — очень важное обновление",
                        Short = "Исправлена проверка подписи Cloudflare WARP, добавлена поддержка zapret 2.0.",
                        Details = "Проверка издателя теперь учитывает полное имя Cloudflare, Inc. В главном окне снова доступны проверка и починка hosts для Spotify и управление подключением VPN."
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Shield, Title = "Обход только для браузера и Discord",
                        Short = "Обход блокировок не для всего ПК, а только для отмеченных программ. Остальное работает напрямую.",
                        Details = "Раньше обход делал только zapret — сразу для всего компьютера. Теперь можно иначе: Старт-пак ставит ByeDPI, маленький прокси на этом ПК, " +
                                  "и через него открываются только отмеченные браузеры (Chrome, Opera GX, Edge, Яндекс, Brave, Vivaldi) и Discord.\n\n" +
                                  "Удобно, если zapret мешает другим программам или обход нужен только в одном браузере. Основным остаётся zapret: ByeDPI появляется под ним выключенным, а вместе они не работают — Старт-пак следит за этим сам.\n\n" +
                                  "Ограничения: голосовые каналы Discord через прокси не идут, Firefox не поддерживается.",
                        Steps = new[]
                        {
                            "Карточка «Обход для выбранных программ (ByeDPI)» уже в списке — под zapret, выключенная. Нажмите на ней «Установить»: Старт-пак скачает ByeDPI и проверит его.",
                            "Отметьте программы, которые должны идти через обход. Найденные на ПК браузеры можно сразу добавить в список.",
                            "Включите переключатель у карточки ByeDPI — zapret в «Запустить всё» выключится сам. Вернуться на zapret — включить его переключатель.",
                            "Отключите VPN и нажмите на карточке ByeDPI «Набор» → «Подобрать тестом»: Старт-пак найдёт набор, который работает у вашего провайдера.",
                            "Открывайте браузер и Discord из Старт-пака — так они пойдут через обход. Пока работает zapret, они открываются как обычно: обход делает он.",
                        },
                        Action = "add-byedpi", ActionLabel = "Настроить сейчас"
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Eye, Title = "Новый вид",
                        Short = "Две обновлённые темы, спокойные плитки и настройка оформления с предпросмотром.",
                        Details = "• Нажмите на папку рядом с «Профиль». По умолчанию карточки сгруппированы по типу. В режиме «Свои разделы» перетащите карточку на заголовок или между программами другого раздела. В режиме «Без разделов» перетаскивайте карточки в любом порядке. «Запустить всё» следует порядку списка.\n\n" +
                                  "• Под заголовком — плашка состояния: «Всё работает», «Работает 4 из 5» или что именно не так. Если что-то не открывается, она нажимается и подскажет, что делать.\n\n" +
                                  "• Сообщения о том, что только что произошло, всплывают внизу окна и исчезают сами.\n\n" +
                                  "• У программ, которые идут через обход ByeDPI, на значке маленький щит.\n\n" +
                                  "• В «Настройки» → «Оформление» выберите акцент, размер карточек и текста, скругление и анимации. Подробности программы — в меню «⋯» её карточки.",
                        Steps = new[]
                        {
                            "Стрелка слева сворачивает раздел. Нажмите на название, чтобы выбрать цвет и значок. «Запустить» справа откроет включённые программы раздела.",
                            "Лупа или Ctrl+F — поиск по названию и фильтр «Только запущенные». Esc вернёт список. Фильтр не меняет состав запуска.",
                            "Кнопка вида рядом с профилем переключает список и плитки. Там же можно скрыть индикаторы связи.",
                            "Перетащите заголовок, чтобы поменять разделы местами. Порядок разделов — это и порядок «Запустить всё».",
                            "Выбрать режим — кнопка «Разделы» рядом с профилем. Карточку в свой раздел — «⋯» → «Раздел».",
                            "Карточки внутри раздела двигаются мышью или стрелками ↑ ↓ — в любом порядке.",
                            "Тема — там же, на вкладке «Вид».",
                        }
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Search, Title = "«Почему не работает?»",
                        Short = "Красная таблетка в строке «связь» теперь нажимается: Старт-пак найдёт причину и исправит её одной кнопкой.",
                        Details = "Если YouTube, Discord, Spotify или Telegram не открываются, нажмите на красную таблетку вверху. Старт-пак сам проверит, что не так, и предложит одно действие. Например:\n\n" +
                                  "• zapret и VPN включены вместе — «Остановить zapret»;\n" +
                                  "• стратегия zapret перестала работать — «Переключить» на ту, что работала раньше, или «Подобрать тестом»;\n" +
                                  "• не отвечает сервер VPN, сервер Spotify из hosts или TG WS Proxy — подскажет, что сделать.\n\n" +
                                  "Если Старт-пак свёрнут к часам, уведомление «Нет связи» тоже открывает подсказку.",
                        Action = "check-net", ActionLabel = "Проверить связь сейчас"
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Check, Title = "zapret 2.0",
                        Short = "Новая версия zapret от Flowseal снова работает со Старт-паком: запуск, остановка, стратегии, проверка YouTube.",
                        Details = "В zapret 2.0 программа обхода называется winws2.exe вместо winws.exe, и Старт-пак её не узнавал: карточка не видела, что zapret запущен, а из строки «связь» пропадал YouTube.\n\n" +
                                  "Теперь Старт-пак понимает и старые версии zapret, и новые. Если карточка zapret успела потерять свой тип, она восстановится сама. Делать ничего не нужно."
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Play, Title = "YouTube WS",
                        Short = "Если видео на YouTube не грузятся или идут рывками — новая настройка zapret 2.0 прямо на карточке.",
                        Details = "В zapret 2.0 появился отдельный режим для загрузки видео с YouTube — «YouTube WS». Он чаще чинит видео, но может замедлить загрузку: скорость зависит от того, насколько близко к вам сервер YouTube.\n\n" +
                                  "Раньше его можно было поменять только в чёрном окне service.bat. Теперь — в меню стратегии на карточке zapret. Выбранный режим переносится при обновлении zapret.",
                        Steps = new[]
                        {
                            "На карточке zapret нажмите «Стратегия».",
                            "Откройте «YouTube WS» и выберите режим. «По умолчанию» — тот, что предлагает сам zapret.",
                            "Согласитесь перезапустить zapret — режим заработает сразу.",
                        }
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Star, Title = "Спасибо авторам",
                        Short = "Старт-пак собран из бесплатных проектов. Меню карточек zapret, ByeDPI и TG WS Proxy ведёт на GitHub — поставьте авторам звезду.",
                        Details = "zapret — проект Flowseal (ядро — bol-van), ByeDPI — проект hufrea, TG WS Proxy — снова Flowseal. Без них Старт-пака бы не было.\n\n" +
                                  "Звезда на GitHub — бесплатный и самый простой способ сказать авторам спасибо и помочь проекту найти новых людей. Нужен только вход в GitHub.\n\n" +
                                  "Если нравится и сам Старт-пак — «Настройки» → «Обновления» → «Звезда на GitHub».",
                        Steps = new[]
                        {
                            "Нажмите «⋯» → «Проект на GitHub» на карточке zapret, ByeDPI или TG WS Proxy — откроется страница проекта.",
                            "Вверху справа на странице нажмите «Star».",
                        }
                    },
                    new NewsItem
                    {
                        Glyph = StartPack.Glyph.Sync, Title = "Старт-пак проверяется каждый день",
                        Short = "Каждое утро GitHub пробует Старт-пак на свежей версии zapret, чтобы обновления Flowseal больше не ломали его тихо."
                    },
                }
            },
        };

        // Знакомство при первом запуске.
        public static readonly List<NewsItem> Welcome = new List<NewsItem>
        {
            new NewsItem
            {
                Glyph = StartPack.Glyph.Play, Title = "Всё одной кнопкой",
                Short = "«Запустить всё» открывает по порядку всё, что включено переключателем на карточках.",
                Steps = new[]
                {
                    "Включите переключатель у программ, которые нужны каждый день.",
                    "Нажмите «Запустить всё» вверху — Старт-пак откроет их по очереди: сначала обход блокировок, потом прокси и VPN, потом мессенджеры.",
                    "Чтобы всё стартовало само, включите «Запуск с Windows» внизу справа.",
                }
            },
            new NewsItem
            {
                Glyph = StartPack.Glyph.Download, Title = "Чего нет — Старт-пак поставит",
                Short = "У каждой программы своя карточка. Нет программы на ПК — кнопка «Установить» скачает её с официального сайта.",
                Details = "Перед установкой Старт-пак проверяет цифровую подпись или контрольную сумму установщика — подменённый файл не запустится. " +
                          "Если автоматически не вышло, «С сайта» откроет официальную страницу загрузки.\n\nВ меню «⋯» на карточке — перезапуск, обновление, перенос выше или ниже, изменение и удаление."
            },
            new NewsItem
            {
                Glyph = StartPack.Glyph.Shield, Title = "Обход блокировок",
                Short = "zapret открывает YouTube и Discord для всего ПК. Если нужно только для браузера — есть обход для выбранных программ.",
                Details = "У zapret несколько стратегий — разных способов обойти блокировку. Какая сработает, зависит от провайдера. «Стратегия» на карточке → «Подобрать тестом» проверит все и предложит лучшую.\n\n" +
                          "Обход только для браузера и Discord: «Добавить» → «Обход только для браузера и Discord».\n\n" +
                          "zapret и VPN вместе включать не нужно — Старт-пак сам ставит zapret на паузу, пока подключён VPN."
            },
            new NewsItem
            {
                Glyph = StartPack.Glyph.Globe, Title = "Строка «связь»",
                Short = "Таблетки YouTube, Discord, Spotify и Telegram вверху: зелёная — работает. Красная — нажмите, и Старт-пак подскажет, в чём дело.",
                Action = "check-net", ActionLabel = "Проверить связь"
            },
            new NewsItem
            {
                Glyph = StartPack.Glyph.Settings, Title = "Если что-то не так",
                Short = "«Возможности» вверху — подробная справка. «⋯» → «Журнал и отчёт» — отчёт, который можно прислать.",
                Action = "help", ActionLabel = "Открыть «Возможности»"
            },
        };

        // Выпуски новее seen и не новее текущей версии — от новых к старым.
        public static List<NewsRelease> Since(string seen)
        {
            return Releases.Where(r => Core.CompareVersions(r.Version, seen) > 0 && Core.CompareVersions(r.Version, Core.Version) <= 0).ToList();
        }

        public static NewsRelease Current { get { return Releases.FirstOrDefault(r => r.Version == Core.Version) ?? Releases.FirstOrDefault(); } }

        // whatsnew.json — те же новинки файлом. Он лежит в выпуске на GitHub, и старая версия Старт-пака показывает
        // по нему «что будет в обновлении» — с «Подробнее» и шагами — ещё до установки.
        public static string ToJson()
        {
            var list = Releases.Select(r => new Dictionary<string, object>
            {
                { "version", r.Version },
                { "items", r.Items.Select(i => new Dictionary<string, object>
                    {
                        { "glyph", i.Glyph }, { "title", i.Title }, { "short", i.Short }, { "details", i.Details }, { "steps", i.Steps }
                    }).ToList() }
            }).ToList();
            return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "format", 1 }, { "releases", list } });
        }

        // Новинки версии из whatsnew.json. Кнопок «Попробовать» нет: их действия есть только в новой версии.
        public static List<NewsItem> FromJson(string json, string version)
        {
            var res = new List<NewsItem>();
            var d = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            object rels;
            if (d == null || !d.TryGetValue("releases", out rels) || !(rels is System.Collections.IEnumerable)) return res;
            foreach (object o in (System.Collections.IEnumerable)rels)
            {
                var r = o as Dictionary<string, object>;
                if (r == null || Convert.ToString(r["version"]) != version) continue;
                foreach (object io in (System.Collections.IEnumerable)r["items"])
                {
                    var it = io as Dictionary<string, object>;
                    if (it == null) continue;
                    Func<string, string> s = k => { object v; return it.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; };
                    var steps = new List<string>();
                    object sv;
                    if (it.TryGetValue("steps", out sv) && sv is System.Collections.IEnumerable && !(sv is string))
                        foreach (object x in (System.Collections.IEnumerable)sv) steps.Add(Convert.ToString(x));
                    string glyph = s("glyph");
                    res.Add(new NewsItem { Glyph = glyph.Length > 0 ? glyph : StartPack.Glyph.Star, Title = s("title"), Short = s("short"), Details = s("details"), Steps = steps.ToArray() });
                }
            }
            return res;
        }

        // Описание выпуска с GitHub → короткие строки для окна «Вышла новая версия».
        public static List<NewsItem> FromNotes(string notes)
        {
            var list = new List<NewsItem>();
            foreach (string raw in (notes ?? "").Replace("\r", "").Split('\n'))
            {
                string l = raw.Trim();
                if (!l.StartsWith("- ") && !l.StartsWith("* ")) continue;
                l = Regex.Replace(l.Substring(2), @"\*\*|__|`", "").Trim();
                l = Regex.Replace(l, @"\[([^\]]+)\]\([^)]+\)", "$1");
                if (l.Length == 0) continue;
                list.Add(new NewsItem { Glyph = StartPack.Glyph.Check, Short = l });
                if (list.Count == 8) break;
            }
            return list;
        }
    }
}
