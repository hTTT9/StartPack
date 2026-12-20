namespace StartPack.Linux;

public partial class Config
{
    public string View { get; set; } = "compact";
    public string OfferedTag { get; set; }
    public DateTimeOffset RemindAfter { get; set; }
    public bool OfferDue(string tag, DateTimeOffset now) => tag != OfferedTag || now >= RemindAfter;
    public bool Overlay { get; set; }
    public bool ShowConnection { get; set; } = true;
    public string Grouping { get; set; } = "auto";
    public List<string> Sections { get; set; } = new() { "Обход блокировок", "Программы", "VPN" };
    public List<string> Folded { get; set; } = new();
    public Dictionary<string, string> SectionColors { get; set; } = new();
    public Dictionary<string, string> SectionIcons { get; set; } = new();
    public string Profile { get; set; } = "Все";
    public Dictionary<string, List<string>> Profiles { get; set; } = new();
    public int TextSize { get; set; }
    public int CardSize { get; set; }
    public int Radius { get; set; } = 12;
    public string Background { get; set; }
    public string ActiveColor { get; set; }
    public string IdleColor { get; set; }
    public int OverlayOpacity { get; set; } = 90;
    public PanelOptions Panel { get; set; } = new();
    public string Accent { get; set; } = "auto";

    public void NormalizeLayout()
    {
        if (Theme is not ("light" or "dark" or "system")) Theme = "system";
        if (View is not ("compact" or "list" or "tiles")) View = "compact";
        if (Grouping is not ("none" or "custom" or "auto")) Grouping = "auto";
        Sections = (Sections ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
        foreach (var s in new[] { "Обход блокировок", "Программы", "VPN" })
            if (!Sections.Contains(s)) Sections.Add(s);
        Panel ??= new();
        Panel.Normalize();
        OverlayOpacity=Math.Clamp(OverlayOpacity,20,100);
        Folded ??= new();
        Folded.RemoveAll(x => !Sections.Contains(x));
        Profiles ??= new();
        SectionColors ??= new();
        SectionIcons ??= new();
        if (string.IsNullOrWhiteSpace(Profile)) Profile = "Все";
        TextSize = Math.Clamp(TextSize, 0, 2);
        CardSize = Math.Clamp(CardSize, 0, 2);
        Radius = Math.Clamp(Radius, 0, 20);
    }

    public static string DefaultGroup(Item i) => i.IsVpn ? "VPN" :
        i.Kind is "zapret" or "tgws" ? "Обход блокировок" : "Программы";
    public string Group(Item i) => Grouping == "none" ? "" :
        Grouping == "custom" && Sections.Contains(i.Section) ? i.Section : DefaultGroup(i);
    public IEnumerable<string> Groups() => Grouping switch
    {
        "none" => new[] { "" },
        "custom" => Sections,
        _ => Sections.Where(s => Items.Any(i => DefaultGroup(i) == s))
    };

    // Видимые фильтры и сворачивание не должны менять очередь запуска.
    public List<Item> Queue(string group = null) => Groups().Where(s => group == null || group == s)
        .SelectMany(s => Items.Where(i => i.Enabled && Group(i) == s)).ToList();

    public void MoveItem(Item item, string target, Item before = null)
    {
        if (before == item || !Groups().Contains(target) || !Items.Contains(item)) return;
        if (before != null && (!Items.Contains(before) || Group(before) != target)) return;
        if (Grouping == "custom") item.Section = target;
        else if (Group(item) != target) return;
        Items.Remove(item);
        if (before == null) Items.Add(item);
        else Items.Insert(Items.IndexOf(before), item);
        Folded.Remove(target);
    }

    public void SaveProfile() => Profiles[Profile] = Items.Where(i => i.Enabled).Select(i => i.Id).ToList();
    public void ChooseProfile(string name)
    {
        SaveProfile();
        if (Profiles.TryGetValue(name, out var ids) && ids != null)
            foreach (var i in Items) i.Enabled = ids.Contains(i.Id);
        Profile = name;
        SaveProfile();
    }
}
