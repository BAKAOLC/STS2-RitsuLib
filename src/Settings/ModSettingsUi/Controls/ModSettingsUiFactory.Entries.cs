using Godot;
using STS2RitsuLib.Ui.Shell.Theme;

namespace STS2RitsuLib.Settings
{
    /// <summary>
    ///     <para xml:lang="en">Creates the reusable layout, page chrome, and controls used by RitsuLib settings pages.</para>
    ///     <para xml:lang="zh-CN">创建 RitsuLib 设置页面使用的可复用布局、页面框架与控件。</para>
    /// </summary>
    public static partial class ModSettingsUiFactory
    {
        private const float PageContentWidth = 0f;

        private const string ContextMenuAttachedMetaKey = "_ritsulib_context_menu_attached";
        internal static float EntryControlWidth => RitsuShellTheme.Current.Metric.Entry.ValueMinWidth;

        internal static void RegisterRefreshWhenAlive(ModSettingsUiContext context, GodotObject? node, Action action,
            ModSettingsUiRefreshSpec spec)
        {
            if (spec.IsStaticDisplay)
                return;

            if (node == null)
            {
                context.RegisterRefresh(action, spec);
                return;
            }

            context.RegisterRefresh(() =>
            {
                if (!GodotObject.IsInstanceValid(node))
                    return;
                action();
            }, spec);
        }

        internal static Control CreatePageContent(ModSettingsUiContext context, ModSettingsPage page)
        {
            var container = CreatePageContentHost(page);
            foreach (var item in CreatePageBuildItems(context, page))
            {
                (item.Parent ?? container).AddChild(item.Control);
                item.AfterAdded?.Invoke(item.Control);
            }

            return MaybeWrapDynamicVisibility(context, container, page.VisibleWhen);
        }

        internal static FastVerticalStack CreatePageContentHost(ModSettingsPage page)
        {
            var container = new FastVerticalStack(
                RitsuShellThemeLayoutResolver.ResolveInt("components.page.layout.sectionSeparation", 8))
            {
                Name = $"Page_{SanitizeName(page.ModId)}_{SanitizeName(page.Id)}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            return container;
        }

        internal static IEnumerable<PageBuildItem> CreatePageBuildItems(ModSettingsUiContext context,
            ModSettingsPage page, ModSettingsReusableEntryNodePool? entryNodePool = null)
        {
            var sectionVisible = new Func<bool>?[page.Sections.Count];
            for (var index = 0; index < page.Sections.Count; index++)
                sectionVisible[index] =
                    ModSettingsVisibility.CreateSectionVisibilityPredicate(page, page.Sections[index]);

            for (var index = 0; index < page.Sections.Count; index++)
            {
                var section = page.Sections[index];
                if (index > 0)
                {
                    var dividerVisibility = CreateDividerVisibilityPredicate(sectionVisible, index);
                    yield return new(
                        MaybeWrapDynamicVisibility(context, CreateDivider(), dividerVisibility));
                }

                SectionBuildPlan? builtSection = null;
                PageBuildItem? failedSection = null;
                try
                {
                    builtSection = CreateSectionShell(context, page, section);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[Settings] Failed to build section '{page.ModId}:{page.Id}:{section.Id}': {ex}");
                    failedSection = new(CreateBuildErrorPlaceholder(
                        ModSettingsLocalization.Get("section.failed.title", "Section failed to load"),
                        string.Format(
                            ModSettingsLocalization.Get("section.failed.body", "Failed to build section '{0}'."),
                            section.Id)));
                }

                if (failedSection != null)
                {
                    yield return failedSection;
                    continue;
                }

                yield return new(builtSection!.Control);

                if (builtSection.LazyContentSection != null)
                {
                    var sectionPlan = builtSection;
                    builtSection.LazyContentSection.SetLazyContentBuilder(() =>
                    {
                        using (FastVerticalStack.DeferLayoutRequests())
                        {
                            foreach (var entry in section.Entries)
                            {
                                var item = CreateEntryBuildItem(context, page, section, entry, sectionPlan,
                                    entryNodePool);
                                (item.Parent ?? sectionPlan.EntryHost).AddChild(item.Control);
                                item.AfterAdded?.Invoke(item.Control);
                            }
                        }

                        if (sectionPlan.EnableGate != null)
                            ApplyEnabledRecursive(sectionPlan.EntryHost, sectionPlan.EnableGate,
                                ModSettingsPredicate.Evaluate(section.EnabledWhen));
                        if (context.PageEnableGate != null)
                            ApplyEnabledRecursive(sectionPlan.EntryHost, context.PageEnableGate,
                                ModSettingsPredicate.Evaluate(page.EnabledWhen));
                    });
                    continue;
                }

                foreach (var entry in section.Entries)
                    yield return CreateEntryBuildItem(context, page, section, entry, builtSection, entryNodePool);
            }
        }

        private static Func<bool>? CreateDividerVisibilityPredicate(IReadOnlyList<Func<bool>?> sectionVisible,
            int index)
        {
            if (sectionVisible[index] == null && AllBeforeAlwaysVisible(sectionVisible, index))
                return null;

            return () => IsSectionVisible(sectionVisible[index]) && AnyVisibleBefore(sectionVisible, index);
        }

        private static bool AllBeforeAlwaysVisible(IReadOnlyList<Func<bool>?> sectionVisible, int index)
        {
            for (var i = 0; i < index; i++)
                if (sectionVisible[i] != null)
                    return false;
            return true;
        }

        private static bool AnyVisibleBefore(IReadOnlyList<Func<bool>?> sectionVisible, int index)
        {
            for (var i = 0; i < index; i++)
                if (IsSectionVisible(sectionVisible[i]))
                    return true;
            return false;
        }

        private static bool IsSectionVisible(Func<bool>? predicate)
        {
            return predicate?.Invoke() ?? true;
        }

        internal static Control CreateToggleEntry(ModSettingsUiContext context, ToggleModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsToggleControl(
                entry.Binding.Read(),
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                    context.RequestRefresh();
                });
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateSliderEntry(ModSettingsUiContext context, SliderModSettingsEntryDefinition entry)
        {
            ModSettingsSliderControl? controlSlot = null;
            var control = new ModSettingsSliderControl(
                entry.Binding.Read(),
                entry.MinValue,
                entry.MaxValue,
                entry.Step,
                FormatValue,
                // The callback cannot run until after construction assigns controlSlot.
                // ReSharper disable once AccessToModifiedClosure
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                    controlSlot!.SetValue(entry.Binding.Read());
                    context.RequestRefresh();
                });
            controlSlot = control;
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);

            string FormatValue(double value)
            {
                var formatter = entry.ValueFormatter;
                if (formatter == null)
                    return value.ToString("0.##");

                try
                {
                    return formatter(value);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ModSettingsUiFactory] Slider formatter failed for {entry.Binding.ModId}.{entry.Binding.DataKey} ({entry.Id}): {ex}");
                    return value.ToString("0.##");
                }
            }
        }

        internal static Control CreateFloatSliderEntry(ModSettingsUiContext context,
            FloatSliderModSettingsEntryDefinition entry)
        {
            ModSettingsFloatSliderControl? controlSlot = null;
            var control = new ModSettingsFloatSliderControl(
                entry.Binding.Read(),
                entry.MinValue,
                entry.MaxValue,
                entry.Step,
                FormatValue,
                // The callback cannot run until after construction assigns controlSlot.
                // ReSharper disable once AccessToModifiedClosure
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                    controlSlot!.SetValue(entry.Binding.Read());
                    context.RequestRefresh();
                });
            controlSlot = control;
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);

            string FormatValue(float value)
            {
                var formatter = entry.ValueFormatter;
                if (formatter == null)
                    return value.ToString("0.##");

                try
                {
                    return formatter(value);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ModSettingsUiFactory] Float slider formatter failed for {entry.Binding.ModId}.{entry.Binding.DataKey} ({entry.Id}): {ex}");
                    return value.ToString("0.##");
                }
            }
        }

        internal static Control CreateChoiceEntry<TValue>(ModSettingsUiContext context,
            ChoiceModSettingsEntryDefinition<TValue> entry)
        {
            var resolvedOptions = ResolveOptions();

            Control control;
            Action refreshRegistration;

            if (entry.Presentation == ModSettingsChoicePresentation.Dropdown)
            {
                var dropdown = new ModSettingsDropdownChoiceControl<TValue>(
                    resolvedOptions,
                    entry.Binding.Read(),
                    value =>
                    {
                        entry.Binding.Write(value);
                        context.MarkDirty(entry.Binding);
                        context.RequestRefresh();
                    });
                if (entry.OptionsProvider != null)
                    dropdown.Opening += () => dropdown.SetOptions(ResolveOptions(), entry.Binding.Read());
                control = dropdown;
                refreshRegistration = () =>
                {
                    if (entry.OptionsProvider == null)
                        dropdown.SetValue(entry.Binding.Read());
                    else
                        dropdown.SetOptions(ResolveOptions(), entry.Binding.Read());
                };
            }
            else
            {
                var stepper = new ModSettingsChoiceControl<TValue>(
                    resolvedOptions,
                    entry.Binding.Read(),
                    value =>
                    {
                        entry.Binding.Write(value);
                        context.MarkDirty(entry.Binding);
                        context.RequestRefresh();
                    });
                control = stepper;
                refreshRegistration = () =>
                {
                    if (entry.OptionsProvider == null)
                        stepper.SetValue(entry.Binding.Read());
                    else
                        stepper.SetOptions(ResolveOptions(), entry.Binding.Read());
                };
            }

            RegisterRefreshWhenAlive(context, control, refreshRegistration,
                entry.OptionsProvider == null
                    ? ModSettingsUiRefreshSpec.ForBinding(entry.Binding)
                    : ModSettingsUiRefreshSpec.Always);

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);

            (TValue Value, string Label)[] ResolveOptions()
            {
                return
                [
                    .. entry.ResolveOptions()
                        .Select(option => (option.Value, Label: ModSettingsUiContext.Resolve(option.Label))),
                ];
            }
        }

        internal static Control CreateColorEntry(ModSettingsUiContext context, ColorModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsColorControl(
                entry.Binding.Read(),
                value =>
                {
                    entry.Binding.Write(value ?? string.Empty);
                    context.MarkDirty(entry.Binding);
                    context.RequestRefresh();
                },
                entry.EditAlpha,
                entry.EditIntensity);
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateStringLineEntry(ModSettingsUiContext context,
            StringModSettingsEntryDefinition entry)
        {
            var placeholder = ResolveStringFieldPlaceholder(entry);
            var control = new ModSettingsStringLineControl(
                entry.Binding.Read(),
                placeholder,
                entry.MaxLength,
                CreateStringFieldCommitHandler(context, entry),
                entry.ValueValidationVisual,
                entry.ValueValidationCommit);
            RegisterRefreshWhenAlive(context, control, () =>
            {
                if (control.Editor?.HasFocus() != true)
                    control.SetValue(entry.Binding.Read());
            }, ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateStringMultilineEntry(ModSettingsUiContext context,
            MultilineStringModSettingsEntryDefinition entry)
        {
            var placeholder = ResolveStringFieldPlaceholder(entry);
            var control = new ModSettingsStringMultilineControl(
                entry.Binding.Read(),
                placeholder,
                entry.MaxLength,
                CreateStringFieldCommitHandler(context, entry));
            RegisterRefreshWhenAlive(context, control, () =>
            {
                if (control.Editor?.HasFocus() != true)
                    control.SetValue(entry.Binding.Read());
            }, ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        private static string? ResolveStringFieldPlaceholder(StringFieldModSettingsEntryDefinition entry)
        {
            return entry.Placeholder != null ? ModSettingsUiContext.Resolve(entry.Placeholder) : null;
        }

        private static Action<string> CreateStringFieldCommitHandler(ModSettingsUiContext context,
            StringFieldModSettingsEntryDefinition entry)
        {
            return value =>
            {
                entry.Binding.Write(value);
                context.MarkDirty(entry.Binding);
                context.RequestRefresh();
            };
        }

        internal static Control CreateKeyBindingEntry(ModSettingsUiContext context,
            KeyBindingModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsKeyBindingControl(
                entry.Binding.Read(),
                entry.AllowModifierCombos,
                entry.AllowModifierOnly,
                entry.DistinguishModifierSides,
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                    context.RequestRefresh();
                });
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateInputBindingEntry(ModSettingsUiContext context,
            InputBindingModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsKeyBindingControl(
                entry.Binding.Read(),
                entry.AllowModifierCombos,
                entry.AllowModifierOnly,
                entry.DistinguishModifierSides,
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                    context.RequestRefresh();
                },
                entry.AllowActionBindings);
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateMultiKeyBindingEntry(ModSettingsUiContext context,
            MultiKeyBindingModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsMultiKeyBindingControl(
                entry.Binding.Read(),
                entry.AllowModifierCombos,
                entry.AllowModifierOnly,
                entry.DistinguishModifierSides,
                value =>
                {
                    entry.Binding.Write(value);
                    context.MarkDirty(entry.Binding);
                });
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateButtonEntry(ModSettingsUiContext context, ButtonModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsTextButton(
                ModSettingsUiContext.Resolve(entry.ButtonText),
                entry.Tone,
                () =>
                {
                    entry.Action();
                    context.RequestRefresh();
                });

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                control,
                null,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateHostContextButtonEntry(ModSettingsUiContext context,
            HostContextButtonModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsTextButton(
                ModSettingsUiContext.Resolve(entry.ButtonText),
                entry.Tone,
                () =>
                {
                    entry.Action(context);
                    context.RequestRefresh();
                });

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                control,
                null,
                entry.Label,
                entry.Description);
        }

        internal static Control CreateHeaderEntry(ModSettingsUiContext context, HeaderModSettingsEntryDefinition entry)
        {
            var container = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            container.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.header.layout.separation", 6));
            container.AddChild(CreateRefreshableSectionTitle(context, entry.Label,
                () => ResolveEntryLabelDisplay(entry.Label)));
            if (entry.Description != null)
                container.AddChild(CreateRefreshableDescriptionLabel(context, entry.Description,
                    () => ModSettingsUiContext.Resolve(entry.Description)));
            return container;
        }

        internal static Control CreateParagraphEntry(ModSettingsUiContext context,
            ParagraphModSettingsEntryDefinition entry)
        {
            var cap = entry.MaxBodyHeight ?? ModSettingsUiPresentation.ParagraphMaxBodyHeight;
            return CreateRefreshableParagraphBlock(context, entry.Label,
                () => ModSettingsUiContext.Resolve(entry.Label), cap);
        }

        internal static Control CreateInfoCardEntry(ModSettingsUiContext context,
            InfoCardModSettingsEntryDefinition entry)
        {
            var line = new MarginContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var cardMargins = RitsuShellThemeLayoutResolver.ResolveEdges("components.infoCard.layout.margin", 8);
            cardMargins = new(
                RitsuShellThemeLayoutResolver.ResolveInt("components.infoCard.layout.margin.left", cardMargins.Left),
                RitsuShellThemeLayoutResolver.ResolveInt("components.infoCard.layout.margin.top", 6),
                RitsuShellThemeLayoutResolver.ResolveInt("components.infoCard.layout.margin.right", cardMargins.Right),
                RitsuShellThemeLayoutResolver.ResolveInt("components.infoCard.layout.margin.bottom", 6));
            line.AddThemeConstantOverride("margin_left", cardMargins.Left);
            line.AddThemeConstantOverride("margin_right", cardMargins.Right);
            line.AddThemeConstantOverride("margin_top", cardMargins.Top);
            line.AddThemeConstantOverride("margin_bottom", cardMargins.Bottom);

            var surface = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            surface.AddThemeStyleboxOverride("panel", CreateInsetSurfaceStyle());
            line.AddChild(surface);

            var stack = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            stack.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.infoCard.layout.separation", 6));
            surface.AddChild(stack);

            stack.AddChild(CreateRefreshableSectionTitle(context, entry.Label,
                () => ResolveEntryLabelDisplay(entry.Label)));

            if (entry.Description != null)
                stack.AddChild(CreateRefreshableDescriptionLabel(context, entry.Description,
                    () => ModSettingsUiContext.Resolve(entry.Description)));

            stack.AddChild(CreateRefreshableParagraphBlock(context, entry.Body,
                () => ModSettingsUiContext.Resolve(entry.Body),
                ModSettingsUiPresentation.ParagraphMaxBodyHeight));
            return line;
        }

        internal static Control CreateRuntimeHotkeySummaryEntry(ModSettingsUiContext context,
            RuntimeHotkeySummaryModSettingsEntryDefinition entry)
        {
            var line = new MarginContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var summaryMargins = RitsuShellThemeLayoutResolver.ResolveEdges(
                "components.hotkeySummary.layout.margin", 8);
            summaryMargins = new(
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.margin.left",
                    summaryMargins.Left),
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.margin.top", 3),
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.margin.right",
                    summaryMargins.Right),
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.margin.bottom", 3));
            line.AddThemeConstantOverride("margin_left", summaryMargins.Left);
            line.AddThemeConstantOverride("margin_right", summaryMargins.Right);
            line.AddThemeConstantOverride("margin_top", summaryMargins.Top);
            line.AddThemeConstantOverride("margin_bottom", summaryMargins.Bottom);

            var surface = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            surface.AddThemeStyleboxOverride("panel", CreateEntrySurfaceStyle());
            line.AddChild(surface);

            var row = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            row.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.rowSeparation", 20));
            surface.AddChild(row);

            var left = new VBoxContainer
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.hotkeySummary.layout.leftMinSize",
                    new(220f, 0f)),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            left.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.leftSeparation", 6));
            row.AddChild(left);

            var titleRow = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Begin,
            };
            titleRow.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.titleRowSeparation", 8));
            left.AddChild(titleRow);

            var title = CreateRefreshableHeaderLabel(context, entry.Label,
                () => ResolveEntryLabelDisplay(entry.Label), 20, HorizontalAlignment.Left,
                RitsuShellTheme.Current.Text.RichTitle);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            titleRow.AddChild(title);

            var idLabel = new Label
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center,
                Visible = entry.Description != null,
            };
            idLabel.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.Body);
            idLabel.AddThemeFontSizeOverride("font_size", RitsuShellTheme.Current.Metric.FontSize.Secondary);
            idLabel.AddThemeColorOverride("font_color", RitsuShellTheme.Current.Text.RichMuted);
            titleRow.AddChild(idLabel);
            var idLabelSpec = entry.Description?.GetUiRefreshSpec() ?? ModSettingsUiRefreshSpec.StaticDisplay;
            RefreshIdLabel();
            RegisterRefreshWhenAlive(context, idLabel, RefreshIdLabel, idLabelSpec);

            left.AddChild(CreateRefreshableDescriptionLabel(context, entry.Body,
                () => ModSettingsUiContext.Resolve(entry.Body)));

            var bindingsColumn = new VBoxContainer
            {
                CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.hotkeySummary.layout.bindingsMinSize",
                    new(240f, 0f)),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            bindingsColumn.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.hotkeySummary.layout.bindingsSeparation", 6));
            row.AddChild(bindingsColumn);

            var bindings = entry.Bindings.Count > 0
                ? entry.Bindings
                : [ModSettingsText.Literal(ModSettingsLocalization.Get("keybinding.unbound", "Unbound"))];
            foreach (var binding in bindings)
            {
                var chip = new PanelContainer
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                };
                chip.AddThemeStyleboxOverride("panel", CreateInsetSurfaceStyle());
                var chipLabel = new Label
                {
                    Text = ResolveBindingText(binding),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                };
                chipLabel.AddThemeFontOverride("font", RitsuShellTheme.Current.Font.BodyBold);
                chipLabel.AddThemeFontSizeOverride("font_size", RitsuShellTheme.Current.Metric.FontSize.ValueLabel);
                chipLabel.AddThemeColorOverride("font_color", RitsuShellTheme.Current.Text.LabelPrimary);
                chip.AddChild(chipLabel);
                bindingsColumn.AddChild(chip);
                RegisterRefreshWhenAlive(context, chipLabel, () =>
                {
                    chipLabel.Text = ResolveBindingText(binding);
                    FastVerticalStack.RequestAncestorLayouts(bindingsColumn);
                }, binding.GetUiRefreshSpec());
            }

            return line;

            void RefreshIdLabel()
            {
                var idText = entry.Description == null ? string.Empty : ModSettingsUiContext.Resolve(entry.Description);
                idLabel.Text = string.IsNullOrWhiteSpace(idText) ? string.Empty : $"({idText})";
                idLabel.Visible = !string.IsNullOrWhiteSpace(idText);
            }

            static string ResolveBindingText(ModSettingsText binding)
            {
                var text = ModSettingsUiContext.Resolve(binding);
                return string.IsNullOrWhiteSpace(text)
                    ? ModSettingsLocalization.Get("keybinding.unbound", "Unbound")
                    : text;
            }
        }

        internal static Control CreateImageEntry(ModSettingsUiContext context, ImageModSettingsEntryDefinition entry)
        {
            var container = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            container.AddThemeConstantOverride("separation",
                RitsuShellThemeLayoutResolver.ResolveInt("components.image.layout.separation", 8));
            container.AddChild(CreateRefreshableSectionTitle(context, entry.Label,
                () => ResolveEntryLabelDisplay(entry.Label)));

            if (entry.Description != null)
                container.AddChild(CreateRefreshableDescriptionLabel(context, entry.Description,
                    () => ModSettingsUiContext.Resolve(entry.Description)));

            var surface = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new(0f, entry.PreviewHeight),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            surface.AddThemeStyleboxOverride("panel", CreateEntrySurfaceStyle());

            var preview = new TextureRect
            {
                Texture = entry.TextureProvider(),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new(0f, entry.PreviewHeight),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            RegisterRefreshWhenAlive(context, preview, () => preview.Texture = entry.TextureProvider(),
                ModSettingsUiRefreshSpec.StaticDisplay);
            surface.AddChild(preview);
            container.AddChild(surface);
            return container;
        }

        internal static Control CreateCustomEntry(ModSettingsUiContext context, CustomModSettingsEntryDefinition entry)
        {
            return entry.ControlFactory(context);
        }

        internal static Control CreateListEntry<TItem>(ModSettingsUiContext context,
            ListModSettingsEntryDefinition<TItem> entry)
        {
            return new ModSettingsListControl<TItem>(context, entry);
        }

        internal static Control CreateIntSliderEntry(ModSettingsUiContext context,
            IntSliderModSettingsEntryDefinition entry)
        {
            ModSettingsSliderControl? controlSlot = null;
            var control = new ModSettingsSliderControl(
                entry.Binding.Read(),
                entry.MinValue,
                entry.MaxValue,
                entry.Step,
                FormatValue,
                // The callback cannot run until after construction assigns controlSlot.
                // ReSharper disable once AccessToModifiedClosure
                value =>
                {
                    entry.Binding.Write(Mathf.RoundToInt(value));
                    context.MarkDirty(entry.Binding);
                    controlSlot!.SetValue(entry.Binding.Read());
                    context.RequestRefresh();
                });
            controlSlot = control;
            RegisterRefreshWhenAlive(context, control, () => control.SetValue(entry.Binding.Read()),
                ModSettingsUiRefreshSpec.ForBinding(entry.Binding));

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                control,
                entry.Binding,
                entry.MenuCapabilities,
                entry.Label,
                entry.Description);

            string FormatValue(double value)
            {
                var intValue = Mathf.RoundToInt(value);
                var formatter = entry.ValueFormatter;
                if (formatter == null)
                    return intValue.ToString();

                try
                {
                    return formatter(intValue);
                }
                catch (Exception ex)
                {
                    RitsuLibFramework.Logger.Warn(
                        $"[ModSettingsUiFactory] Int slider formatter failed for {entry.Binding.ModId}.{entry.Binding.DataKey} ({entry.Id}): {ex}");
                    return intValue.ToString();
                }
            }
        }

        internal static Control CreateSubpageEntry(ModSettingsUiContext context,
            SubpageModSettingsEntryDefinition entry)
        {
            var control = new ModSettingsTextButton(
                ModSettingsUiContext.Resolve(entry.ButtonText, ModSettingsLocalization.Get("button.open", "Open")),
                ModSettingsButtonTone.Accent,
                () => context.NavigateToPage(entry.TargetPageId))
            {
                CustomMinimumSize = new(EntryControlWidth, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight),
            };
            control.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                "components.subpageButton.layout.minSize",
                control.CustomMinimumSize);

            return CreateSettingLine(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                control,
                null,
                entry.Label,
                entry.Description);
        }

        internal static bool TryCreatePooledStandardEntry(ModSettingsUiContext context,
            ModSettingsEntryDefinition entry, ModSettingsReusableEntryNodePool? pool, out Control control)
        {
            control = null!;
            if (pool == null)
                return false;

            while (entry is ModSettingsEntryDecorator decorator)
                entry = decorator.Inner;

            switch (entry)
            {
                case ToggleModSettingsEntryDefinition toggle:
                    control = CreatePooledToggleEntry(context, toggle, pool);
                    return true;
                case ButtonModSettingsEntryDefinition button:
                    control = CreatePooledButtonEntry(context, button, pool);
                    return true;
                case HostContextButtonModSettingsEntryDefinition hostButton:
                    control = CreatePooledHostContextButtonEntry(context, hostButton, pool);
                    return true;
                case SubpageModSettingsEntryDefinition subpage:
                    control = CreatePooledSubpageEntry(context, subpage, pool);
                    return true;
                default:
                    return false;
            }
        }

        private static Control CreatePooledToggleEntry(ModSettingsUiContext context,
            ToggleModSettingsEntryDefinition entry, ModSettingsReusableEntryNodePool pool)
        {
            var line = pool.Rent(ModSettingsReusableEntryKind.Toggle);
            var toggle = line.GetValueControl<ModSettingsToggleControl>();
            toggle.BindValue(entry.Binding.Read(), value =>
            {
                entry.Binding.Write(value);
                context.MarkDirty(entry.Binding);
                context.RequestRefresh();
            });

            var version = line.Bind(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiControlFactoryHelper.ResolveDescription(entry.Description),
                CreateEntryActionsButton(context, entry.Binding, entry.MenuCapabilities),
                entry.Label,
                entry.Description);
            RegisterRefreshWhenAlive(context, line, () =>
            {
                if (line.ReuseVersion != version)
                    return;
                toggle.SetValue(entry.Binding.Read());
            }, ModSettingsUiRefreshSpec.ForBinding(entry.Binding));
            AttachModifiedFromDefaultIndicator(context, line, entry.Binding, version);
            return line;
        }

        private static Control CreatePooledButtonEntry(ModSettingsUiContext context,
            ButtonModSettingsEntryDefinition entry, ModSettingsReusableEntryNodePool pool)
        {
            var line = pool.Rent(ModSettingsReusableEntryKind.TextButton);
            var button = line.GetValueControl<ModSettingsTextButton>();
            button.Configure(ModSettingsUiContext.Resolve(entry.ButtonText), entry.Tone, () =>
            {
                entry.Action();
                context.RequestRefresh();
            });

            var version = line.Bind(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                null,
                entry.Label,
                entry.Description);
            RegisterRefreshWhenAlive(context, line, () =>
            {
                if (line.ReuseVersion != version || !GodotObject.IsInstanceValid(button))
                    return;
                button.Configure(ModSettingsUiContext.Resolve(entry.ButtonText), entry.Tone, () =>
                {
                    entry.Action();
                    context.RequestRefresh();
                });
            }, entry.ButtonText.GetUiRefreshSpec());
            return line;
        }

        private static Control CreatePooledHostContextButtonEntry(ModSettingsUiContext context,
            HostContextButtonModSettingsEntryDefinition entry, ModSettingsReusableEntryNodePool pool)
        {
            var line = pool.Rent(ModSettingsReusableEntryKind.TextButton);
            var button = line.GetValueControl<ModSettingsTextButton>();
            button.Configure(ModSettingsUiContext.Resolve(entry.ButtonText), entry.Tone, () =>
            {
                entry.Action(context);
                context.RequestRefresh();
            });

            var version = line.Bind(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                null,
                entry.Label,
                entry.Description);
            RegisterRefreshWhenAlive(context, line, () =>
            {
                if (line.ReuseVersion != version || !GodotObject.IsInstanceValid(button))
                    return;
                button.Configure(ModSettingsUiContext.Resolve(entry.ButtonText), entry.Tone, () =>
                {
                    entry.Action(context);
                    context.RequestRefresh();
                });
            }, entry.ButtonText.GetUiRefreshSpec());
            return line;
        }

        private static Control CreatePooledSubpageEntry(ModSettingsUiContext context,
            SubpageModSettingsEntryDefinition entry, ModSettingsReusableEntryNodePool pool)
        {
            var line = pool.Rent(ModSettingsReusableEntryKind.TextButton);
            var button = line.GetValueControl<ModSettingsTextButton>();
            button.Configure(
                ModSettingsUiContext.Resolve(entry.ButtonText, ModSettingsLocalization.Get("button.open", "Open")),
                ModSettingsButtonTone.Accent,
                () => context.NavigateToPage(entry.TargetPageId));
            ApplySubpageButtonMinSize(button);

            var version = line.Bind(
                context,
                () => ModSettingsUiContext.Resolve(entry.Label),
                () => ModSettingsUiContext.Resolve(entry.Description),
                null,
                entry.Label,
                entry.Description);
            RegisterRefreshWhenAlive(context, line, () =>
            {
                if (line.ReuseVersion != version || !GodotObject.IsInstanceValid(button))
                    return;
                button.Configure(
                    ModSettingsUiContext.Resolve(entry.ButtonText,
                        ModSettingsLocalization.Get("button.open", "Open")),
                    ModSettingsButtonTone.Accent,
                    () => context.NavigateToPage(entry.TargetPageId));
                ApplySubpageButtonMinSize(button);
            }, entry.ButtonText.GetUiRefreshSpec());
            return line;

            static void ApplySubpageButtonMinSize(ModSettingsTextButton button)
            {
                button.CustomMinimumSize = RitsuShellThemeLayoutResolver.ResolveMinSize(
                    "components.subpageButton.layout.minSize",
                    new(EntryControlWidth, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight));
            }
        }

        internal sealed record PageBuildItem(
            Control Control,
            Control? Parent = null,
            Action<Control>? AfterAdded = null);

        private static void AttachModifiedFromDefaultIndicator<TValue>(
            ModSettingsUiContext context,
            Control lineControl,
            IModSettingsValueBinding<TValue> binding,
            int? expectedReuseVersion = null)
        {
            if (lineControl is not FastSettingLine line ||
                binding is not IDefaultModSettingsValueBinding<TValue> defaults)
                return;

            TValue defaultValue;
            try
            {
                defaultValue = defaults.CreateDefaultValue();
            }
            catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
            {
                return;
            }

            UpdateIndicator();
            RegisterRefreshWhenAlive(context, line, UpdateIndicator, ModSettingsUiRefreshSpec.ForBinding(binding));
            return;

            void UpdateIndicator()
            {
                if (expectedReuseVersion.HasValue && line.ReuseVersion != expectedReuseVersion.Value)
                    return;

                try
                {
                    var current = binding.Read();
                    line.SetModifiedFromDefault(!AreSettingValuesEqual(current, defaultValue));
                }
                catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                {
                    line.SetModifiedFromDefault(false);
                }
            }
        }

        private static bool AreSettingValuesEqual<TValue>(TValue left, TValue right)
        {
            if (ReferenceEquals(left, right))
                return true;
            if (left is null || right is null)
                return false;

            switch (left)
            {
                case double ld when right is double rd:
                    return Math.Abs(ld - rd) <= 1e-9d;
                case float lf when right is float rf:
                    return MathF.Abs(lf - rf) <= 1e-6f;
                case string ls when right is string rs:
                    return string.Equals(ls, rs, StringComparison.Ordinal);
                case System.Collections.IList leftList when right is System.Collections.IList rightList:
                    if (leftList.Count != rightList.Count)
                        return false;
                    for (var i = 0; i < leftList.Count; i++)
                        if (!Equals(leftList[i], rightList[i]))
                            return false;
                    return true;
                default:
                    return EqualityComparer<TValue>.Default.Equals(left, right);
            }
        }
    }
}
