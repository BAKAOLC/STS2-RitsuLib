using Godot;

namespace STS2RitsuLib.Ui.Shell
{
    internal static class RitsuBlockingOverlayRegistry
    {
        private static readonly List<CanvasLayer> ActiveLayers = [];

        internal static long Generation { get; private set; }

        internal static void Register(CanvasLayer layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            PruneInvalid();
            if (!ActiveLayers.Contains(layer))
                ActiveLayers.Add(layer);
            Generation++;
        }

        internal static void Unregister(CanvasLayer layer)
        {
            ArgumentNullException.ThrowIfNull(layer);
            if (ActiveLayers.Remove(layer))
                Generation++;
            PruneInvalid();
        }

        internal static bool HasActiveBlockingOverlay(Viewport? viewport)
        {
            if (ActiveLayers.Count == 0)
                return false;

            var viewportId = viewport != null && GodotObject.IsInstanceValid(viewport)
                ? viewport.GetInstanceId()
                : 0UL;

            for (var i = ActiveLayers.Count - 1; i >= 0; i--)
            {
                var layer = ActiveLayers[i];
                if (!GodotObject.IsInstanceValid(layer))
                {
                    ActiveLayers.RemoveAt(i);
                    continue;
                }

                if (!layer.IsInsideTree() || !layer.Visible)
                    continue;

                if (viewportId == 0UL)
                    return true;

                var layerViewport = layer.GetViewport();
                if (layerViewport != null && layerViewport.GetInstanceId() == viewportId)
                    return true;
            }

            return false;
        }

        internal static bool IsFocusUnderActiveBlockingOverlay(Control? control)
        {
            if (control == null || ActiveLayers.Count == 0 || !GodotObject.IsInstanceValid(control))
                return false;

            for (Node? current = control; current != null; current = current.GetParent())
            {
                if (current is not CanvasLayer layer)
                    continue;

                if (ActiveLayers.Contains(layer) && layer.Visible)
                    return true;
            }

            return false;
        }

        private static void PruneInvalid()
        {
            for (var i = ActiveLayers.Count - 1; i >= 0; i--)
                if (!GodotObject.IsInstanceValid(ActiveLayers[i]))
                {
                    ActiveLayers.RemoveAt(i);
                    Generation++;
                }
        }
    }
}
