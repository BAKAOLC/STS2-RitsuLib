using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Patching.Core;
using STS2RitsuLib.Patching.Inlining;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Combat.HealthBars.Patches
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Renders native poison and forecast segments from both registries on <see cref="NHealthBar" />.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         在 <see cref="NHealthBar" /> 上绘制原版中毒和两个注册表提供的预测片段。
    ///     </para>
    /// </summary>
    internal static class NHealthBarForecastPatchHelper
    {
        private static readonly AttachedState<NHealthBar, HealthBarForecastUiState?> UiStates = new(() => null);

        private static readonly Color PoisonLethalTextColor = new("76FF40");
        private static readonly Color PoisonLethalOutlineColor = new("074700");
        private static readonly Color DoomLethalTextColor = new("FB8DFF");
        private static readonly Color DoomLethalOutlineColor = new("2D1263");
        private static readonly LethalLabelStyle DoomLethalStyle = new(DoomLethalTextColor, DoomLethalOutlineColor);

        public static void RefreshForegroundOverlay(NHealthBar healthBar)
        {
            BaseLibVisualGraftBridge.TryRegisterSecondary();
            var suppressBaseLibRenderer = BaseLibHealthBarForecastBridge.ShouldSuppressBaseLibRenderer();
            var creature = healthBar._creature;
            if (creature.CurrentHp <= 0 || creature.IsInfiniteHpDisplayed())
            {
                HealthBarForecastLocks.Record(healthBar, null);
                if (suppressBaseLibRenderer)
                    HideBaseLibForecastContainers(healthBar);
                HideAllCustomSegments(healthBar);
                return;
            }

            var customSegments = GetCustomSegments(creature);
            var graftHp = Math.Max(0, HealthBarVisualGraftRegistry.Aggregate(creature).GraftHp);
            var locked = HealthBarForecastLocks.GetLocked(healthBar, graftHp);
            var layout = locked ?? HealthBarForecastLayout.Capture(
                customSegments,
                creature.CombatState?.CurrentSide,
                creature.Side,
                creature.CurrentHp,
                creature.MaxHp,
                graftHp,
                Math.Max(0, creature.GetPower<PoisonPower>()?.CalculateTotalDamageNextTurn() ?? 0),
                creature.GetPowerAmount<DoomPower>());

            if (customSegments.Length == 0 && locked == null)
            {
                // The vanilla render is a valid layout even when both sides are empty.
                HealthBarForecastLocks.Record(healthBar, layout);
                if (suppressBaseLibRenderer)
                    HideBaseLibForecastContainers(healthBar);
                HideAllCustomSegments(healthBar);
                return;
            }

            if (!EnsureUiState(healthBar) || UiStates[healthBar] is not { } state)
            {
                HealthBarForecastLocks.Record(healthBar, null);
                return;
            }

            EnsureOverlayOrder(healthBar, state);
            var visualHp = HealthBarForecastLayout.WithGraft(creature.CurrentHp, graftHp);
            var visualDenom = Math.Max(creature.MaxHp, visualHp);
            var maxWidth = GetMaxFgWidth(healthBar);
            PlaceOvercapSegments(healthBar, state, layout.OvercapSegments, maxWidth, visualDenom);
            var right = PlaceRightSegments(healthBar, state, layout, locked != null, graftHp, maxWidth, visualDenom);
            if (locked == null)
                HealthBarForecastLocks.Record(healthBar, layout);

            var remainingHp = right.RemainingHpAfterRight;
            if (remainingHp <= 0)
            {
                HideSegments(state.LeftSegments);
                state.LastRender = right;
                if (suppressBaseLibRenderer)
                    HideBaseLibForecastContainers(healthBar);
                return;
            }

            var leftSegments = layout.LeftSegments;

            state.OverlapLeftZ.Clear();
            var leftIndex = 0;
            var chainedLeft = leftSegments
                .Where(s => s.LeftOriginLayout == HealthBarForecastLeftOriginLayout.Chained)
                .ToArray();
            PlaceChainedLeftSegments(
                healthBar,
                state,
                chainedLeft,
                remainingHp,
                maxWidth,
                right.HasRightForecast,
                right.RightForecastEdgeOffsetRight,
                visualDenom,
                ref leftIndex);

            var overlapLeft = leftSegments
                .Where(s => s.LeftOriginLayout == HealthBarForecastLeftOriginLayout.OverlapFromOrigin)
                .ToArray();
            PlaceOverlapLeftSegments(
                healthBar,
                state,
                overlapLeft,
                remainingHp,
                maxWidth,
                right.HasRightForecast,
                right.RightForecastEdgeOffsetRight,
                visualDenom,
                ref leftIndex);

            HideSegments(state.LeftSegments, leftIndex);
            var lethalLeftStyle =
                ResolveLeftLethalStyle(layout.DoomAmount, remainingHp, leftSegments, state.OverlapLeftZ);
            state.LastRender = right with
            {
                LethalLeftStyle = lethalLeftStyle ?? right.LethalLeftStyle,
                DoomLethalAfterRight = right.HasRightForecast && layout.DoomAmount >= remainingHp,
            };

            if (suppressBaseLibRenderer)
                HideBaseLibForecastContainers(healthBar);
        }

        private static HealthBarForecastRenderResult PlaceRightSegments(
            NHealthBar healthBar,
            HealthBarForecastUiState state,
            HealthBarForecastLayout.Snapshot layout,
            bool locked,
            int graftHp,
            float maxWidth,
            int visualDenom)
        {
            var creature = healthBar._creature;
            var hp = creature.CurrentHp;
            var visualHp = HealthBarForecastLayout.WithGraft(hp, graftHp);
            var hpForeground = healthBar._hpForeground;
            var nativePoison = layout.VanillaPoison?.Clip(hp);
            var remainingHp = HealthBarForecastLayout.WithGraft(nativePoison?.EndHp ?? hp, graftHp);
            if (!locked && layout.Slices.Length == 0)
            {
                HideSegments(state.RightSegments);
                return new(false, hpForeground.OffsetRight, null, null, remainingHp);
            }

            var poison = (NinePatchRect)healthBar._poisonForeground;
            if (locked || layout.Timed)
                poison.Visible = false;
            if (locked && nativePoison is { } vanilla)
                Place(vanilla, poison);

            var edgeHp = remainingHp;
            var poisonLethal = locked && nativePoison?.EndHp == 0;
            var shouldClearTint = locked;
            var arrangedVisible = false;
            LethalLabelStyle? lethalStyle = null;
            var rightIndex = 0;
            foreach (var original in layout.Slices)
            {
                if (original.Clip(visualHp) is not { } slice)
                    continue;

                if (!arrangedVisible)
                    edgeHp = slice.StartHp;
                arrangedVisible = true;
                if (slice.Source is { } segment)
                {
                    EnsureSegmentCount(state.RightSegments, state.RightContainer, rightIndex + 1, state.RightTemplate);
                    var node = state.RightSegments[rightIndex++];
                    ApplyForecastSegmentAppearance(node, segment.Color, segment.OverlayMaterial,
                        segment.OverlaySelfModulate);
                    Place(slice, node);
                    if (slice.EndHp == 0)
                    {
                        lethalStyle = segment.AffectsHpLabel
                            ? new(segment.Color, DarkenForOutline(segment.Color))
                            : null;
                        if (segment.AffectsHpLabel)
                            poisonLethal = false;
                        shouldClearTint |= layout.Timed && !segment.AffectsHpLabel;
                    }
                }
                else
                {
                    Place(slice, poison);
                    poisonLethal = slice.EndHp == 0;
                }

                remainingHp = slice.EndHp;
            }

            HideSegments(state.RightSegments, rightIndex);
            var foregroundHp = arrangedVisible ? remainingHp : nativePoison?.EndHp ?? hp;
            hpForeground.Visible = foregroundHp > 0;
            hpForeground.OffsetRight = GetFgWidth(healthBar, foregroundHp, visualDenom) - maxWidth;
            LethalLabelStyle? nativeDoomStyle = null;
            if (locked)
            {
                // The native refresh used live powers. Restore the captured threshold, including zero.
                var doom = (NinePatchRect)healthBar._doomForeground;
                var doomHp = layout.DoomAmount;
                doom.Visible = doomHp > 0 && foregroundHp > 0;
                if (doom.Visible)
                {
                    var doomEdge = GetFgWidth(healthBar, doomHp, visualDenom) - maxWidth + doom.PatchMarginRight;
                    doom.OffsetRight = Math.Min(hpForeground.OffsetRight, doomEdge);
                    if (doomHp >= foregroundHp)
                    {
                        doom.OffsetRight = hpForeground.OffsetRight;
                        nativeDoomStyle = DoomLethalStyle;
                        if (!arrangedVisible)
                            hpForeground.Visible = false;
                    }
                }
            }
            else if (healthBar._doomForeground is { Visible: true } doom)
            {
                doom.Visible = foregroundHp > 0;
                doom.OffsetRight = Math.Min(doom.OffsetRight, hpForeground.OffsetRight);
            }

            if (!arrangedVisible && nativePoison is { } outer)
                edgeHp = outer.StartHp;
            return new(arrangedVisible || nativePoison.HasValue, GetFgWidth(healthBar, edgeHp, visualDenom) - maxWidth,
                lethalStyle, nativeDoomStyle, remainingHp, poisonLethal, shouldClearTint);

            void Place(HealthBarForecastLayout.Slice slice, NinePatchRect node)
            {
                node.Visible = true;
                node.OffsetLeft = slice.EndHp > 0
                    ? Math.Max(0f, GetFgWidth(healthBar, slice.EndHp, visualDenom) - node.PatchMarginLeft)
                    : 0f;
                node.OffsetRight = GetFgWidth(healthBar, slice.StartHp, visualDenom) - maxWidth;
            }
        }

        public static void RefreshMiddlegroundOverlay(NHealthBar healthBar)
        {
            var state = UiStates[healthBar];
            if (state == null)
                return;

            if (!state.LastRender.HasRightForecast)
            {
                state.MiddlegroundTweenTarget = null;
                return;
            }

            var creature = healthBar._creature;
            if (creature.CurrentHp <= 0 || creature.IsInfiniteHpDisplayed())
                return;

            var hpMiddleground = healthBar._hpMiddleground;
            var targetOffsetRight = state.LastRender.RightForecastEdgeOffsetRight;
            var hpChanged = creature.CurrentHp != state.MiddlegroundHpOnLastTween ||
                            creature.MaxHp != state.MiddlegroundMaxHpOnLastTween;
            var targetChanged = state.MiddlegroundTweenTarget is not { } lastTarget ||
                                !Mathf.IsEqualApprox(lastTarget, targetOffsetRight);
            if (!hpChanged && !targetChanged)
                return;

            state.MiddlegroundHpOnLastTween = creature.CurrentHp;
            state.MiddlegroundMaxHpOnLastTween = creature.MaxHp;
            state.MiddlegroundTweenTarget = targetOffsetRight;

            var shouldAnimateImmediately = targetOffsetRight >= hpMiddleground.OffsetRight;
            hpMiddleground.OffsetRight += 1f;

            healthBar._middlegroundTween?.Kill();
            var tween = healthBar.CreateTween();
            tween.TweenProperty(hpMiddleground, "offset_right", targetOffsetRight - 2f, 1.0)
                .SetDelay(shouldAnimateImmediately ? 0.0 : 1.0)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Expo);
            healthBar._middlegroundTween = tween;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Repositions the delayed-damage layer without animation after the bar container is resized. The base
        ///         method aligns it to the HP edge before custom forecasts are applied.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         生命条容器调整尺寸后，无动画地重新定位延迟扣血层。原版方法会先将其对齐到应用自定义预测前的
        ///         生命值边缘。
        ///     </para>
        /// </summary>
        /// <param name="healthBar">
        ///     <para xml:lang="en">The health-bar node to update.</para>
        ///     <para xml:lang="zh-CN">要更新的生命条节点。</para>
        /// </param>
        public static void SnapMiddlegroundToForecast(NHealthBar healthBar)
        {
            var state = UiStates[healthBar];
            if (state == null || !state.LastRender.HasRightForecast)
                return;

            var creature = healthBar._creature;
            if (creature.CurrentHp <= 0 || creature.IsInfiniteHpDisplayed())
                return;

            var targetOffsetRight = state.LastRender.RightForecastEdgeOffsetRight;
            healthBar._middlegroundTween?.Kill();
            healthBar._hpMiddleground.OffsetRight = targetOffsetRight - 2f;
            state.MiddlegroundHpOnLastTween = creature.CurrentHp;
            state.MiddlegroundMaxHpOnLastTween = creature.MaxHp;
            state.MiddlegroundTweenTarget = targetOffsetRight;
        }

        public static void RefreshTextOverlay(NHealthBar healthBar)
        {
            var state = UiStates[healthBar];
            if (state == null)
                return;

            var creature = healthBar._creature;
            if (creature.CurrentHp <= 0 || creature.IsInfiniteHpDisplayed())
                return;

            var hpLabel = healthBar._hpLabel;
            if (state.LastRender.PoisonLethal)
            {
                hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, PoisonLethalTextColor);
                hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, PoisonLethalOutlineColor);
                return;
            }

            var lethalStyle = state.LastRender.LethalRightStyle ?? state.LastRender.LethalLeftStyle;
            if (!lethalStyle.HasValue)
            {
                if (state.LastRender.DoomLethalAfterRight)
                {
                    hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, DoomLethalTextColor);
                    hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, DoomLethalOutlineColor);
                }
                else if (state.LastRender.ClearNativeLethalTint)
                {
                    var color = hpLabel.GetThemeColor(ThemeConstants.Label.FontColor);
                    if (color == PoisonLethalTextColor || color == DoomLethalTextColor)
                    {
                        hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, NHealthBar._defaultFontColor);
                        hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor,
                            healthBar._blockOutline.Visible
                                ? NHealthBar._blockOutlineColor
                                : NHealthBar._defaultFontOutlineColor);
                    }
                }

                return;
            }

            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, lethalStyle.Value.TextColor);
            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, lethalStyle.Value.OutlineColor);
        }

        private static void PlaceChainedLeftSegments(
            NHealthBar healthBar,
            HealthBarForecastUiState state,
            HealthBarForecastSegment[] chainedOrdered,
            int remainingHp,
            float maxWidth,
            bool hasRightForecast,
            float rightForecastEdgeOffsetRight,
            int visualDenom,
            ref int leftIndex)
        {
            var leftAccumulated = 0;
            foreach (var segment in chainedOrdered)
            {
                if (leftAccumulated >= remainingHp)
                    break;

                var segmentStart = leftAccumulated;
                leftAccumulated = Math.Min(remainingHp, SaturatingAddNonNegative(leftAccumulated, segment.Amount));
                if (leftAccumulated <= segmentStart)
                    continue;

                EnsureSegmentCount(state.LeftSegments, state.LeftContainer, leftIndex + 1, state.LeftTemplate);
                var node = state.LeftSegments[leftIndex];
                var startWidth = GetFgWidth(healthBar, segmentStart, visualDenom);
                var endWidth = GetFgWidth(healthBar, leftAccumulated, visualDenom);

                node.Visible = true;
                ApplyForecastSegmentAppearance(
                    node,
                    segment.Color,
                    segment.OverlayMaterial,
                    segment.OverlaySelfModulate);
                node.OffsetLeft = segmentStart > 0 ? Math.Max(0f, startWidth - node.PatchMarginLeft) : 0f;
                var leftOffsetRight = Math.Min(0f, endWidth - maxWidth + node.PatchMarginRight);
                if (hasRightForecast)
                    leftOffsetRight = Math.Min(leftOffsetRight, rightForecastEdgeOffsetRight);
                node.OffsetRight = leftOffsetRight;

                leftIndex++;
            }
        }

        private static void PlaceOverlapLeftSegments(
            NHealthBar healthBar,
            HealthBarForecastUiState state,
            HealthBarForecastSegment[] overlapSegments,
            int remainingHp,
            float maxWidth,
            bool hasRightForecast,
            float rightForecastEdgeOffsetRight,
            int visualDenom,
            ref int leftIndex)
        {
            if (overlapSegments.Length == 0)
                return;

            foreach (var grp in overlapSegments.GroupBy(s => s.LeftExclusiveZGroup).OrderBy(g => g.Key))
            {
                // Larger amounts draw first (bottom); equal amounts stack deterministically by Order then
                // registration order, later on top. No time-based reordering: the health bar only refreshes
                // on game events, so a timer could never animate reliably and would flip at random refreshes.
                var sorted = grp
                    .OrderByDescending(s => s.Amount)
                    .ThenBy(s => s.Order)
                    .ToArray();

                foreach (var segment in sorted)
                {
                    var visibleAmount = Math.Min(segment.Amount, remainingHp);
                    if (visibleAmount <= 0)
                        continue;

                    EnsureSegmentCount(state.LeftSegments, state.LeftContainer, leftIndex + 1, state.LeftTemplate);
                    var node = state.LeftSegments[leftIndex];
                    var endWidth = GetFgWidth(healthBar, visibleAmount, visualDenom);
                    state.OverlapLeftZ.Add((segment, leftIndex));

                    node.Visible = true;
                    ApplyForecastSegmentAppearance(
                        node,
                        segment.Color,
                        segment.OverlayMaterial,
                        segment.OverlaySelfModulate);
                    node.OffsetLeft = 0f;
                    var leftOffsetRight = Math.Min(0f, endWidth - maxWidth + node.PatchMarginRight);
                    if (hasRightForecast)
                        leftOffsetRight = Math.Min(leftOffsetRight, rightForecastEdgeOffsetRight);
                    node.OffsetRight = leftOffsetRight;

                    leftIndex++;
                }
            }
        }

        private static void PlaceOvercapSegments(NHealthBar healthBar, HealthBarForecastUiState state,
            HealthBarForecastSegment[] segments, float maxWidth, int visualDenom)
        {
            var maxHp = Math.Max(0, healthBar._creature.MaxHp);
            if (maxHp == 0 || maxWidth <= 0f)
            {
                HideSegments(state.OvercapSegments);
                return;
            }

            var inward = segments
                .Where(segment => segment.Direction == HealthBarForecastGrowthDirection.InwardFromMaxHp)
                .OrderBy(segment => segment.LeftExclusiveZGroup)
                .ThenByDescending(segment => segment.Amount)
                .ThenBy(segment => segment.Order)
                .ToArray();
            var boundary = maxHp;
            foreach (var segment in inward)
                boundary = Math.Min(boundary, maxHp - Math.Min(segment.Amount, maxHp));

            var edge = Math.Clamp(healthBar._creature.CurrentHp, 0, maxHp);
            var index = 0;
            foreach (var segment in segments
                         .Where(segment => segment.Direction == HealthBarForecastGrowthDirection.OutwardFromCurrentHp)
                         .OrderBy(segment => segment.Order))
            {
                if (edge >= boundary)
                    break;
                var start = edge;
                edge = Math.Min(boundary, SaturatingAddNonNegative(edge, segment.Amount));
                Place(segment, start, edge);
            }

            foreach (var segment in inward)
                Place(segment, maxHp - Math.Min(segment.Amount, maxHp), maxHp);

            HideSegments(state.OvercapSegments, index);
            return;

            void Place(HealthBarForecastSegment segment, int start, int end)
            {
                EnsureSegmentCount(state.OvercapSegments, state.OvercapContainer, index + 1, state.OvercapTemplate);
                var node = state.OvercapSegments[index++];
                node.Visible = true;
                ApplyForecastSegmentAppearance(node, segment.Color, segment.OverlayMaterial,
                    segment.OverlaySelfModulate);
                node.OffsetLeft = Math.Max(0f, GetFgWidth(healthBar, start, visualDenom) - node.PatchMarginLeft);
                node.OffsetRight = GetFgWidth(healthBar, end, visualDenom) - maxWidth;
            }
        }

        private static HealthBarForecastSegment[] GetCustomSegments(Creature creature)
        {
            var ritsu = HealthBarForecastRegistry.GetSegments(creature);
            var imported = BaseLibHealthBarForecastBridge.GetImportedSegments(creature)
                .OrderBy(segment => segment.SequenceOrder)
                .Select(segment => new HealthBarForecastSegment(
                    segment.Amount, segment.Color, segment.Direction, segment.Order, segment.OverlayMaterial,
                    segment.OverlaySelfModulate, segment.LeftOriginLayout, segment.LeftExclusiveZGroup,
                    segment.AffectsHpLabel));

            return [.. ritsu.Select(entry => entry.Segment), .. imported];
        }

        private static void HideBaseLibForecastContainers(NHealthBar healthBar)
        {
            if (healthBar._poisonForeground?.GetParent() is not Control mask)
                return;

            HideBaseLibForecastContainer(mask.GetNodeOrNull<Control>("BaseLibForecastRightContainer"));
            HideBaseLibForecastContainer(mask.GetNodeOrNull<Control>("BaseLibForecastLeftContainer"));
            HideBaseLibForecastContainer(mask.GetNodeOrNull<Control>("BaseLibForecastOvercapContainer"));
        }

        private static void HideBaseLibForecastContainer(Control? container)
        {
            if (container == null)
                return;

            container.Visible = false;
        }

        private static void HideAllCustomSegments(NHealthBar healthBar)
        {
            var state = UiStates[healthBar];
            if (state == null)
                return;

            HideSegments(state.RightSegments);
            HideSegments(state.LeftSegments);
            HideSegments(state.OvercapSegments);
            state.OverlapLeftZ.Clear();
            state.LastRender = HealthBarForecastRenderResult.Empty;
        }

        private static bool EnsureUiState(NHealthBar healthBar)
        {
            if (UiStates[healthBar] != null)
                return true;

            if (healthBar._poisonForeground is not NinePatchRect poisonForeground)
                return false;

            if (healthBar._doomForeground is not NinePatchRect doomForeground)
                return false;

            if (poisonForeground.GetParent() is not Control mask)
                return false;

            var rightContainer = CreateContainer("RitsuForecastRightContainer");
            var leftContainer = CreateContainer("RitsuForecastLeftContainer");
            var overcapContainer = CreateContainer("RitsuForecastOvercapContainer");

            mask.AddChild(rightContainer);
            mask.AddChild(leftContainer);
            mask.AddChild(overcapContainer);

            var rightTemplate = CreateSegmentTemplate(poisonForeground, "RitsuForecastRightTemplate");
            var leftTemplate = CreateSegmentTemplate(doomForeground, "RitsuForecastLeftTemplate");
            var overcapTemplate = CreateSegmentTemplate(poisonForeground, "RitsuForecastOvercapTemplate");
            rightContainer.AddChild(rightTemplate);
            leftContainer.AddChild(leftTemplate);
            overcapContainer.AddChild(overcapTemplate);

            UiStates[healthBar] = new(
                rightContainer,
                leftContainer,
                overcapContainer,
                rightTemplate,
                leftTemplate,
                overcapTemplate,
                []);
            return true;
        }

        private static Control CreateContainer(string name)
        {
            var container = new Control
            {
                Name = name,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };

            container.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return container;
        }

        private static NinePatchRect CreateSegmentTemplate(NinePatchRect template, string name)
        {
            var duplicate = (NinePatchRect)template.Duplicate();
            duplicate.Name = name;
            duplicate.Visible = false;
            duplicate.Modulate = Colors.White;
            duplicate.SelfModulate = Colors.White;
            duplicate.Material = null;
            duplicate.ZIndex = 0;
            duplicate.MouseFilter = Control.MouseFilterEnum.Ignore;
            duplicate.OffsetLeft = 0f;
            duplicate.OffsetRight = 0f;
            return duplicate;
        }

        private static void EnsureOverlayOrder(NHealthBar healthBar, HealthBarForecastUiState state)
        {
            if (healthBar._poisonForeground is not { } poisonForeground ||
                healthBar._hpForeground is not { } hpForeground ||
                healthBar._doomForeground is not { } doomForeground ||
                poisonForeground.GetParent() is not Control mask)
                return;

            if (poisonForeground.GetIndex() < hpForeground.GetIndex())
                MoveChildAfter(mask, state.RightContainer, poisonForeground);
            else
                MoveChildBefore(mask, state.RightContainer, hpForeground);

            MoveChildBefore(mask, state.LeftContainer, doomForeground);
            var lastBand = new[]
                    { poisonForeground, hpForeground, doomForeground, state.RightContainer, state.LeftContainer }
                .MaxBy(control => control.GetIndex())!;
            MoveChildAfter(mask, state.OvercapContainer, lastBand);
        }

        private static void MoveChildAfter(Control parent, Control node, Control anchor)
        {
            if (node.GetParent() != parent || anchor.GetParent() != parent)
                return;

            var nodeIndex = node.GetIndex();
            var anchorIndex = anchor.GetIndex();
            var targetIndex = nodeIndex > anchorIndex ? anchorIndex + 1 : anchorIndex;
            if (nodeIndex != targetIndex)
                parent.MoveChild(node, targetIndex);
        }

        private static void MoveChildBefore(Control parent, Control node, Control anchor)
        {
            if (node.GetParent() != parent || anchor.GetParent() != parent)
                return;

            var nodeIndex = node.GetIndex();
            var anchorIndex = anchor.GetIndex();
            var targetIndex = nodeIndex > anchorIndex ? anchorIndex : Math.Max(0, anchorIndex - 1);
            if (nodeIndex != targetIndex)
                parent.MoveChild(node, targetIndex);
        }

        private static void EnsureSegmentCount(
            List<NinePatchRect> segments,
            Control container,
            int requiredCount,
            NinePatchRect template)
        {
            while (segments.Count < requiredCount)
            {
                var segment = (NinePatchRect)template.Duplicate();
                segment.Name = $"RitsuForecastSegment{segments.Count}";
                segment.Visible = false;
                container.AddChild(segment);
                segments.Add(segment);
            }
        }

        private static void HideSegments(IEnumerable<NinePatchRect> segments, int startIndex = 0)
        {
            var index = 0;
            foreach (var segment in segments)
            {
                if (index++ < startIndex)
                    continue;

                segment.Visible = false;
                segment.Material = null;
                segment.SelfModulate = Colors.White;
                segment.ZIndex = 0;
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Applies a segment's material and modulation color. The explicit
        ///         <paramref name="overlaySelfModulate" /> takes precedence over <paramref name="color" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         应用片段的材质和调制色。显式指定的 <paramref name="overlaySelfModulate" /> 优先于
        ///         <paramref name="color" />。
        ///     </para>
        /// </summary>
        private static void ApplyForecastSegmentAppearance(
            NinePatchRect node,
            Color color,
            Material? overlayMaterial,
            Color? overlaySelfModulate)
        {
            node.Material = overlayMaterial;
            node.SelfModulate = overlaySelfModulate ?? color;
        }

        private static float GetMaxFgWidth(NHealthBar healthBar)
        {
            var expectedMaxFgWidth = healthBar._expectedMaxFgWidth;
            return expectedMaxFgWidth > 0f
                ? expectedMaxFgWidth
                : healthBar._hpForegroundContainer.Size.X;
        }

        private static float GetFgWidth(NHealthBar healthBar, int amount, int visualDenom)
        {
            var creature = healthBar._creature;
            if (visualDenom <= 0 || amount <= 0)
                return 0f;

            var width = (float)amount / visualDenom * GetMaxFgWidth(healthBar);
            return Math.Max(width, creature.CurrentHp > 0 ? 12f : 0f);
        }

        private static Color DarkenForOutline(Color color)
        {
            return new(
                Math.Clamp(color.R * 0.3f, 0f, 1f),
                Math.Clamp(color.G * 0.3f, 0f, 1f),
                Math.Clamp(color.B * 0.3f, 0f, 1f));
        }

        private static LethalLabelStyle? ResolveLeftLethalStyle(
            int doomAmount,
            int remainingHp,
            IReadOnlyList<HealthBarForecastSegment> leftSegments,
            List<(HealthBarForecastSegment seg, int drawIndex)> overlapZ)
        {
            if (remainingHp <= 0)
                return null;

            LethalLabelStyle? overlapLethal = null;
            var hasOverlapLethal = false;
            var bestDrawIndex = int.MinValue;
            foreach (var (seg, drawIndex) in overlapZ)
            {
                if (seg.Amount < remainingHp)
                    continue;
                if (drawIndex < bestDrawIndex)
                    continue;
                bestDrawIndex = drawIndex;
                hasOverlapLethal = true;
                overlapLethal = seg.AffectsHpLabel ? new(seg.Color, DarkenForOutline(seg.Color)) : null;
            }

            if (hasOverlapLethal)
                return overlapLethal;

            List<LethalCandidate> candidates =
            [
                .. from segment in leftSegments
                where segment is
                {
                    Amount: > 0, Direction: HealthBarForecastGrowthDirection.FromLeft,
                    LeftOriginLayout: HealthBarForecastLeftOriginLayout.Chained,
                }
                select new LethalCandidate(
                    segment.Amount,
                    segment.AffectsHpLabel ? new(segment.Color, DarkenForOutline(segment.Color)) : null,
                    segment.Order),
            ];

            if (doomAmount > 0)
                candidates.Insert(0, new(doomAmount, DoomLethalStyle, 0));

            if (candidates.Count == 0)
                return null;

            var ordered = candidates.OrderBy(candidate => candidate.Order);

            var accumulated = 0;
            foreach (var candidate in ordered)
            {
                accumulated = Math.Min(remainingHp, SaturatingAddNonNegative(accumulated, candidate.Amount));
                if (accumulated >= remainingHp)
                    return candidate.Style;
            }

            return null;
        }

        private static int SaturatingAddNonNegative(int left, int right)
        {
            return (int)Math.Min(int.MaxValue, (long)Math.Max(0, left) + Math.Max(0, right));
        }

        private readonly record struct LethalLabelStyle(
            Color TextColor,
            Color OutlineColor);

        private readonly record struct LethalCandidate(
            int Amount,
            LethalLabelStyle? Style,
            int Order);

        private sealed class HealthBarForecastUiState(
            Control rightContainer,
            Control leftContainer,
            Control overcapContainer,
            NinePatchRect rightTemplate,
            NinePatchRect leftTemplate,
            NinePatchRect overcapTemplate,
            List<NinePatchRect> rightSegments)
        {
            public Control RightContainer { get; } = rightContainer;
            public Control LeftContainer { get; } = leftContainer;
            public Control OvercapContainer { get; } = overcapContainer;
            public NinePatchRect RightTemplate { get; } = rightTemplate;
            public NinePatchRect LeftTemplate { get; } = leftTemplate;
            public NinePatchRect OvercapTemplate { get; } = overcapTemplate;
            public List<NinePatchRect> RightSegments { get; } = rightSegments;
            public List<NinePatchRect> LeftSegments { get; } = [];
            public List<NinePatchRect> OvercapSegments { get; } = [];
            public List<(HealthBarForecastSegment seg, int drawIndex)> OverlapLeftZ { get; } = [];
            public HealthBarForecastRenderResult LastRender { get; set; } = HealthBarForecastRenderResult.Empty;
            public float? MiddlegroundTweenTarget { get; set; }
            public int MiddlegroundHpOnLastTween { get; set; } = -1;
            public int MiddlegroundMaxHpOnLastTween { get; set; } = -1;
        }

        private readonly record struct HealthBarForecastRenderResult(
            bool HasRightForecast,
            float RightForecastEdgeOffsetRight,
            LethalLabelStyle? LethalRightStyle,
            LethalLabelStyle? LethalLeftStyle,
            int RemainingHpAfterRight,
            bool PoisonLethal = false,
            bool ClearNativeLethalTint = false,
            bool DoomLethalAfterRight = false)
        {
            public static HealthBarForecastRenderResult Empty => new(false, 0f, null, null, 0);
        }
    }

    /// <summary>
    ///     <para xml:lang="en">
    ///         Runs visual extension, forecast, and post-forecast layout in a deterministic order. A reentrancy guard
    ///         prevents the extension's container resize from entering the refresh chain again.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         以确定顺序执行视觉扩展、预测和预测后的布局调整。重入守卫会阻止视觉扩展调整容器尺寸时再次进入
    ///         刷新调用链。
    ///     </para>
    /// </summary>
    internal static class NHealthBarOverlayRefreshChain
    {
        [field: ThreadStatic] public static bool IsRunning { get; private set; }

        public static void Run(NHealthBar healthBar)
        {
            if (IsRunning)
                return;

            IsRunning = true;
            try
            {
                NHealthBarGraftUiPatchHelper.RefreshGraftOverlay(healthBar);
                NHealthBarForecastPatchHelper.RefreshForegroundOverlay(healthBar);
                NHealthBarGraftUiPatchHelper.AfterForecastTouchup(healthBar);
            }
            finally
            {
                IsRunning = false;
            }
        }
    }

    internal static class BaseLibForecastRendererOwnershipPatch
    {
        private const string HarmonyId = $"{Const.ModId}.interop.health_bar_forecast";
        private static readonly Harmony Harmony = new(HarmonyId);

        // Target the rendering bodies. The short BaseLib postfixes may already be inlined into
        // Harmony's NHealthBar wrappers by the time all mods have loaded.
        internal static bool TryInstall(Assembly assembly)
        {
            var type = assembly.GetType("BaseLib.Patches.UI.HealthBarForecastPatch");
            if (type == null)
                return false;

            HarmonyInliningProtectionService.RegisterInternalOwner(HarmonyId);
            List<string> names = ["RefreshForegroundOverlay", "RefreshMiddlegroundOverlay", "RefreshTextOverlay"];
            var resizePostfix = AccessTools.DeclaredMethod(type,
                "SetHpBarContainerSizeWithOffsetsImmediatelyPostfix", [typeof(NHealthBar)]);
            if (resizePostfix != null)
                names.Add("SnapMiddlegroundToForecast");

            var prefix = typeof(BaseLibForecastRendererOwnershipPatch)
                .GetMethod(nameof(AllowBaseLibRendering), BindingFlags.NonPublic | BindingFlags.Static)!;
            foreach (var name in names)
            {
                var target = AccessTools.DeclaredMethod(type, name, [typeof(NHealthBar)]);
                if (target is not { IsStatic: true } || target.ReturnType != typeof(void))
                    return false;

                if (Harmony.GetPatchInfo(target)?.Prefixes.Any(p => p.PatchMethod == prefix) == true)
                    continue;

                PatchInliningGuard.Prepare(target);
                Harmony.Patch(target, new(prefix));
            }

            return true;
        }

        private static bool AllowBaseLibRendering()
        {
            return !BaseLibHealthBarForecastBridge.ShouldSuppressBaseLibRenderer();
        }
    }

    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal sealed class NHealthBarReadyForecastPatch : IPatchMethod
    {
        public static string PatchId => "health_bar_forecast_ready";
        public static string Description => "Health bar forecast overlay bootstrap";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NHealthBar), "_Ready")];
        }

        public static void Postfix(NHealthBar __instance)
        {
            BaseLibHealthBarForecastBridge.TryRegister();
            BaseLibVisualGraftBridge.TryRegisterPrimary();
        }
    }

    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal sealed class NHealthBarRefreshForegroundOrderedPatch : IPatchMethod
    {
        public static string PatchId => "health_bar_refresh_foreground_ordered";

        public static string Description =>
            "Run visual graft, forecast overlay, then graft touchup in a single deterministic order";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NHealthBar), "RefreshForeground")];
        }

        public static void Postfix(NHealthBar __instance)
        {
            NHealthBarOverlayRefreshChain.Run(__instance);
        }
    }

    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal sealed class NHealthBarContainerResizeForecastPatch : IPatchMethod
    {
        public static string PatchId => "health_bar_forecast_container_resize";

        public static string Description =>
            "Re-run health bar overlays after the bar container is resized so segment offsets track the new width";

        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NHealthBar), "SetHpBarContainerSizeWithOffsetsImmediately", true)];
        }

        public static void Postfix(NHealthBar __instance)
        {
            if (__instance._creature == null)
                return;

            if (NHealthBarOverlayRefreshChain.IsRunning)
                return;

            // Rebuild native poison and doom as well: resizing alone only resets the HP edge.
            __instance.RefreshForeground();
            NHealthBarForecastPatchHelper.SnapMiddlegroundToForecast(__instance);
            __instance.RefreshText();
        }
    }

    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal sealed class NHealthBarRefreshMiddlegroundForecastPatch : IPatchMethod
    {
        public static string PatchId => "health_bar_forecast_refresh_middleground";
        public static string Description => "Animate middleground for custom right-side forecasts";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NHealthBar), "RefreshMiddleground")];
        }

        public static void Postfix(NHealthBar __instance)
        {
            NHealthBarForecastPatchHelper.RefreshMiddlegroundOverlay(__instance);
        }
    }

    [HarmonyAfter(Const.BaseLibHarmonyId)]
    [HarmonyPriority(Priority.Last)]
    internal sealed class NHealthBarRefreshTextForecastPatch : IPatchMethod
    {
        public static string PatchId => "health_bar_forecast_refresh_text";
        public static string Description => "Tint health bar text for custom lethal forecasts";
        public static bool IsCritical => false;

        public static ModPatchTarget[] GetTargets()
        {
            return [new(typeof(NHealthBar), "RefreshText")];
        }

        public static void Postfix(NHealthBar __instance)
        {
            NHealthBarForecastPatchHelper.RefreshTextOverlay(__instance);
        }
    }
}
