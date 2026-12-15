using Vintagestory.API.Config;

namespace Modules.Setting;

/// <summary>
/// Resolves translations for a mod domain with safe fallbacks outside the game runtime.
/// </summary>
public static class SettingLocalization
{
    public static bool IsInitialized =>
        !string.IsNullOrEmpty(Lang.CurrentLocale)
        && Lang.AvailableLanguages.ContainsKey(Lang.CurrentLocale);

    public static string Get(string domain, string key, params object[] args)
    {
        string fullKey = $"{domain}:{key}";
        if (!IsInitialized) return key;

        string translated = Lang.Get(fullKey, args);
        return string.Equals(translated, fullKey, StringComparison.Ordinal) ? key : translated;
    }

    public static string GetOrFallback(string domain, string key, string fallback, params object[] args)
    {
        string fullKey = $"{domain}:{key}";
        return IsInitialized && Lang.HasTranslation(fullKey)
            ? Lang.Get(fullKey, args)
            : fallback;
    }

    public static bool HasTranslation(string domain, string key)
    {
        string fullKey = $"{domain}:{key}";
        return IsInitialized && Lang.HasTranslation(fullKey);
    }
}


