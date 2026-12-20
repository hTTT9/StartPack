// Известные программы на Linux: где искать, как запустить, как поставить.
// Установка — только официальными путями: Flathub, репозитории дистрибутива, релизы разработчиков на GitHub (с проверкой SHA-256).

namespace StartPack.Linux;

public class Known
{
    public string Kind, Name, About, Process, Page, PageHint;
    public string Flatpak;                 // id на Flathub
    public string[] Binaries = Array.Empty<string>();   // где искать (имя в PATH или полный путь)
    public string AptPackage, DnfPackage;  // пакет в репозиториях дистрибутива
    public string GithubRepo, DebAsset, RpmAsset, BinAsset;   // релизы разработчика на GitHub
}

public static class Catalog
{
    // Defer localized entries until the saved language has been loaded.
    static Catalog() { }
    static string H(params string[] p) => Path.Combine(new[] { Store.Home }.Concat(p).ToArray());

    public static readonly List<Known> All = new()
    {
        new Known
        {
            Kind = "zapret", Name = Language.Text("zapret (Discord и YouTube)", "zapret (Discord and YouTube)"), About = Language.Text("обход блокировок — перенос стратегий Flowseal для Linux", "Flowseal strategies for Linux"),
            Process = "nfqws", Page = "https://github.com/Sergeydigl3/zapret-discord-youtube-linux",
            PageHint = Language.Text("Старт-пак ставит его сам в свою папку. Нужны git, curl и nftables — их он поставит из репозиториев системы.", "StartPack installs zapret in its own folder and gets git, curl and nftables from your system repositories.")
        },
        new Known
        {
            Kind = "tgws", Name = "TG WS Proxy", About = Language.Text("прокси для Telegram", "Telegram proxy"), Process = "tg-ws-proxy,TgWsProxy_linux_amd64,TgWsProxy_linux",
            Binaries = new[] { "tg-ws-proxy", Path.Combine(Store.DataDir, "apps", "tg-ws-proxy"), H("Downloads", "TgWsProxy_linux_amd64"), H("Загрузки", "TgWsProxy_linux_amd64") },
            GithubRepo = "Flowseal/tg-ws-proxy", BinAsset = "TgWsProxy_linux_amd64",
            Page = "https://github.com/Flowseal/tg-ws-proxy/releases/latest", PageHint = Language.Text("Скачайте TgWsProxy_linux_amd64.deb (Ubuntu, Debian) или .rpm (Fedora, РЕД ОС) и установите.", "Install TgWsProxy_linux_amd64.deb (Ubuntu, Debian) or the RPM package (Fedora, RED OS).")
        },
        new Known
        {
            Kind = "spotify", Name = "Spotify", About = Language.Text("музыка", "music"), Process = "spotify", Flatpak = "com.spotify.Client",
            Binaries = new[] { "spotify" },
            Page = "https://www.spotify.com/download/linux/", PageHint = Language.Text("Удобнее всего — через Flathub или Snap, как написано на странице.", "Use Flathub or Snap as described on the website.")
        },
        new Known
        {
            Kind = "telegram", Name = "Telegram", About = Language.Text("мессенджер", "messaging"), Process = "telegram-desktop,Telegram", Flatpak = "org.telegram.desktop",
            Binaries = new[] { "telegram-desktop", "Telegram", H("Telegram", "Telegram"), H("Downloads", "Telegram", "Telegram"), H("Загрузки", "Telegram", "Telegram"), "/opt/telegram/Telegram" },
            AptPackage = "telegram-desktop",
            Page = "https://desktop.telegram.org/", PageHint = Language.Text("Скачайте архив для Linux, распакуйте и запустите Telegram — Старт-пак найдёт его в домашней папке или «Загрузках».", "Extract the Linux archive and run Telegram. StartPack looks in your home and Downloads folders.")
        },
        new Known
        {
            Kind = "discord", Name = "Discord", About = Language.Text("голос и чаты", "voice and chat"), Process = "Discord,discord", Flatpak = "com.discordapp.Discord",
            Binaries = new[] { "discord", "/opt/discord/Discord", "/usr/share/discord/Discord" },
            Page = "https://discord.com/download", PageHint = Language.Text("Скачайте .deb (Ubuntu, Debian) или .tar.gz и установите.", "Install the .deb (Ubuntu, Debian) or .tar.gz package.")
        },
        new Known
        {
            Kind = "warp", Name = "Cloudflare WARP", About = Language.Text("бесплатный VPN от Cloudflare", "free VPN by Cloudflare"), Process = "warp-taskbar",
            Binaries = new[] { "warp-cli" },
            Page = "https://pkg.cloudflareclient.com/", PageHint = Language.Text("Выберите свою систему и выполните команды со страницы — они подключат репозиторий Cloudflare и поставят WARP.", "Select your system and follow the instructions to add the Cloudflare repository and install WARP.")
        },
        new Known
        {
            Kind = "happ", Name = "Happ", About = Language.Text("VPN-клиент", "VPN client"), Process = "Happ",
            Binaries = new[] { "/opt/happ/bin/Happ", "happ" },
            GithubRepo = "Happ-proxy/happ-desktop", DebAsset = "Happ.linux.x64.deb", RpmAsset = "Happ.linux.x64.rpm",
            Page = "https://github.com/Happ-proxy/happ-desktop/releases/latest", PageHint = Language.Text("Скачайте Happ.linux.x64.deb (Ubuntu, Debian) или .rpm (Fedora, РЕД ОС) и установите.", "Install Happ.linux.x64.deb (Ubuntu, Debian) or the RPM package (Fedora, RED OS).")
        },
    };

    public static Known Get(string kind) => All.FirstOrDefault(k => k.Kind == kind);

    // Что запускать: путь к программе или «flatpak:id». null — не установлена.
    public static string Detect(Known k)
    {
        if (k.Kind == "zapret") return Zapret.Installed ? Zapret.Dir : null;
        foreach (string b in k.Binaries)
        {
            string f = Sys.Which(b);
            if (f != null) return f;
        }
        if (k.Flatpak != null && Sys.FlatpakInstalled(k.Flatpak)) return "flatpak:" + k.Flatpak;
        return null;
    }

    public static Item Make(Known k, string command)
    {
        return new Item
        {
            Kind = k.Kind, Name = k.Name, Command = command ?? "", Process = k.Process,
            Delay = k.Kind == "zapret" ? 2 : 1,
            Enabled = command != null && k.Kind is not ("happ" or "warp"),   // VPN — выключены, пока человек не включит сам
        };
    }

    // Все известные программы: найденные — с путём, остальные — заготовки с кнопкой «Установить».
    public static List<Item> StandardSet() => All.Select(k => Make(k, Detect(k))).ToList();

    // Карточка ещё не знает, где программа, — поискать снова (поставили сами, через Старт-пак или из магазина).
    public static bool Refresh(Item it)
    {
        Known k = Get(it.Kind);
        if (k == null) return false;
        string now = Detect(k);
        if (now == null || now == it.Command) return false;
        bool wasEmpty = string.IsNullOrEmpty(it.Command);
        it.Command = now;
        if (wasEmpty && !it.IsVpn) it.Enabled = true;
        return true;
    }

    public static bool Exists(Item it)
    {
        if (it.Kind == "zapret") return Zapret.Installed;
        if (string.IsNullOrEmpty(it.Command)) return false;
        if (it.Command.StartsWith("flatpak:")) return Sys.FlatpakInstalled(it.Command[8..]);
        return File.Exists(it.Command) || Sys.Which(it.Command) != null;
    }
}
