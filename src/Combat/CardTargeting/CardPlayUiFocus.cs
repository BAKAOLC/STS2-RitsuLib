using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace STS2RitsuLib.Combat.CardTargeting
{
    internal static class CardPlayUiFocus
    {
        internal static void AfterCardPlayFinished()
        {
            ActiveScreenContext.Instance.FocusOnDefaultControl();
        }
    }
}
