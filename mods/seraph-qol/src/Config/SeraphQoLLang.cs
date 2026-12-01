using Modules.Utils.Localization;

namespace SeraphQoL.Config;

/// <summary>
/// Centraliza la resolucion de traducciones bajo el dominio seraphqol con fallback seguro en pruebas.
/// </summary>
public static class SeraphQoLLang
{
    public const string Domain = "seraphqol";

    public static string Get(string key, params object[] args) =>
        ModLang.Get(Domain, key, args);

    public static string GetSortOrderName(SortOrder order)
    {
        string key = $"sort-order-{order.ToString().ToLowerInvariant()}";
        return ModLang.GetOrFallback(Domain, key, order.ToString());
    }
}
