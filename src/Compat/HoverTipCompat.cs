using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.HoverTips;

namespace STS2RitsuLib.Compat
{
    internal static class HoverTipCompat
    {
        private static readonly FieldInfo TitleField = typeof(HoverTip).GetField(
                                                           "<Title>k__BackingField",
                                                           BindingFlags.Instance | BindingFlags.NonPublic)
                                                       ?? throw new MissingFieldException(typeof(HoverTip).FullName,
                                                           "<Title>k__BackingField");

        private static readonly FieldInfo DescriptionField = typeof(HoverTip).GetField(
                                                                 "<Description>k__BackingField",
                                                                 BindingFlags.Instance | BindingFlags.NonPublic)
                                                             ?? throw new MissingFieldException(
                                                                 typeof(HoverTip).FullName,
                                                                 "<Description>k__BackingField");

        private static readonly FieldInfo IconField = typeof(HoverTip).GetField(
                                                          "<Icon>k__BackingField",
                                                          BindingFlags.Instance | BindingFlags.NonPublic)
                                                      ?? throw new MissingFieldException(typeof(HoverTip).FullName,
                                                          "<Icon>k__BackingField");

#if STS2_AT_LEAST_0_113_0
        private static readonly FieldInfo IdField = typeof(HoverTip).GetField(
                                                        "<Id>k__BackingField",
                                                        BindingFlags.Instance | BindingFlags.NonPublic)
                                                    ?? throw new MissingFieldException(typeof(HoverTip).FullName,
                                                        "<Id>k__BackingField");
#endif

        internal static HoverTip CreatePlainText(
            string? title,
            string description,
            string id,
            Texture2D? icon = null)
        {
            object boxed = default(HoverTip);
            TitleField.SetValue(boxed, title);
            DescriptionField.SetValue(boxed, description);
            IconField.SetValue(boxed, icon);
#if STS2_AT_LEAST_0_113_0
            IdField.SetValue(boxed, id);
            return (HoverTip)boxed;
#else
            var tip = (HoverTip)boxed;
            tip.Id = id;
            return tip;
#endif
        }

        internal static HoverTip WithId(HoverTip tip, string id)
        {
#if STS2_AT_LEAST_0_113_0
            object boxed = tip;
            IdField.SetValue(boxed, id);
            return (HoverTip)boxed;
#else
            tip.Id = id;
            return tip;
#endif
        }
    }
}
