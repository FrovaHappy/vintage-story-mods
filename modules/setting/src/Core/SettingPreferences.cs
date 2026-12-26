namespace Modules.Setting;

internal sealed class SettingPreferences
{
    public bool Basic { get; set; }
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public Dictionary<string, HashSet<string>> Favorites { get; set; } = [];

    internal bool Has(string mod, string id) => Favorites.GetValueOrDefault(mod)?.Contains(id) == true;
    internal void Toggle(string mod, string id)
    {
        var fields = Favorites.GetValueOrDefault(mod) ?? (Favorites[mod] = []);
        if (!fields.Add(id)) fields.Remove(id);
    }
}
