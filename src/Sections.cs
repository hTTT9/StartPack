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
    }
}
