namespace DezignBaillies.Contracts.ModuleFeatures.Shared;

public interface ISettingsPage : IModulePage
{
    /// <summary>Returns the settings view. The host checks its native type before displaying it.</summary>
    object GetSettingsPage();
}
