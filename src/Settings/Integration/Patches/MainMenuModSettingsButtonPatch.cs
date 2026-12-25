using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using STS2RitsuLib.Compat;
using STS2RitsuLib.Data;
using STS2RitsuLib.Diagnostics;
using STS2RitsuLib.Diagnostics.Ui;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Ui.Toast;

namespace STS2RitsuLib.Settings.Patches
{
    internal enum MainMenuIndicatorVisualState
    {
        Healthy = 0,
        Warning = 1,
        Failed = 2,
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Adds the RitsuLib mod settings shortcut below the game's patch notes button on the main menu.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在游戏主菜单的更新日志按钮下方添加 RitsuLib 模组设置快捷入口。
    ///     </para>
    /// </summary>
    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal class MainMenuModSettingsButtonPatch : IPatchMethod
    {
        private const string FailureIndicatorHarmonyId = $"{Const.ModId}.main-menu-load-failure-indicator";
        private const string LoadFailedLabelKey = "ritsulib.mainMenu.loadFailed";
        private const string FallbackLoadFailedText = "Load Failed";
        private const string GroupNodeName = "RitsuLibMainMenuModSettings";
        private const string ButtonNodeName = "RitsuLibMainMenuModSettingsButton";
        private const string FallbackButtonNodeName = "RitsuLibMainMenuModSettingsFallbackButton";
        private const string VersionLabelNodeName = "RitsuLibMainMenuModSettingsVersion";
        private const string VisibilitySyncNodeName = "RitsuLibMainMenuModSettingsVisibilitySync";

        internal const float ButtonSize = 64f;
        internal const float GearBadgeSize = 24f;
        internal const float GearBadgeInset = -1f;
        private const float GapBelowPatchNotes = 8f;
        private const float VersionLabelTop = 2f;
        private const float VersionLabelHeight = 45f;
        private const float VersionLabelLeft = -218f;
        private const float FailureVersionLabelTop = 0f;
        private const float FailureVersionLabelHeight = 68f;
        private const float FailureVersionLabelLeft = -280f;
        private const float VersionLabelRight = -6f;
        private static readonly Lock FailureIndicatorSync = new();
        private static bool _failureIndicatorMode;
        private static bool _failureReadyPatched;
        private static bool _failureSubmenuPatched;
        public static string PatchId => "ritsulib_main_menu_mod_settings_button";

        public static string Description =>
            "Add the RitsuLib mod settings shortcut under the main menu patch notes button";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return
            [
                new(typeof(NMainMenu), nameof(NMainMenu._Ready)),
                new(typeof(NMainMenu), "OnSubmenuStackChanged"),
            ];
        }

        public static void Postfix(NMainMenu __instance)
        {
            if (_failureIndicatorMode || RitsuLibFramework.IsExecutionHalted)
            {
                try
                {
                    RitsuToastService.EnsureAttachedToReadyHost(NGame.Instance);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Failed to attach toast host in failure mode: {ex.Message}");
                }

                try
                {
                    RuntimeDiagnosticAlertCoordinator.EnsureAttachedToReadyHost(NGame.Instance);
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Failed to attach diagnostic alert pump in failure mode: {ex.Message}");
                }
            }

            try
            {
                var group = EnsureEntry(__instance);
                SyncState(__instance, group);
            }
            catch (Exception ex)
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Failed to add main menu mod settings shortcut: {ex.Message}");
            }
        }

        internal static void TryInstallFailureIndicator()
        {
            lock (FailureIndicatorSync)
            {
                _failureIndicatorMode = true;
                if (_failureReadyPatched && _failureSubmenuPatched)
                    return;

                try
                {
                    var postfix = new HarmonyMethod(typeof(MainMenuModSettingsButtonPatch), nameof(Postfix))
                    {
                        priority = Priority.Last,
                    };

                    HarmonyInliningProtectionService.RegisterInternalOwner(FailureIndicatorHarmonyId);
                    var harmony = new Harmony(FailureIndicatorHarmonyId);
                    if (!_failureReadyPatched)
                    {
                        var readyMethod = AccessTools.Method(typeof(NMainMenu), nameof(NMainMenu._Ready));
                        if (readyMethod == null)
                        {
                            RitsuLibFramework.Logger.Warn(
                                "[Settings] Could not locate NMainMenu._Ready for load-failure indicator.");
                        }
                        else
                        {
                            harmony.Patch(readyMethod, postfix: postfix);
                            _failureReadyPatched = true;
                        }
                    }

                    if (!_failureSubmenuPatched)
                    {
                        var submenuChangedMethod = AccessTools.Method(typeof(NMainMenu), "OnSubmenuStackChanged");
                        if (submenuChangedMethod != null)
                        {
                            harmony.Patch(submenuChangedMethod, postfix: postfix);
                            _failureSubmenuPatched = true;
                        }
                    }

                    if (_failureReadyPatched || _failureSubmenuPatched)
                        RitsuLibFramework.Logger.Info(
                            $"[Settings] Installed minimal main-menu load-failure indicator patch (ready={_failureReadyPatched}, submenu={_failureSubmenuPatched}).");
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Could not install main-menu load-failure indicator: {ex.Message}");
                }
            }
        }

        internal static MainMenuIndicatorVisualState ResolveVisualState()
        {
            return ResolveVisualState(out _);
        }

        internal static MainMenuIndicatorVisualState ResolveVisualState(out RitsuDiagnosticSnapshot snapshot)
        {
            snapshot = RitsuDiagnosticStore.GetSnapshot();
            if (_failureIndicatorMode || RitsuLibFramework.IsExecutionHalted || snapshot.IsFrameworkHalted)
                return MainMenuIndicatorVisualState.Failed;

            return snapshot.FrameworkErrorCount > 0 || snapshot.FrameworkWarningCount > 0
                ? MainMenuIndicatorVisualState.Warning
                : MainMenuIndicatorVisualState.Healthy;
        }

        internal static void RefreshGroupState(
            NMainMenu mainMenu,
            Control group,
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            if (!GodotObject.IsInstanceValid(mainMenu) || !GodotObject.IsInstanceValid(group))
                return;

            if (mainMenu.GetNodeOrNull<Control>("%PatchNotesButton") is { } patchNotesButton &&
                GodotObject.IsInstanceValid(patchNotesButton))
                SyncPlacement(group, patchNotesButton, state);

            if (group.GetNodeOrNull<RitsuLibMainMenuModSettingsButton>(ButtonNodeName) is { } styledButton &&
                GodotObject.IsInstanceValid(styledButton))
                styledButton.ApplyVisualState(state, snapshot);

            if (group.GetNodeOrNull<Button>(FallbackButtonNodeName) is { } fallbackButton &&
                GodotObject.IsInstanceValid(fallbackButton))
                ApplyFallbackButtonState(fallbackButton, state, snapshot);

            RefreshVersionLabel(group, state, snapshot);
        }

        private static Control? EnsureEntry(NMainMenu mainMenu)
        {
            if (!GodotObject.IsInstanceValid(mainMenu))
                return null;

            var patchNotesButton = mainMenu.GetNodeOrNull<Control>("%PatchNotesButton");
            if (patchNotesButton == null || !GodotObject.IsInstanceValid(patchNotesButton))
                return null;

            var state = ResolveVisualState(out var snapshot);

            if (mainMenu.GetNodeOrNull<Control>(GroupNodeName) is { } existing)
            {
                RefreshGroupState(mainMenu, existing, state, snapshot);
                ApplyReleaseInfoTypography(existing, mainMenu);
                EnsureVisibilitySynchronizer(existing, mainMenu);
                return existing;
            }

            var group = new Control
            {
                Name = GroupNodeName,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                CustomMinimumSize = new(ButtonSize, ButtonSize),
            };

            Control createdButton;
            try
            {
                RitsuLibEmbeddedPngResourceLoader.EnsureRegistered();
                var styledButton = RitsuLibMainMenuModSettingsButton.Create(
                    state,
                    snapshot,
                    OpenDiagnosticsPanelFromMainMenu);
                styledButton.Name = ButtonNodeName;
                styledButton.Connect(
                    NClickableControl.SignalName.Released,
                    Callable.From<NClickableControl>(_ =>
                    {
                        styledButton.HideHoverTip();
                        if (ResolveVisualState() == MainMenuIndicatorVisualState.Failed)
                            OpenDiagnosticsPanelFromMainMenu();
                        else
                            OpenModSettings(mainMenu);
                    }));
                createdButton = styledButton;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Styled main-menu indicator failed to initialize; using plain native Button fallback: {ex.Message}");
                createdButton = CreateFallbackButton(mainMenu, state, snapshot);
            }

            group.AddChild(createdButton);
            group.AddChild(CreateVersionLabel(state, snapshot));
            RitsuGodotTreeCompat.AddChildSafely(mainMenu, group);
            SyncPlacement(group, patchNotesButton, state);
            ApplyReleaseInfoTypography(group, mainMenu);
            EnsureVisibilitySynchronizer(group, mainMenu);
            return group;
        }

        private static Button CreateFallbackButton(
            NMainMenu mainMenu,
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            var button = new Button
            {
                Name = FallbackButtonNodeName,
                CustomMinimumSize = new(ButtonSize, ButtonSize),
                OffsetLeft = 0f,
                OffsetTop = 0f,
                OffsetRight = ButtonSize,
                OffsetBottom = ButtonSize,
            };
            button.Pressed += () =>
            {
                if (ResolveVisualState() == MainMenuIndicatorVisualState.Failed)
                    OpenDiagnosticsPanelFromMainMenu();
                else
                    OpenModSettings(mainMenu);
            };
            button.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                {
                    button.AcceptEvent();
                    OpenDiagnosticsPanelFromMainMenu();
                }
            };
            ApplyFallbackButtonState(button, state, snapshot);
            return button;
        }

        private static void ApplyFallbackButtonState(
            Button button,
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            button.Text = state switch
            {
                MainMenuIndicatorVisualState.Failed => "Ritsu\n!",
                MainMenuIndicatorVisualState.Warning => $"Ritsu\n({snapshot.ErrorCount + snapshot.WarningCount})",
                _ => "Ritsu",
            };
            button.Modulate = state switch
            {
                MainMenuIndicatorVisualState.Failed => new(1f, 0.56f, 0.52f),
                MainMenuIndicatorVisualState.Warning => new(1f, 0.84f, 0.45f),
                _ => Colors.White,
            };
            button.TooltipText = BuildHoverTipDescription(state, snapshot);
        }

        private static void EnsureVisibilitySynchronizer(Control group, NMainMenu mainMenu)
        {
            if (group.GetNodeOrNull<RitsuLibMainMenuModSettingsVisibilitySync>(VisibilitySyncNodeName) is { } existing)
            {
                existing.Configure(mainMenu, group);
                return;
            }

            var sync = new RitsuLibMainMenuModSettingsVisibilitySync
            {
                Name = VisibilitySyncNodeName,
            };
            sync.Configure(mainMenu, group);
            group.AddChild(sync);
        }

        private static void SyncPlacement(Control group, Control patchNotesButton, MainMenuIndicatorVisualState state)
        {
            group.AnchorLeft = patchNotesButton.AnchorLeft;
            group.AnchorTop = patchNotesButton.AnchorTop;
            group.AnchorRight = patchNotesButton.AnchorRight;
            group.AnchorBottom = patchNotesButton.AnchorBottom;
            group.GrowHorizontal = patchNotesButton.GrowHorizontal;
            group.GrowVertical = patchNotesButton.GrowVertical;
            group.OffsetLeft = patchNotesButton.OffsetLeft;
            group.OffsetRight = patchNotesButton.OffsetRight;
            group.OffsetTop = patchNotesButton.OffsetBottom + GapBelowPatchNotes;
            group.OffsetBottom = group.OffsetTop + ButtonSize;

            if (group.GetNodeOrNull<Control>(ButtonNodeName) is { } button)
            {
                button.OffsetLeft = 0f;
                button.OffsetTop = 0f;
                button.OffsetRight = ButtonSize;
                button.OffsetBottom = ButtonSize;
            }

            if (group.GetNodeOrNull<Control>(FallbackButtonNodeName) is { } fallbackButton)
            {
                fallbackButton.OffsetLeft = 0f;
                fallbackButton.OffsetTop = 0f;
                fallbackButton.OffsetRight = ButtonSize;
                fallbackButton.OffsetBottom = ButtonSize;
            }

            if (group.GetNodeOrNull<Label>(VersionLabelNodeName) is not { } label) return;
            var hasExtraLine = state != MainMenuIndicatorVisualState.Healthy;
            var labelTop = hasExtraLine ? FailureVersionLabelTop : VersionLabelTop;
            var labelHeight = hasExtraLine ? FailureVersionLabelHeight : VersionLabelHeight;
            label.OffsetLeft = hasExtraLine ? FailureVersionLabelLeft : VersionLabelLeft;
            label.OffsetTop = labelTop;
            label.OffsetRight = VersionLabelRight;
            label.OffsetBottom = labelTop + labelHeight;
        }

        private static Label CreateVersionLabel(MainMenuIndicatorVisualState state, RitsuDiagnosticSnapshot snapshot)
        {
            var label = new Label
            {
                Name = VersionLabelNodeName,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                AutowrapMode = TextServer.AutowrapMode.Off,
            };
            label.AddThemeColorOverride("font_shadow_color", new(0f, 0f, 0f, 0.72f));
            label.AddThemeConstantOverride("shadow_offset_x", 2);
            label.AddThemeConstantOverride("shadow_offset_y", 2);
            if (TryGetFallbackBodyFont() is { } bodyFont)
                label.AddThemeFontOverride("font", bodyFont);
            label.AddThemeFontSizeOverride("font_size", 16);
            RefreshVersionLabel(label, state, snapshot);
            return label;
        }

        private static Font? TryGetFallbackBodyFont()
        {
            try
            {
                return RitsuShellTheme.Current.Font.Body;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return null;
            }
        }

        private static void ApplyReleaseInfoTypography(Control group, NMainMenu mainMenu)
        {
            if (group.GetNodeOrNull<Label>(VersionLabelNodeName) is not { } label ||
                mainMenu.GetNodeOrNull<Label>("%ReleaseInfo") is not { } releaseInfo)
                return;

            label.AddThemeFontOverride("font", releaseInfo.GetThemeFont("font"));
            label.AddThemeFontSizeOverride("font_size", releaseInfo.GetThemeFontSize("font_size"));
        }

        private static void RefreshVersionLabel(
            Control group,
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            if (group.GetNodeOrNull<Label>(VersionLabelNodeName) is { } label)
                RefreshVersionLabel(label, state, snapshot);
        }

        private static void RefreshVersionLabel(
            Label label,
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            var baseText = $"v{Const.Version}\n{RitsuLibFramework.GetCompatBaselineDisplay()}";
            var color = state switch
            {
                MainMenuIndicatorVisualState.Failed => new Color(1f, 0.56f, 0.52f),
                MainMenuIndicatorVisualState.Warning => new Color(1f, 0.82f, 0.44f),
                _ => new Color(0.91f, 0.86359f, 0.7462f),
            };
            label.AddThemeColorOverride("font_color", color);
            label.Text = state switch
            {
                MainMenuIndicatorVisualState.Failed => $"{baseText}\n{ResolveLoadFailedText()}",
                MainMenuIndicatorVisualState.Warning =>
                    $"{baseText}\n{ResolveIssuesBadgeText(snapshot.FrameworkErrorCount + snapshot.FrameworkWarningCount)}",
                _ => baseText,
            };
        }

        private static string ResolveLoadFailedText()
        {
            try
            {
                return ModSettingsLocalization.Get(LoadFailedLabelKey, FallbackLoadFailedText);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return FallbackLoadFailedText;
            }
        }

        private static string ResolveIssuesBadgeText(int count)
        {
            return SafeFormat("ritsulib.mainMenu.issuesBadge", "{0} issue(s)", count);
        }

        internal static string BuildHoverTipTitle()
        {
            return SafeFormat("ritsulib.mainMenu.hoverTip.title", "RitsuLib v{0}", Const.Version);
        }

        internal static string BuildHoverTipDescription(
            MainMenuIndicatorVisualState state,
            RitsuDiagnosticSnapshot snapshot)
        {
            var compat = RitsuLibFramework.GetCompatBaselineDisplay();
            return state switch
            {
                MainMenuIndicatorVisualState.Failed => SafeFormat(
                    "ritsulib.mainMenu.hoverTip.failed",
                    "Status: Initialization Failed\nBaseline: {0}\n{1}\nClick to open Diagnostics",
                    compat,
                    string.IsNullOrWhiteSpace(snapshot.FrameworkFailureSummary)
                        ? ResolveLoadFailedText()
                        : snapshot.FrameworkFailureSummary),
                MainMenuIndicatorVisualState.Warning => SafeFormat(
                    "ritsulib.mainMenu.hoverTip.warning",
                    "Status: {0} error(s), {1} warning(s)\nBaseline: {2}\nLeft-click: Mod Settings\nRight-click: Diagnostics",
                    snapshot.FrameworkErrorCount,
                    snapshot.FrameworkWarningCount,
                    compat),
                _ => SafeFormat(
                    "ritsulib.mainMenu.hoverTip.healthy",
                    "Status: Healthy\nBaseline: {0}\nLeft-click: Mod Settings\nRight-click: Diagnostics",
                    compat),
            };
        }

        private static string SafeFormat(string key, string fallback, params object?[] args)
        {
            string template;
            try
            {
                template = ModSettingsLocalization.Get(key, fallback);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
                template = fallback;
            }

            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return string.Format(fallback, args);
            }
        }

        internal static void SyncState(NMainMenu mainMenu, Control? group)
        {
            if (group == null || !GodotObject.IsInstanceValid(group))
                return;

            var isFailure = _failureIndicatorMode || RitsuLibFramework.IsExecutionHalted;
            var shouldShow = (isFailure || RitsuLibSettingsStore.IsMainMenuModSettingsButtonEnabled()) &&
                             IsMainMenuShortcutSurfaceVisible(mainMenu);
            group.Visible = shouldShow;
            if (group.GetNodeOrNull<RitsuLibMainMenuModSettingsButton>(ButtonNodeName) is { } button)
            {
                button.SetEnabled(shouldShow);
                if (!shouldShow)
                    button.HideHoverTip();
            }
        }

        private static bool IsMainMenuShortcutSurfaceVisible(NMainMenu mainMenu)
        {
            if (!GodotObject.IsInstanceValid(mainMenu) ||
                mainMenu.SubmenuStack.SubmenusOpen)
                return false;

            if (mainMenu.GetNodeOrNull<Control>("%PatchNotesButton") is not { } patchNotesButton ||
                !GodotObject.IsInstanceValid(patchNotesButton) ||
                !patchNotesButton.Visible)
                return false;

            // The explicit alternatives document the three valid hidden-screen states.
            // ReSharper disable once MergeIntoPattern
            return mainMenu.PatchNotesScreen is not { } patchNotesScreen ||
                   !GodotObject.IsInstanceValid(patchNotesScreen) ||
                   (!patchNotesScreen.IsOpen && !patchNotesScreen.Visible);
        }

        private static void OpenModSettings(NMainMenu mainMenu)
        {
            if (!GodotObject.IsInstanceValid(mainMenu))
                return;

            RitsuLibModSettingsBootstrap.EnsureFrameworkPagesRegistered();
            var result = ModSettingsNavigator.RequestOpenByIds(Const.ModId, null, null, null);
            if (!result.Success)
                RitsuLibFramework.Logger.Warn($"[Settings] Main-menu shortcut failed: {result.Message}");
        }

        private static void OpenDiagnosticsPanelFromMainMenu()
        {
            RuntimeDiagnosticAlertCoordinator.TryOpenDiagnosticsPanel();
        }
    }

    internal sealed partial class RitsuLibMainMenuModSettingsVisibilitySync : Node
    {
        private Control? _group;
        private long _lastRegistryRevision = -1;
        private MainMenuIndicatorVisualState _lastVisualState = (MainMenuIndicatorVisualState)(-1);
        private NMainMenu? _mainMenu;

        public void Configure(NMainMenu mainMenu, Control group)
        {
            _mainMenu = mainMenu;
            _group = group;
        }

        public override void _Process(double delta)
        {
            if (_mainMenu == null ||
                _group == null ||
                !IsInstanceValid(_mainMenu) ||
                !IsInstanceValid(_group))
            {
                QueueFree();
                return;
            }

            RuntimeDiagnosticAlertCoordinator.PumpFrame();

            var revision = RitsuDiagnosticStore.RegistryRevision;
            var currentState = MainMenuModSettingsButtonPatch.ResolveVisualState(out var snapshot);
            if (revision != _lastRegistryRevision || currentState != _lastVisualState)
            {
                _lastRegistryRevision = revision;
                _lastVisualState = currentState;
                MainMenuModSettingsButtonPatch.RefreshGroupState(_mainMenu, _group, currentState, snapshot);
            }

            MainMenuModSettingsButtonPatch.SyncState(_mainMenu, _group);
        }
    }

    internal sealed partial class RitsuLibMainMenuModSettingsButton : NButton
    {
        private const string HsvShaderPath = "res://shaders/hsv.gdshader";
        private const string GearTexturePath = "res://images/atlases/ui_atlas.sprites/top_bar/top_bar_settings.tres";
        private const string FailureCrossSvgAssetPath = "images/load_failure_cross.svg";
        private const string WarningExclamationSvgAssetPath = "images/warning_exclamation.svg";
        private const string HoverTipId = "ritsulib:main_menu_status";
        private static readonly StringName ShaderParamV = new("v");
        private Control? _gear;
        private ShaderMaterial? _gearHsv;

        private ShaderMaterial? _hsv;
        private TextureRect? _icon;
        private bool _isFocusedOrHovered;
        private Action? _openDiagnosticsAction;
        private RitsuDiagnosticSnapshot? _snapshot;
        private MainMenuIndicatorVisualState _visualState;

        public static RitsuLibMainMenuModSettingsButton Create(
            MainMenuIndicatorVisualState visualState,
            RitsuDiagnosticSnapshot snapshot,
            Action openDiagnosticsAction)
        {
            var button = new RitsuLibMainMenuModSettingsButton
            {
                CustomMinimumSize = new(MainMenuModSettingsButtonPatch.ButtonSize,
                    MainMenuModSettingsButtonPatch.ButtonSize),
                FocusMode = FocusModeEnum.All,
                MouseFilter = MouseFilterEnum.Stop,
                PivotOffset = new(MainMenuModSettingsButtonPatch.ButtonSize / 2f,
                    MainMenuModSettingsButtonPatch.ButtonSize / 2f),
                _visualState = visualState,
                _snapshot = snapshot,
                _openDiagnosticsAction = openDiagnosticsAction,
            };

            var material = CreateHsvMaterial();
            var iconAssetPath = visualState == MainMenuIndicatorVisualState.Failed
                ? RitsuLibEmbeddedPngAssets.ModImageLoadFailed.ResourcePath
                : RitsuLibEmbeddedPngAssets.ModImage.ResourcePath;
            var icon = new TextureRect
            {
                Name = "Icon",
                Material = material,
                AnchorRight = 1f,
                AnchorBottom = 1f,
                GrowHorizontal = GrowDirection.Both,
                GrowVertical = GrowDirection.Both,
                PivotOffset = button.PivotOffset,
                MouseFilter = MouseFilterEnum.Ignore,
                Texture = ResourceLoader.Load<Texture2D>(iconAssetPath),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            };
            button.AddChild(icon);
            button._icon = icon;
            button._hsv = material;
            button.RebuildBadge(visualState);
            return button;
        }

        public override void _Ready()
        {
            ConnectSignals();
            _icon = GetNodeOrNull<TextureRect>("Icon");
            _hsv = _icon?.Material as ShaderMaterial;
            _gear = GetNodeOrNull<Control>("GearBadge");
            _gearHsv = _gear?.Material as ShaderMaterial;
        }

        public override void _ExitTree()
        {
            HideHoverTip();
            base._ExitTree();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            {
                AcceptEvent();
                HideHoverTip();
                _openDiagnosticsAction?.Invoke();
                return;
            }

            base._GuiInput(@event);
        }

        internal void ApplyVisualState(MainMenuIndicatorVisualState state, RitsuDiagnosticSnapshot snapshot)
        {
            var stateChanged = _visualState != state;
            _visualState = state;
            _snapshot = snapshot;

            if (stateChanged)
            {
                if (_icon != null && IsInstanceValid(_icon))
                    try
                    {
                        var iconAssetPath = state == MainMenuIndicatorVisualState.Failed
                            ? RitsuLibEmbeddedPngAssets.ModImageLoadFailed.ResourcePath
                            : RitsuLibEmbeddedPngAssets.ModImage.ResourcePath;
                        _icon.Texture = ResourceLoader.Load<Texture2D>(iconAssetPath);
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        RitsuLibFramework.Logger.Warn(
                            $"[Settings] Failed to update main-menu indicator icon texture: {ex.Message}");
                    }

                RebuildBadge(state);
            }

            if (_isFocusedOrHovered)
                ShowHoverTip();
        }

        internal void HideHoverTip()
        {
            try
            {
                NHoverTipSet.Remove(this);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
        }

        protected override void OnFocus()
        {
            base.OnFocus();
            _isFocusedOrHovered = true;
            _hsv?.SetShaderParameter(ShaderParamV, 1.2f);
            _gearHsv?.SetShaderParameter(ShaderParamV, 1.2f);
            if (_icon != null)
                _icon.RotationDegrees = 5f;
            if (_gear != null)
                _gear.RotationDegrees = 5f;
            ShowHoverTip();
        }

        protected override void OnUnfocus()
        {
            base.OnUnfocus();
            _isFocusedOrHovered = false;
            _hsv?.SetShaderParameter(ShaderParamV, 1f);
            _gearHsv?.SetShaderParameter(ShaderParamV, 1f);
            if (_icon != null)
                _icon.RotationDegrees = 0f;
            if (_gear != null)
                _gear.RotationDegrees = 0f;
            HideHoverTip();
        }

        private void ShowHoverTip()
        {
            try
            {
                NHoverTipSet.Remove(this);
                var snapshot = _snapshot ?? RitsuDiagnosticStore.GetSnapshot();
                var tip = HoverTipCompat.CreatePlainText(
                    MainMenuModSettingsButtonPatch.BuildHoverTipTitle(),
                    MainMenuModSettingsButtonPatch.BuildHoverTipDescription(_visualState, snapshot),
                    HoverTipId);
                NHoverTipSet.CreateAndShow(this, tip, HoverTipAlignment.Left);
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                _ = ex;
            }
        }

        private void RebuildBadge(MainMenuIndicatorVisualState state)
        {
            if (_gear != null && IsInstanceValid(_gear))
            {
                RemoveChild(_gear);
                _gear.QueueFree();
                _gear = null;
                _gearHsv = null;
            }
            else if (GetNodeOrNull<Control>("GearBadge") is { } existingBadge)
            {
                RemoveChild(existingBadge);
                existingBadge.QueueFree();
            }

            var badge = CreateBadgeForState(state);
            AddChild(badge);
            _gear = badge;
            _gearHsv = badge.Material as ShaderMaterial;
        }

        private Control CreateBadgeForState(MainMenuIndicatorVisualState state)
        {
            return state switch
            {
                MainMenuIndicatorVisualState.Failed => CreateFailureCrossBadge(),
                MainMenuIndicatorVisualState.Warning => CreateWarningBadge(),
                _ => CreateGearBadge(),
            };
        }

        private static TextureRect CreateGearBadge()
        {
            const float size = MainMenuModSettingsButtonPatch.GearBadgeSize;
            const float right = MainMenuModSettingsButtonPatch.ButtonSize -
                                MainMenuModSettingsButtonPatch.GearBadgeInset;
            const float bottom = MainMenuModSettingsButtonPatch.ButtonSize -
                                 MainMenuModSettingsButtonPatch.GearBadgeInset;
            return new()
            {
                Name = "GearBadge",
                Material = CreateHsvMaterial(),
                AnchorLeft = 0f,
                AnchorTop = 0f,
                AnchorRight = 0f,
                AnchorBottom = 0f,
                OffsetLeft = right - size,
                OffsetTop = bottom - size,
                OffsetRight = right,
                OffsetBottom = bottom,
                PivotOffset = new(size / 2f, size / 2f),
                MouseFilter = MouseFilterEnum.Ignore,
                Texture = ResourceLoader.Load<Texture2D>(GearTexturePath),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            };
        }

        private Control CreateWarningBadge()
        {
            const float size = MainMenuModSettingsButtonPatch.GearBadgeSize;
            const float right = MainMenuModSettingsButtonPatch.ButtonSize -
                                MainMenuModSettingsButtonPatch.GearBadgeInset;
            const float bottom = MainMenuModSettingsButtonPatch.ButtonSize -
                                 MainMenuModSettingsButtonPatch.GearBadgeInset;
            var texture = LoadSvgBadgeTexture(WarningExclamationSvgAssetPath);
            if (texture != null)
            {
                var iconBadge = new TextureRect
                {
                    Name = "GearBadge",
                    Material = CreateHsvMaterial(),
                    AnchorLeft = 0f,
                    AnchorTop = 0f,
                    AnchorRight = 0f,
                    AnchorBottom = 0f,
                    OffsetLeft = right - size,
                    OffsetTop = bottom - size,
                    OffsetRight = right,
                    OffsetBottom = bottom,
                    PivotOffset = new(size / 2f, size / 2f),
                    MouseFilter = MouseFilterEnum.Stop,
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                };
                AttachBadgeDiagnosticsClick(iconBadge);
                return iconBadge;
            }

            var badge = new PanelContainer
            {
                Name = "GearBadge",
                AnchorLeft = 0f,
                AnchorTop = 0f,
                AnchorRight = 0f,
                AnchorBottom = 0f,
                OffsetLeft = right - size,
                OffsetTop = bottom - size,
                OffsetRight = right,
                OffsetBottom = bottom,
                PivotOffset = new(size / 2f, size / 2f),
                MouseFilter = MouseFilterEnum.Stop,
            };
            badge.AddThemeStyleboxOverride("panel", CreateBadgeCircleStyle(new(0.92f, 0.62f, 0.14f, 0.96f)));

            var symbol = new Label
            {
                Text = "!",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            symbol.AddThemeFontSizeOverride("font_size", 15);
            symbol.AddThemeColorOverride("font_color", new(0.12f, 0.08f, 0.02f));
            badge.AddChild(symbol);
            AttachBadgeDiagnosticsClick(badge);
            return badge;
        }

        private Control CreateFailureCrossBadge()
        {
            const float size = MainMenuModSettingsButtonPatch.GearBadgeSize;
            const float right = MainMenuModSettingsButtonPatch.ButtonSize -
                                MainMenuModSettingsButtonPatch.GearBadgeInset;
            const float bottom = MainMenuModSettingsButtonPatch.ButtonSize -
                                 MainMenuModSettingsButtonPatch.GearBadgeInset;
            var texture = LoadSvgBadgeTexture(FailureCrossSvgAssetPath);
            if (texture != null)
            {
                var iconBadge = new TextureRect
                {
                    Name = "GearBadge",
                    Material = CreateHsvMaterial(),
                    AnchorLeft = 0f,
                    AnchorTop = 0f,
                    AnchorRight = 0f,
                    AnchorBottom = 0f,
                    OffsetLeft = right - size,
                    OffsetTop = bottom - size,
                    OffsetRight = right,
                    OffsetBottom = bottom,
                    PivotOffset = new(size / 2f, size / 2f),
                    MouseFilter = MouseFilterEnum.Stop,
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                };
                AttachBadgeDiagnosticsClick(iconBadge);
                return iconBadge;
            }

            var fallbackBadge = new PanelContainer
            {
                Name = "GearBadge",
                AnchorLeft = 0f,
                AnchorTop = 0f,
                AnchorRight = 0f,
                AnchorBottom = 0f,
                OffsetLeft = right - size,
                OffsetTop = bottom - size,
                OffsetRight = right,
                OffsetBottom = bottom,
                PivotOffset = new(size / 2f, size / 2f),
                MouseFilter = MouseFilterEnum.Stop,
            };
            fallbackBadge.AddThemeStyleboxOverride("panel", CreateBadgeCircleStyle(new(0.86f, 0.22f, 0.2f, 0.96f)));
            var cross = new Label
            {
                Text = "X",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            cross.AddThemeFontSizeOverride("font_size", 14);
            cross.AddThemeColorOverride("font_color", Colors.White);
            fallbackBadge.AddChild(cross);
            AttachBadgeDiagnosticsClick(fallbackBadge);
            return fallbackBadge;
        }

        private void AttachBadgeDiagnosticsClick(Control badge)
        {
            badge.GuiInput += @event =>
            {
                if (@event is not InputEventMouseButton
                    {
                        Pressed: true,
                        ButtonIndex: MouseButton.Left or MouseButton.Right,
                    })
                    return;

                badge.AcceptEvent();
                HideHoverTip();
                _openDiagnosticsAction?.Invoke();
            };
        }

        private static StyleBoxFlat CreateBadgeCircleStyle(Color background)
        {
            return new()
            {
                BgColor = background,
                CornerRadiusTopLeft = 12,
                CornerRadiusTopRight = 12,
                CornerRadiusBottomLeft = 12,
                CornerRadiusBottomRight = 12,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = new(0f, 0f, 0f, 0.55f),
            };
        }

        private static Texture2D? LoadSvgBadgeTexture(string assetPath)
        {
            try
            {
                var svg = RitsuAssetStore.Pack.ReadAllText(assetPath);
                var image = new Image();
                return image.LoadSvgFromString(svg, 2f) == Error.Ok
                    ? ImageTexture.CreateFromImage(image)
                    : null;
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                RitsuLibFramework.Logger.Warn(
                    $"[Settings] Failed to load status badge icon '{assetPath}': {ex.Message}");
                return null;
            }
        }

        private static ShaderMaterial CreateHsvMaterial()
        {
            var material = new ShaderMaterial
            {
                ResourceLocalToScene = true,
                Shader = ResourceLoader.Load<Shader>(HsvShaderPath),
            };
            material.SetShaderParameter("h", 1f);
            material.SetShaderParameter("s", 1f);
            material.SetShaderParameter(ShaderParamV, 1f);
            return material;
        }
    }
}
