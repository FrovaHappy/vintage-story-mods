using Vintagestory.API.Common;

namespace SeraphQoL.Policy;

/// <summary>
/// Captures baselines once and applies shared policy modules only in the owning process.
/// </summary>
public sealed class PolicyApplyPipeline
{
    private readonly IReadOnlyList<IPolicyModule> _modules;
    private bool _baselineCaptured;

    public PolicyApplyPipeline(IEnumerable<IPolicyModule> modules)
    {
        _modules = modules.ToArray();
    }

    public bool BaselineCaptured => _baselineCaptured;

    public void CaptureBaseline(ICoreAPI api)
    {
        if (_baselineCaptured) return;

        foreach (IPolicyModule module in _modules)
        {
            module.CaptureBaseline(api);
        }

        _baselineCaptured = true;
    }

    public bool Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership)
    {
        if (!PolicyOwnershipResolver.ShouldApplyAssetPolicy(ownership))
        {
            return false;
        }

        CaptureBaseline(api);
        foreach (IPolicyModule module in _modules)
        {
            module.Apply(api, policy, ownership);
        }

        return true;
    }
}
