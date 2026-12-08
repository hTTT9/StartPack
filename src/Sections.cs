// Разделы списка: «Обход блокировок» (zapret, ByeDPI, TG WS Proxy) → «Программы» → «VPN».
// Порядок разделов — это и порядок «Запустить всё»: сначала обход, потом программы, VPN — в конце (их обычно включают вручную).

using System;
using System.Linq;

namespace StartPack
{
    public static class Sections
    {
        public const string Bypass = "Обход блокировок", Apps = "Программы", Vpn = "VPN";

        public static readonly string[] Default = { Bypass, Apps, Vpn };
        static string[] order = Default;

        // Порядок разделов из настроек (его можно поменять, щёлкнув по заголовку раздела). Неизвестное — по умолчанию.
        public static void SetOrder(System.Collections.Generic.List<string> o)
        {
            if (o == null || o.Count != Default.Length || Default.Any(d => !o.Contains(d))) { order = Default; return; }
            order = o.ToArray();
        }

        public static string[] Order { get { return order; } }

        public static string Of(Item it)
        {
            if (VpnCtl.IsVpn(it)) return Vpn;
            if (it.UpdateKind == "zapret" || it.Special == "byedpi" || (it.Repo ?? "").Equals("Flowseal/tg-ws-proxy", StringComparison.OrdinalIgnoreCase)) return Bypass;
            return Apps;
        }

        public static int Rank(Item it) { return Array.IndexOf(order, Of(it)); }

        public static string Glyph(string section)
        {
            if (section == Bypass) return StartPack.Glyph.Shield;
            if (section == Vpn) return StartPack.Glyph.Globe;
            return StartPack.Glyph.App;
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
