using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    public static partial class ModSettingsUiFactory
    {
        /// <summary>
        ///     <para xml:lang="en">
        ///         Shows a full-viewport, input-blocking confirmation dialog with themed chrome, trapping focus while open
        ///         and restoring the previous focus when closed. Does nothing if <paramref name="attachParent" /> has no
        ///         active viewport.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显示一个覆盖整个视口、阻止下层输入的主题确认对话框；打开期间锁定焦点，关闭时恢复此前的焦点。
        ///         如果 <paramref name="attachParent" /> 没有活动视口，则不执行任何操作。
        ///     </para>
        /// </summary>
        /// <param name="attachParent">
        ///     <para xml:lang="en">The node that receives the modal canvas layer.</para>
        ///     <para xml:lang="zh-CN">用于挂载模态画布层的节点。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">The non-empty dialog title.</para>
        ///     <para xml:lang="zh-CN">非空的对话框标题。</para>
        /// </param>
        /// <param name="body">
        ///     <para xml:lang="en">
        ///         The non-<see langword="null" /> dialog body text (BBCode supported); an empty or whitespace string
        ///         hides the body section.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         非 <see langword="null" /> 的对话框正文文本（支持 BBCode）；空字符串或仅含空白字符时会隐藏正文区域。
        ///     </para>
        /// </param>
        /// <param name="cancelText">
        ///     <para xml:lang="en">
        ///         The cancel-button label. Must be non-empty when <paramref name="showCancel" /> is
        ///         <see langword="true" />; ignored when <paramref name="showCancel" /> is <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         取消按钮标签；当 <paramref name="showCancel" /> 为 <see langword="true" /> 时必须为非空文本，为
        ///         <see langword="false" /> 时忽略。
        ///     </para>
        /// </param>
        /// <param name="confirmText">
        ///     <para xml:lang="en">The non-empty confirm-button label.</para>
        ///     <para xml:lang="zh-CN">非空的确认按钮标签。</para>
        /// </param>
        /// <param name="confirmIsDanger">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to style the confirm button with the danger tone; <see langword="false" /> to
        ///         use the accent tone.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时确认按钮使用危险色调；为 <see langword="false" /> 时使用强调色调。
        ///     </para>
        /// </param>
        /// <param name="onConfirm">
        ///     <para xml:lang="en">The callback invoked before the dialog closes when the user confirms.</para>
        ///     <para xml:lang="zh-CN">用户确认后、对话框关闭前调用的回调。</para>
        /// </param>
        /// <param name="showCancel">
        ///     <para xml:lang="en">Whether to display the cancel button.</para>
        ///     <para xml:lang="zh-CN">是否显示取消按钮。</para>
        /// </param>
        /// <param name="onCancel">
        ///     <para xml:lang="en">
        ///         Optional callback invoked after the dialog closes when cancelled via the cancel button or the Escape
        ///         key.
        ///     </para>
        ///     <para xml:lang="zh-CN">通过取消按钮或 Escape 键取消并关闭对话框后调用的可选回调。</para>
        /// </param>
        /// <param name="onDismiss">
        ///     <para xml:lang="en">
        ///         Optional callback invoked after the dialog closes when dismissed by a non-Escape cancel input action
        ///         while <paramref name="escapeTriggersCancel" /> is <see langword="true" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当 <paramref name="escapeTriggersCancel" /> 为 <see langword="true" /> 且通过非 Escape
        ///         的取消输入操作关闭对话框后调用的可选回调。
        ///     </para>
        /// </param>
        /// <param name="escapeTriggersCancel">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to let Escape and cancel input actions close the dialog (Escape activates
        ///         confirm when <paramref name="showCancel" /> is <see langword="false" />); <see langword="false" /> to
        ///         block keyboard and controller dismissal.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时允许 Escape 键与取消输入操作关闭对话框（当 <paramref name="showCancel" /> 为
        ///         <see langword="false" /> 时 Escape 键触发确认）；为 <see langword="false" /> 时阻止键盘与手柄取消关闭。
        ///     </para>
        /// </param>
        /// <param name="cancelIsDanger">
        ///     <para xml:lang="en">
        ///         <see langword="true" /> to style the cancel button with the danger tone; <see langword="false" /> to
        ///         use the normal tone.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         为 <see langword="true" /> 时取消按钮使用危险色调；为 <see langword="false" /> 时使用普通色调。
        ///     </para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="attachParent" />, <paramref name="title" />, <paramref name="body" />,
        ///         <paramref name="confirmText" />, <paramref name="onConfirm" />, or (when <paramref name="showCancel" />
        ///         is <see langword="true" />) <paramref name="cancelText" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="attachParent" />、<paramref name="title" />、<paramref name="body" />、
        ///         <paramref name="confirmText" />、<paramref name="onConfirm" />，或在 <paramref name="showCancel" /> 为
        ///         <see langword="true" /> 时的 <paramref name="cancelText" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="title" />, <paramref name="confirmText" />, or (when <paramref name="showCancel" /> is
        ///         <see langword="true" />) <paramref name="cancelText" /> is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="title" />、<paramref name="confirmText" />，或在 <paramref name="showCancel" /> 为
        ///         <see langword="true" /> 时的 <paramref name="cancelText" /> 为空或仅包含空白字符。
        ///     </para>
        /// </exception>
        public static void ShowStyledConfirm(
            Node attachParent,
            string title,
            string body,
            string cancelText,
            string confirmText,
            bool confirmIsDanger,
            Action onConfirm,
            bool showCancel = true,
            Action? onCancel = null,
            Action? onDismiss = null,
            bool escapeTriggersCancel = true,
            bool cancelIsDanger = false)
        {
            ArgumentNullException.ThrowIfNull(attachParent);
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentNullException.ThrowIfNull(body);
            if (showCancel)
                ArgumentException.ThrowIfNullOrWhiteSpace(cancelText);
            ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
            ArgumentNullException.ThrowIfNull(onConfirm);

            var viewport = attachParent.GetViewport();
            if (viewport == null)
                return;

            var completed = false;
            var (modalEntry, vbox) = ModSettingsModalHost.Open(
                attachParent,
                "RitsuModSettingsStyledModal",
                title,
                body,
                "components.modal.layout.panel",
                new(560f, 0f),
                14,
                escapeTriggersCancel,
                (entry, isEscapeKey) =>
                {
                    if (isEscapeKey && !showCancel)
                        Confirm(entry);
                    else
                        CloseDialog(entry, isEscapeKey, !isEscapeKey);
                });

            var btnRow = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            btnRow.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.modal.layout.buttonRow.separation", 12));
            vbox.AddChild(btnRow);

            var actionButtonMinSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                "components.modal.layout.buttonRow.actionMinSize",
                new(184f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight));

            var confirmBtn = new ModSettingsTextButton(
                confirmText,
                confirmIsDanger ? ModSettingsButtonTone.Danger : ModSettingsButtonTone.Accent,
                () => Confirm(modalEntry))
            {
                CustomMinimumSize = actionButtonMinSize,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            };

            ModSettingsTextButton? cancelBtn = null;
            var focusButtons = new List<Control>(2);
            if (showCancel)
            {
                cancelBtn = new(
                    cancelText,
                    cancelIsDanger ? ModSettingsButtonTone.Danger : ModSettingsButtonTone.Normal,
                    () => CloseDialog(modalEntry, true, false))
                {
                    CustomMinimumSize = actionButtonMinSize,
                    SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                };
                btnRow.AddChild(cancelBtn);
                focusButtons.Add(cancelBtn);
            }

            btnRow.AddChild(confirmBtn);
            focusButtons.Add(confirmBtn);
            ModSettingsModalHost.WireFocusTrap(modalEntry, focusButtons, false);

            ModSettingsModalHost.FocusDeferred(cancelBtn ?? confirmBtn);

            return;

            void Confirm(ModSettingsModalHost.ModalEntry entry)
            {
                if (completed)
                    return;
                completed = true;
                try
                {
                    onConfirm();
                }
                finally
                {
                    ModSettingsModalHost.Close(entry);
                }
            }

            void CloseDialog(ModSettingsModalHost.ModalEntry entry, bool cancelled, bool dismissed)
            {
                if (completed)
                    return;
                completed = true;
                ModSettingsModalHost.Close(entry);
                try
                {
                    if (cancelled)
                        onCancel?.Invoke();
                    else if (dismissed)
                        onDismiss?.Invoke();
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn($"[Settings] Modal close callback failed: {ex.Message}");
                }
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Shows a full-viewport, themed notice dialog with a single dismiss button. Does nothing if
        ///         <paramref name="attachParent" /> has no active viewport.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         显示只有一个关闭按钮的全视口主题提示对话框。如果 <paramref name="attachParent" /> 没有活动视口，则不执行任何操作。
        ///     </para>
        /// </summary>
        /// <param name="attachParent">
        ///     <para xml:lang="en">The node that receives the modal canvas layer.</para>
        ///     <para xml:lang="zh-CN">用于挂载模态画布层的节点。</para>
        /// </param>
        /// <param name="title">
        ///     <para xml:lang="en">The non-empty dialog title.</para>
        ///     <para xml:lang="zh-CN">非空的对话框标题。</para>
        /// </param>
        /// <param name="body">
        ///     <para xml:lang="en">
        ///         The non-<see langword="null" /> dialog body text (BBCode supported); an empty or whitespace string
        ///         hides the body section.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         非 <see langword="null" /> 的对话框正文文本（支持 BBCode）；空字符串或仅含空白字符时会隐藏正文区域。
        ///     </para>
        /// </param>
        /// <param name="dismissText">
        ///     <para xml:lang="en">The non-empty dismiss-button label.</para>
        ///     <para xml:lang="zh-CN">非空的关闭按钮标签。</para>
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     <para xml:lang="en">
        ///         <paramref name="attachParent" />, <paramref name="title" />, <paramref name="body" />, or
        ///         <paramref name="dismissText" /> is <see langword="null" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         <paramref name="attachParent" />、<paramref name="title" />、<paramref name="body" /> 或
        ///         <paramref name="dismissText" /> 为 <see langword="null" />。
        ///     </para>
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     <para xml:lang="en">
        ///         <paramref name="title" /> or <paramref name="dismissText" /> is empty or whitespace.
        ///     </para>
        ///     <para xml:lang="zh-CN"><paramref name="title" /> 或 <paramref name="dismissText" /> 为空或仅包含空白字符。</para>
        /// </exception>
        public static void ShowStyledNotice(
            Node attachParent,
            string title,
            string body,
            string dismissText)
        {
            ShowStyledConfirm(
                attachParent,
                title,
                body,
                dismissText,
                dismissText,
                false,
                static () => { },
                false);
        }
    }
}
