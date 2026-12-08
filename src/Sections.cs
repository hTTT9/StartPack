// Разделы списка: «Обход блокировок» (zapret, ByeDPI, TG WS Proxy) → «Программы» → «VPN».
// Порядок разделов — это и порядок «Запустить всё»: сначала обход, потом программы, VPN — в конце (их обычно включают вручную).

using System;

namespace StartPack
{
    public static class Sections
    {
        public const string Bypass = "Обход блокировок", Apps = "Программы", Vpn = "VPN";

        public static int Rank(Item it)
        {
            if (VpnCtl.IsVpn(it)) return 2;
            if (it.UpdateKind == "zapret" || it.Special == "byedpi" || (it.Repo ?? "").Equals("Flowseal/tg-ws-proxy", StringComparison.OrdinalIgnoreCase)) return 0;
            return 1;
        }

        public static string Of(Item it)
        {
            switch (Rank(it)) { case 0: return Bypass; case 2: return Vpn; default: return Apps; }
        }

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
