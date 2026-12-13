using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using STS2RitsuLib.Patching.Models;

namespace STS2RitsuLib.Saves.RawProgress.Patches
{
    internal sealed class RawProgressOrdinarySavePatch : IPatchMethod
    {
        public static string PatchId => "raw_progress_exclusive_ordinary_save";
        public static string Description => "Route ordinary progress saves through the shared exclusive window";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ProgressSaveManager), nameof(ProgressSaveManager.SaveProgress), Type.EmptyTypes)];
        }

        public static bool Prefix(ProgressSaveManager __instance)
        {
            if (RitsuLibFramework.IsExecutionHalted)
                return true;

            RawProgressCommitBridge.SaveOrdinaryProgress(__instance);
            return false;
        }
    }

    internal sealed class RawProgressLoadPatch : IPatchMethod
    {
        internal struct LoadPatchState
        {
            internal bool LockAcquired;
            internal RawProgressCommitBridge.LoadCapture? Capture;
        }

        public static string PatchId => "raw_progress_exclusive_load";
        public static string Description => "Capture and attach the raw progress shadow inside the exclusive window";

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(ProgressSaveManager), nameof(ProgressSaveManager.LoadProgress), Type.EmptyTypes)];
        }

        public static void Prefix(ProgressSaveManager __instance, out LoadPatchState __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = default;
                return;
            }

            RawProgressCommitBridge.BeginProgressLoad(__instance, out var lockAcquired, out var capture);
            __state = new()
            {
                LockAcquired = lockAcquired,
                Capture = capture,
            };
        }

        public static void Postfix(
            ProgressSaveManager __instance,
            ReadSaveResult<SerializableProgress> __result,
            LoadPatchState __state)
        {
            if (!__state.LockAcquired || RitsuLibFramework.IsExecutionHalted)
                return;

            RawProgressCommitBridge.CompleteProgressLoad(__instance, __result, __state.Capture);
        }

        public static Exception? Finalizer(Exception? __exception, ref LoadPatchState __state)
        {
            if (!__state.LockAcquired)
                return __exception;

            __state.LockAcquired = false;
            __state.Capture = null;
            RawProgressCommitBridge.EndProgressLoad();
            return __exception;
        }
    }

    internal sealed class RawProgressProfileMutationPatch : IPatchMethod
    {
        public static string PatchId => "raw_progress_exclusive_profile_mutation";
        public static string Description => "Keep profile switches and deletion outside raw progress commits";

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(SaveManager), nameof(SaveManager.InitProfileId), [typeof(int?)]),
                new(typeof(SaveManager), nameof(SaveManager.SwitchProfileId), [typeof(int)]),
                new(typeof(SaveManager), nameof(SaveManager.DeleteProfile), [typeof(int)]),
            ];
        }

        public static void Prefix(out bool __state)
        {
            if (RitsuLibFramework.IsExecutionHalted)
            {
                __state = false;
                return;
            }

            RawProgressCommitBridge.EnterProfileMutation(out __state);
        }

        public static Exception? Finalizer(Exception? __exception, ref bool __state)
        {
            if (!__state)
                return __exception;

            __state = false;
            RawProgressCommitBridge.ExitProfileMutation();
            return __exception;
        }
    }
}
