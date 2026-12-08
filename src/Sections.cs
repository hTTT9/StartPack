// Разделы списка: «Обход блокировок» (zapret, ByeDPI, TG WS Proxy) → «Программы» → «VPN».
// Порядок разделов — это и порядок «Запустить всё»: сначала обход, потом программы, VPN — в конце (их обычно включают вручную).

using System;
using System.Linq;

namespace StartPack
{
    public static class Sections
    {
        public const string Bypass = "Обход блокировок", Apps = "Программы", Vpn = "VPN";
        public const string NoGroup = "Без раздела";
        public const string ByKind = "kind", Custom = "custom", None = "none";

        public static readonly string[] Default = { Bypass, Apps, Vpn };
        static string[] order = Default;
        static string mode = ByKind;
        static string[] groups = new string[0];

        // Режим и порядок — из настроек: по типу (обход, программы, VPN), свои разделы или без разделов.
        public static void Configure(Config c)
        {
            mode = c.Grouping == Custom || c.Grouping == None ? c.Grouping : ByKind;
            var o = c.SectionOrder;
            order = o == null || o.Count != Default.Length || Default.Any(d => !o.Contains(d)) ? Default : o.ToArray();
            groups = (c.Groups ?? new System.Collections.Generic.List<string>()).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().ToArray();
        }

        public static string Mode { get { return mode; } }

        // Разделы в том порядке, в каком они идут на экране.
        public static string[] Order
        {
            get
            {
                if (mode == None) return new string[0];
                if (mode == Custom) return groups;
                return order;
            }
        }

        // Тип программы — от него зависят подсказки и место новых карточек.
        public static string TypeOf(Item it)
        {
            if (VpnCtl.IsVpn(it)) return Vpn;
            if (it.UpdateKind == "zapret" || it.Special == "byedpi" || (it.Repo ?? "").Equals("Flowseal/tg-ws-proxy", StringComparison.OrdinalIgnoreCase)) return Bypass;
            return Apps;
        }

        // Раздел, в котором карточка показана; null — без разделов.
        public static string Of(Item it)
        {
            if (mode == None) return null;
            if (mode == Custom) return !string.IsNullOrEmpty(it.Group) && groups.Contains(it.Group) ? it.Group : NoGroup;
            return TypeOf(it);
        }

        public static int Rank(Item it)
        {
            if (mode == None) return 0;
            string s = Of(it);
            int i = Array.IndexOf(Order, s);
            return i >= 0 ? i : Order.Length;   // «Без раздела» — в конце
        }

        public static string Glyph(string section)
        {
            if (section == Bypass) return StartPack.Glyph.Shield;
            if (section == Vpn) return StartPack.Glyph.Globe;
            if (section == Apps) return StartPack.Glyph.App;
            return StartPack.Glyph.Folder;   // свой раздел
        }
    }

    // Старт-пак собран из чужих бесплатных проектов — на их карточках звёздочка ведёт на GitHub авторов.
    public static class Credits
    {
        public class Project { public string Url, Who, Tip; }

        public static Project For(Item it)
        {
            switch (Installers.KindOf(it))
            {
                case "zapret":
                    return new Project { Url = "https://github.com/Flowseal/zapret-discord-youtube", Who = "zapret от Flowseal",
                        Tip = "zapret — бесплатный проект Flowseal на GitHub (ядро — bol-van/zapret).\nОткрыть страницу проекта. Звезда ⭐ на GitHub — простой способ сказать авторам спасибо." };
                case "byedpi":
                    return new Project { Url = "https://github.com/hufrea/byedpi", Who = "ByeDPI от hufrea",
                        Tip = "ByeDPI — бесплатный проект hufrea на GitHub.\nОткрыть страницу проекта. Звезда ⭐ на GitHub — простой способ сказать автору спасибо." };
                case "tgws":
                    return new Project { Url = "https://github.com/Flowseal/tg-ws-proxy", Who = "TG WS Proxy от Flowseal",
                        Tip = "TG WS Proxy — бесплатный проект Flowseal на GitHub.\nОткрыть страницу проекта. Звезда ⭐ на GitHub — простой способ сказать автору спасибо." };
            }
            return null;
        }
    }
}
