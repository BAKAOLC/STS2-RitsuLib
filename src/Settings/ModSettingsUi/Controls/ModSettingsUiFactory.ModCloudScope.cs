using Godot;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">Creates the reusable layout, page chrome, and controls used by RitsuLib settings pages.</para>
    ///     <para xml:lang="zh-CN">创建 RitsuLib 设置页面使用的可复用布局、页面框架与控件。</para>
    /// </summary>
    public static partial class ModSettingsUiFactory
    {
        internal static void ShowModCloudSyncScopePicker(
            Node attachParent,
            string title,
            string body,
            string cancelText,
            string globalLabel,
            string profileLabel,
            string allLabel,
            Action<ModCloudSyncScope?> onChosen)
        {
            ArgumentNullException.ThrowIfNull(attachParent);
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentNullException.ThrowIfNull(body);
            ArgumentException.ThrowIfNullOrWhiteSpace(cancelText);
            ArgumentException.ThrowIfNullOrWhiteSpace(globalLabel);
            ArgumentException.ThrowIfNullOrWhiteSpace(profileLabel);
            ArgumentException.ThrowIfNullOrWhiteSpace(allLabel);
            ArgumentNullException.ThrowIfNull(onChosen);

            var viewport = attachParent.GetViewport();
            if (viewport == null)
                return;

            var chosen = false;
            var (modalEntry, vbox) = ModSettingsModalHost.Open(
                attachParent,
                "RitsuModSettingsModCloudScopeModal",
                title,
                body,
                "components.cloudScopeModal.layout.panel",
                new(440f, 0f),
                12,
                true,
                (entry, _) => Finish(entry, null));

            var focusButtons = new List<Control>(4);
            AddScopeButton(globalLabel, ModCloudSyncScope.GlobalOnly);
            AddScopeButton(profileLabel, ModCloudSyncScope.ProfileOnly);
            AddScopeButton(allLabel, ModCloudSyncScope.All);

            var btnRow = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            btnRow.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.cloudScopeModal.layout.buttonRow.separation", 12));
            vbox.AddChild(btnRow);

            var cancelBtn = new ModSettingsTextButton(cancelText, ModSettingsButtonTone.Normal,
                () => Finish(modalEntry, null))
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.cloudScopeModal.layout.buttonRow.cancelMinSize",
                    new(132f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight)),
            };
            btnRow.AddChild(cancelBtn);
            focusButtons.Add(cancelBtn);
            ModSettingsModalHost.WireFocusTrap(modalEntry, focusButtons, true);

            ModSettingsModalHost.FocusDeferred(cancelBtn);
            return;

            void AddScopeButton(string label, ModCloudSyncScope scope)
            {
                var btn = new ModSettingsTextButton(label, ModSettingsButtonTone.Normal,
                    () => Finish(modalEntry, scope))
                {
                    CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                        "components.cloudScopeModal.layout.scopeButton.minSize",
                        new(0f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight)),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                };
                vbox.AddChild(btn);
                focusButtons.Add(btn);
            }

            void Finish(ModSettingsModalHost.ModalEntry entry, ModCloudSyncScope? scope)
            {
                if (chosen)
                    return;
                chosen = true;
                try
                {
                    onChosen(scope);
                }
                finally
                {
                    ModSettingsModalHost.Close(entry);
                }
            }
        }
    }
}
