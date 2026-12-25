namespace STS2RitsuLib
{
    public static partial class RitsuLibFramework
    {
        internal static FrameworkRuntimeSnapshot CaptureRuntimeSnapshot()
        {
            lock (SyncRoot)
            {
                var patchers = Enum.GetValues<FrameworkPatcherArea>()
                    .Select(area =>
                    {
                        if (!FrameworkPatchersByArea.TryGetValue(area, out var patcher))
                            return new(area.ToString(), false, false, 0, 0, 0);

                        return new FrameworkPatcherSnapshot(
                            area.ToString(),
                            true,
                            patcher.IsApplied,
                            patcher.RegisteredPatchCount,
                            patcher.RegisteredDynamicPatchCount,
                            patcher.AppliedPatchCount);
                    })
                    .ToArray();

                return new(
                    IsInitialized,
                    IsActive,
                    _profileServicesInitialized,
                    HasRegisteredModSettings,
                    _lifecycleObservers.Length,
                    RegisteredScriptAssemblies.Count,
                    patchers);
            }
        }
    }

    internal readonly record struct FrameworkRuntimeSnapshot(
        bool IsInitialized,
        bool IsActive,
        bool ProfileServicesInitialized,
        bool HasRegisteredModSettings,
        int LifecycleObserverCount,
        int RegisteredScriptAssemblyCount,
        FrameworkPatcherSnapshot[] PatcherAreas);

    internal readonly record struct FrameworkPatcherSnapshot(
        string AreaName,
        bool IsRegistered,
        bool IsApplied,
        int RegisteredPatchCount,
        int RegisteredDynamicPatchCount,
        int AppliedPatchCount);
}
