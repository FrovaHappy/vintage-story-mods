using Modules.Utils.Localization;

namespace Comerciantes;

/// <summary>
/// Helpers centralizados de localizacion (i18n) bajo el dominio tradersoverhaul.
/// </summary>
public static class ComerciantesLang
{
    public const string Domain = "tradersoverhaul";

    public static string Get(string key, params object[] args) =>
        ModLang.Get(Domain, key, args);

    public static string GetArchetypeName(string? archetype)
    {
        if (string.IsNullOrWhiteSpace(archetype))
        {
            return Get("trader-default-name");
        }

        string key = $"archetype-{archetype.Trim().ToLowerInvariant()}";
        return ModLang.GetOrFallback(Domain, key, archetype);
    }

    public static string GetEconomyModeName(string? modeCodeOrLabel)
    {
        if (string.IsNullOrWhiteSpace(modeCodeOrLabel))
        {
            return Get("mode-balanced");
        }

        string key = $"mode-{modeCodeOrLabel.Trim().ToLowerInvariant()}";
        return ModLang.GetOrFallback(Domain, key, modeCodeOrLabel);
    }
}
