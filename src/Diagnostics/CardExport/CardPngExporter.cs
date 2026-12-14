using System.Security.Cryptography;
using System.Text;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2RitsuLib.Utils;

namespace STS2RitsuLib.Diagnostics.CardExport
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Batch-exports registered cards to PNG files using offscreen <see cref="NCard" /> instances from the
    ///         card library without requiring an active run. Temporary capture nodes are always released after each
    ///         attempt, even when capture fails.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         通过离屏 <see cref="NCard" /> 实例批量将已注册卡牌导出为 PNG 文件；直接读取卡牌库模型，无需处于进行中的一局游戏。
    ///         每次捕获尝试结束后都会释放临时捕获节点，即使捕获失败亦然。
    ///     </para>
    /// </summary>
    public static class CardPngExporter
    {
        private const float HoverTipTargetWidth = 360f;
        private const float HoverTipVerticalGap = 5f;
        private const string HoverTipScenePath = "res://scenes/ui/hover_tip.tscn";
        private const string CardHoverTipScenePath = "res://scenes/ui/card_hover_tip.tscn";
        private const string HoverTipDebuffMaterialPath = "res://materials/ui/hover_tip_debuff.tres";

        private const int HoverRowColumnSeparation = 0;
        private const int RefCardHoverTipVerticalGap = 4;
        private const float CardHoverTipSceneCardScale = 0.75f;

        private const float CardExportHalfExtentX = 190f;

        private const float CardExportHalfExtentY = 240f;

        private const float ExportViewportFramePad = 6f;

        private const int FramesAfterHostAdded = 2;
        private const int FramesAfterSyncVisualApply = 2;
        private const int FramesAfterHoverColumnLayout = 2;
        private const int FramesAfterHoverResize = 2;
        private const int FramesAfterRenderOnce = 5;
        private const int FramesAfterSaveBeforeTeardown = 1;
        private const int FramesFlushBeforeSyncDispose = 1;
        private const int FramesAfterSyncTeardown = 2;

        private const int FramesBetweenCards = 1;
        private const int FramesBetweenVariants = 1;
        private const int FramesBeforeRetry = 8;
        private const int MaxCaptureAttemptsPerFile = 2;

        private const string CardScenePath = "res://scenes/cards/card.tscn";
        private static int _exportInProgress;

        /// <summary>
        ///     <para xml:lang="en">
        ///         Starts the requested batch PNG export on the main thread when no other card export is currently
        ///         running.
        ///     </para>
        ///     <para xml:lang="zh-CN">在没有其他卡牌导出任务运行时，在主线程上启动请求的批量 PNG 导出。</para>
        /// </summary>
        /// <param name="request">
        ///     <para xml:lang="en">
        ///         The export configuration specifying output directory, scale, capture mode, and filtering options.
        ///     </para>
        ///     <para xml:lang="zh-CN">指定输出目录、缩放比例、捕获模式和筛选条件的导出配置。</para>
        /// </param>
        /// <param name="issuingPlayer">
        ///     <para xml:lang="en">
        ///         Optional player context from the caller; currently unused because cards are exported directly from
        ///         the card library.
        ///     </para>
        ///     <para xml:lang="zh-CN">来自调用方的可选玩家上下文；由于卡牌直接从卡牌库导出，当前未使用该参数。</para>
        /// </param>
        /// <param name="log">
        ///     <para xml:lang="en">Optional callback receiving progress, completion, and error messages.</para>
        ///     <para xml:lang="zh-CN">用于接收进度、完成状态和错误消息的可选回调。</para>
        /// </param>
        public static void BeginExport(CardPngExportRequest request, Player? issuingPlayer, Action<string>? log = null)
        {
            if (NGame.Instance == null)
            {
                log?.Invoke("Cannot export: the game is not loaded yet.");
                return;
            }

            if (Interlocked.CompareExchange(ref _exportInProgress, 1, 0) != 0)
            {
                log?.Invoke("Cannot export: another card PNG export is already running.");
                return;
            }

            var req = request;
            var player = issuingPlayer;
            var lg = log;
            try
            {
                Callable.From(() => RunExportOnMainThreadEntry(req, player, lg)).CallDeferred();
            }
            catch
            {
                Volatile.Write(ref _exportInProgress, 0);
                throw;
            }
        }

        private static async void RunExportOnMainThreadEntry(CardPngExportRequest request, Player? issuingPlayer,
            Action<string>? log)
        {
            try
            {
                await RunExportAsync(request, issuingPlayer, log);
            }
            catch (Exception ex)
            {
                log?.Invoke($"Export stopped: {ex.Message}");
                GD.PushError($"Card PNG export: {ex}");
            }
            finally
            {
                Volatile.Write(ref _exportInProgress, 0);
            }
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Checks whether the game is loaded and offscreen card preview nodes can be instantiated in the
        ///         current session.
        ///     </para>
        ///     <para xml:lang="zh-CN">检查游戏是否已加载，以及当前会话是否支持实例化离屏卡牌预览节点。</para>
        /// </summary>
        /// <param name="error">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="false" />, receives a user-facing explanation of why export
        ///         is unavailable; otherwise, an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="false" /> 时，接收说明无法导出原因的提示文本；否则为空字符串。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the export environment is ready; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果导出环境已就绪，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryValidateExportEnvironment(out string error)
        {
            if (NGame.Instance == null)
            {
                error = "Game is not ready. Open the main menu or enter a run, then try again.";
                return false;
            }

            if (TestMode.IsOn)
            {
                error = "Card preview cannot be created in this session.";
                return false;
            }

            error = "";
            return true;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Provides the backward-compatible validation entry point. It always sets <paramref name="runState" />
        ///         and <paramref name="player" /> to <see langword="null" />; new code should call
        ///         <see cref="TryValidateExportEnvironment" /> instead.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         提供向后兼容的验证入口。它始终将 <paramref name="runState" /> 和 <paramref name="player" /> 设为
        ///         <see langword="null" />；新代码应改用 <see cref="TryValidateExportEnvironment" />。
        ///     </para>
        /// </summary>
        /// <param name="_">
        ///     <para xml:lang="en">Ignored legacy player argument retained for compatibility.</para>
        ///     <para xml:lang="zh-CN">为保持兼容性而保留的旧版玩家参数，始终被忽略。</para>
        /// </param>
        /// <param name="runState">
        ///     <para xml:lang="en">
        ///         Always set to <see langword="null" /> because card export does not require an active run.
        ///     </para>
        ///     <para xml:lang="zh-CN">始终设为 <see langword="null" />，因为卡牌导出不依赖进行中的一局游戏。</para>
        /// </param>
        /// <param name="player">
        ///     <para xml:lang="en">
        ///         Always set to <see langword="null" /> because card export does not require an active player.
        ///     </para>
        ///     <para xml:lang="zh-CN">始终设为 <see langword="null" />，因为卡牌导出不依赖活动玩家。</para>
        /// </param>
        /// <param name="error">
        ///     <para xml:lang="en">
        ///         When this method returns <see langword="false" />, receives a user-facing explanation of why export
        ///         is unavailable; otherwise, an empty string.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         当此方法返回 <see langword="false" /> 时，接收说明无法导出原因的提示文本；否则为空字符串。
        ///     </para>
        /// </param>
        /// <returns>
        ///     <para xml:lang="en">
        ///         <see langword="true" /> if the export environment is ready; otherwise, <see langword="false" />.
        ///     </para>
        ///     <para xml:lang="zh-CN">如果导出环境已就绪，则为 <see langword="true" />；否则为 <see langword="false" />。</para>
        /// </returns>
        public static bool TryResolveContext(Player? _, out RunState? runState, out Player? player, out string error)
        {
            runState = null;
            player = null;
            return TryValidateExportEnvironment(out error);
        }

        private static async Task RunExportAsync(CardPngExportRequest request, Player? _, Action<string>? log)
        {
            if (!TryValidateExportEnvironment(out var err))
            {
                log?.Invoke(err);
                return;
            }

            if (string.IsNullOrWhiteSpace(request.OutputDirectory))
            {
                log?.Invoke("Cannot export: choose an output folder.");
                return;
            }

            if (!float.IsFinite(request.Scale))
            {
                log?.Invoke("Cannot export: scale must be a finite number.");
                return;
            }

            if (!Enum.IsDefined(request.CaptureMode))
            {
                log?.Invoke($"Cannot export: capture mode '{request.CaptureMode}' is not supported.");
                return;
            }

            var scale = Mathf.Max(0.25f, request.Scale);
            var outDir = ProjectSettings.GlobalizePath(request.OutputDirectory.Trim());
            try
            {
                Directory.CreateDirectory(outDir);
            }
            catch (Exception ex)
            {
                log?.Invoke($"Could not create output folder: {ex.Message}");
                return;
            }

            var tree = NGame.Instance!.GetTree();
            if (tree == null)
            {
                log?.Invoke("Scene tree is not available.");
                return;
            }

            var idFilter = string.IsNullOrWhiteSpace(request.IdFilterSubstring)
                ? null
                : request.IdFilterSubstring.Trim();
            var candidateCards = ModelDb.AllCards
                .Where(c => c is not DeprecatedCard)
                .Where(c => request.IncludeCardsHiddenFromLibrary || c.ShouldShowInCardLibrary)
                .OrderBy(c => c.Id.Entry, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var cards = candidateCards
                .Where(c => idFilter == null ||
                            c.Id.Entry.Contains(idFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var fileStems = BuildSafeFileStemLookup(
                candidateCards,
                card => card.Id.Entry,
                card => card.TitleLocString.Exists() ? card.Title : "",
                request.UseLocalizedFileNames,
                "card");

            var totalSteps = CountTotalExportSteps(cards, request);
            CardPngExportProgressOverlay? progressUi = null;
            try
            {
                progressUi = CardPngExportProgressOverlay.Attach(NGame.Instance, totalSteps);
                progressUi.SetProgress(0, null);
                await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(tree, progressUi);

                var exportedBase = 0;
                var savedFiles = 0;
                var failures = 0;
                var stepIndex = 0;

                foreach (var canonical in cards.TakeWhile(canonical =>
                             request.MaxBaseCards <= 0 || exportedBase < request.MaxBaseCards))
                {
                    try
                    {
                        progressUi.SetProgress(stepIndex, canonical.Id.Entry);

                        var fileStem = fileStems[canonical.Id.Entry];
                        var baseName = fileStem + "_base.png";
                        var basePath = Path.Combine(outDir, baseName);
                        if (await TryCaptureWithRetriesAsync(tree, canonical, basePath, request, scale, log, baseName))
                        {
                            savedFiles++;
                            log?.Invoke($"Saved {baseName}");
                        }
                        else
                        {
                            failures++;
                            log?.Invoke(
                                $"Could not save {baseName} after {MaxCaptureAttemptsPerFile} attempts.");
                        }

                        exportedBase++;
                        stepIndex++;
                        progressUi.SetProgress(stepIndex, canonical.Id.Entry);

                        if (request.IncludeUpgradedVariants && canonical.IsUpgradable)
                        {
                            await WaitMainThreadFrames(tree, FramesBetweenVariants);

                            var upgraded = canonical.ToMutable();
                            upgraded.UpgradeInternal();
                            var upName = fileStem + "_upgraded.png";
                            var upPath = Path.Combine(outDir, upName);
                            progressUi.SetProgress(stepIndex, $"{canonical.Id.Entry} (upgraded)");
                            if (await TryCaptureWithRetriesAsync(tree, upgraded, upPath, request, scale, log, upName))
                            {
                                savedFiles++;
                                log?.Invoke($"Saved {upName}");
                            }
                            else
                            {
                                failures++;
                                log?.Invoke(
                                    $"Could not save {upName} after {MaxCaptureAttemptsPerFile} attempts.");
                            }

                            stepIndex++;
                            progressUi.SetProgress(stepIndex, canonical.Id.Entry);
                        }
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        log?.Invoke($"{canonical.Id.Entry}: {ex.Message}");
                    }

                    await WaitMainThreadFrames(tree, FramesBetweenCards);
                }

                progressUi.SetProgress(totalSteps, null);
                await RitsuGodotAwaitSafety.AwaitProcessFrameAsync(tree, progressUi);

                log?.Invoke(
                    $"Finished. {savedFiles} file(s) saved, {failures} failed. Base cards: {exportedBase}. Output: {outDir}");
            }
            finally
            {
                progressUi?.Detach();
            }
        }

        private static int CountTotalExportSteps(IReadOnlyList<CardModel> cards, CardPngExportRequest request)
        {
            var steps = 0;
            var baseCount = 0;
            foreach (var c in cards)
            {
                if (request.MaxBaseCards > 0 && baseCount >= request.MaxBaseCards)
                    break;
                steps++;
                baseCount++;
                if (request.IncludeUpgradedVariants && c.IsUpgradable)
                    steps++;
            }

            return Math.Max(1, steps);
        }

        private static async Task WaitMainThreadFrames(SceneTree tree, int count)
        {
            await RitsuGodotAwaitSafety.AwaitProcessFramesAsync(tree, count);
        }

        private static async Task<bool> TryCaptureWithRetriesAsync(SceneTree tree, CardModel card, string absolutePath,
            CardPngExportRequest request, float scale, Action<string>? log, string fileLabel)
        {
            for (var attempt = 1; attempt <= MaxCaptureAttemptsPerFile; attempt++)
            {
                var prefix = $"[{attempt}/{MaxCaptureAttemptsPerFile}] ";
                if (await TryCaptureAsync(tree, card, absolutePath, request, scale, log, prefix, fileLabel))
                    return true;
                if (attempt >= MaxCaptureAttemptsPerFile)
                    break;
                log?.Invoke(
                    $"{prefix}Capture failed for {fileLabel}; waiting {FramesBeforeRetry} frames before retry.");
                await WaitMainThreadFrames(tree, FramesBeforeRetry);
            }

            return false;
        }

        private static async Task<bool> TryCaptureAsync(SceneTree tree, CardModel card, string absolutePath,
            CardPngExportRequest request, float scale, Action<string>? log, string? logLinePrefix, string logFileTag)
        {
            var host = new Control { Name = "RitsuCardPngExportHost", Position = new(-5000, -5000) };
            var ok = false;
            try
            {
                var viewportBuilt = BuildCaptureViewport(card, request, scale);
                host.AddChild(viewportBuilt.Viewport);
                NGame.Instance!.AddChild(host);

                await WaitMainThreadFrames(tree, FramesAfterHostAdded);

                if (GodotObject.IsInstanceValid(host))
                    ApplyAllExportCardVisuals(viewportBuilt);

                await WaitMainThreadFrames(tree, FramesAfterSyncVisualApply);

                if (viewportBuilt.HoverRow != null && GodotObject.IsInstanceValid(viewportBuilt.HoverRow))
                {
                    var row = viewportBuilt.HoverRow;
                    if (GodotObject.IsInstanceValid(row))
                        row.QueueSort();
                }

                await WaitMainThreadFrames(tree, FramesAfterHoverColumnLayout);

                if (viewportBuilt.HoverRow != null && GodotObject.IsInstanceValid(viewportBuilt.HoverRow))
                    ResizeViewportToHoverRow(viewportBuilt);

                await WaitMainThreadFrames(tree, FramesAfterHoverResize);

                if (GodotObject.IsInstanceValid(viewportBuilt.Viewport))
                {
                    viewportBuilt.Viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                    await WaitMainThreadFrames(tree, FramesAfterRenderOnce);

                    if (GodotObject.IsInstanceValid(viewportBuilt.Viewport))
                    {
                        var tex = viewportBuilt.Viewport.GetTexture();
                        if (tex != null)
                        {
                            using var imageFromTex = tex.GetImage();
                            if (imageFromTex != null)
                            {
                                using var image = imageFromTex.Duplicate() as Image;
                                if (image != null)
                                {
                                    var saveErr = image.SavePng(absolutePath);
                                    ok = saveErr == Error.Ok;
                                    if (ok)
                                        await WaitMainThreadFrames(tree, FramesAfterSaveBeforeTeardown);
                                    else
                                        log?.Invoke(
                                            $"{logLinePrefix}{logFileTag}: SavePng failed ({saveErr}, code {(int)saveErr}).");
                                }
                                else
                                {
                                    log?.Invoke($"{logLinePrefix}{logFileTag}: duplicate image was null.");
                                }
                            }
                            else
                            {
                                log?.Invoke($"{logLinePrefix}{logFileTag}: viewport image was null.");
                            }
                        }
                        else
                        {
                            log?.Invoke($"{logLinePrefix}{logFileTag}: viewport texture was null.");
                        }
                    }
                    else
                    {
                        log?.Invoke(
                            $"{logLinePrefix}{logFileTag}: viewport became invalid before reading pixels.");
                    }
                }
                else
                {
                    log?.Invoke($"{logLinePrefix}{logFileTag}: viewport was freed before capture.");
                }
            }
            catch (Exception ex)
            {
                log?.Invoke($"{logLinePrefix}{logFileTag}: {ex.Message}");
                ok = false;
            }
            finally
            {
                try
                {
                    await WaitMainThreadFrames(tree, FramesFlushBeforeSyncDispose);
                }
                finally
                {
                    if (GodotObject.IsInstanceValid(host))
                        DisposeExportHost(host);
                }

                await WaitMainThreadFrames(tree, FramesAfterSyncTeardown);
            }

            return ok;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Frees a capture subtree built exclusively from non-pooled <see cref="NCard" /> instances. Export
        ///         never uses <see cref="NCard.Create" /> or <c>NodePool</c>, so teardown cannot race the in-game card
        ///         pool.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         释放仅由非池化 <see cref="NCard" /> 实例构成的捕获子树。导出从不使用 <see cref="NCard.Create" /> 或
        ///         <c>NodePool</c>，因此拆卸不会与游戏内卡牌池发生竞争。
        ///     </para>
        /// </summary>
        private static void DisposeExportHost(Control host)
        {
            if (!GodotObject.IsInstanceValid(host))
                return;

            host.GetParent()?.RemoveChildSafely(host);

            var postOrder = new List<Node>();

            CollectPostOrder(host);

            foreach (var node in postOrder.Where(GodotObject.IsInstanceValid))
            {
                if (node is NCard nCard)
                {
                    nCard.QueueFreeSafelyNoPool();
                    continue;
                }

                node.QueueFreeSafelyNoPool();
            }

            return;

            void CollectPostOrder(Node n)
            {
                foreach (var c in n.GetChildren())
                    CollectPostOrder(c);
                postOrder.Add(n);
            }
        }

        private static Vector2 CardExportContentMinInNCardLocal()
        {
            return new(-CardExportHalfExtentX, -CardExportHalfExtentY);
        }

        private static Vector2I ComputePaddedCardViewportSize(float scale)
        {
            var w = Mathf.CeilToInt(2f * CardExportHalfExtentX * scale);
            var h = Mathf.CeilToInt(2f * CardExportHalfExtentY * scale);
            return new(w, h);
        }

        private static int ComputeHoverRowCardSlotWidth(float scale)
        {
            return Mathf.CeilToInt(2f * CardExportHalfExtentX * scale);
        }

        private static void ApplyAllExportCardVisuals(BuiltCaptureViewport built)
        {
            if (built.MainCard != null && GodotObject.IsInstanceValid(built.MainCard))
                RefreshMainExportCardVisuals(built.MainCard);
            foreach (var n in built.RefHoverTipCards.Where(GodotObject.IsInstanceValid))
                ApplyCardLibraryStyleExportVisuals(n, PileType.Deck);
        }

        private static void ResizeViewportToHoverRow(BuiltCaptureViewport built)
        {
            var row = built.HoverRow;
            if (row == null || !GodotObject.IsInstanceValid(row))
                return;
            if (!GodotObject.IsInstanceValid(built.Viewport) || !GodotObject.IsInstanceValid(built.Root))
                return;

            var f = Mathf.RoundToInt(ExportViewportFramePad);
            var sz = row.GetCombinedMinimumSize();
            var w = Mathf.CeilToInt(f * 2 + sz.X);
            var h = Mathf.CeilToInt(f * 2 + sz.Y);
            built.Viewport.Size = new(w, h);
            built.Root.CustomMinimumSize = new(w, h);
            built.Root.Size = new(w, h);
        }

        private static BuiltCaptureViewport BuildCaptureViewport(CardModel card, CardPngExportRequest request,
            float scale)
        {
            var (cardW, cardH) = ComputePaddedCardViewportSize(scale);
            var refHoverNcArds = new List<NCard>();

            var vp = new SubViewport
            {
                TransparentBg = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };

            var root = new Control { Name = "CardExportRoot" };

            if (request.CaptureMode == CardPngExportCaptureMode.CardOnly)
            {
                var frame = Mathf.RoundToInt(ExportViewportFramePad);
                var vpW = cardW + frame * 2;
                var vpH = cardH + frame * 2;
                vp.Size = new(vpW, vpH);
                root.CustomMinimumSize = new(vpW, vpH);
                root.Size = new(vpW, vpH);

                var nCard = CreateAndLayoutCard(card, scale, new(frame, frame));
                root.AddChild(nCard);

                vp.AddChild(root);

                return new()
                {
                    Viewport = vp,
                    Root = root,
                    Background = null,
                    HoverRow = null,
                    MainCard = nCard,
                    RefHoverTipCards = refHoverNcArds,
                    CardWidth = cardW,
                    CardHeight = cardH,
                };
            }

            {
                var frame = Mathf.RoundToInt(ExportViewportFramePad);
                var cardSlotW = ComputeHoverRowCardSlotWidth(scale);
                var initialW = cardSlotW + 800;
                var initialH = cardH + frame * 2 + 120;
                vp.Size = new(initialW, initialH);
                root.CustomMinimumSize = new(initialW, initialH);
                root.Size = new(initialW, initialH);

                var row = new HBoxContainer
                {
                    Position = new(frame, frame),
                    Name = "HoverRow",
                };
                row.AddThemeConstantOverride("separation", HoverRowColumnSeparation);
                root.AddChild(row);

                var refCardsColumn = new VBoxContainer { Name = "RefCardHoverTipsColumn" };
                refCardsColumn.AddThemeConstantOverride("separation", RefCardHoverTipVerticalGap);
                row.AddChild(refCardsColumn);

                var cardSlot = new Control
                {
                    CustomMinimumSize = new(cardSlotW, cardH),
                    Name = "CardSlot",
                };
                row.AddChild(cardSlot);
                var nCard = CreateAndLayoutCard(card, scale, Vector2.Zero);
                cardSlot.AddChild(nCard);

                var textTipsColumn = new VBoxContainer { Name = "TextTipsColumn" };
                textTipsColumn.AddThemeConstantOverride("separation", Mathf.RoundToInt(HoverTipVerticalGap));
                row.AddChild(textTipsColumn);

                PopulateHoverLayouts(refCardsColumn, textTipsColumn, card, refHoverNcArds);

                vp.AddChild(root);

                return new()
                {
                    Viewport = vp,
                    Root = root,
                    Background = null,
                    HoverRow = row,
                    MainCard = nCard,
                    RefHoverTipCards = refHoverNcArds,
                    CardWidth = cardW,
                    CardHeight = cardH,
                };
            }
        }

        private static NCard CreateAndLayoutCard(CardModel card, float scale, Vector2 captureTopLeftInParent)
        {
            var nCard = InstantiateExportNCard(card);
            nCard.Scale = Vector2.One * scale;
            var minLocal = CardExportContentMinInNCardLocal();
            nCard.Position = new(
                Mathf.Round(captureTopLeftInParent.X - minLocal.X * scale),
                Mathf.Round(captureTopLeftInParent.Y - minLocal.Y * scale));
            return nCard;
        }

        /// <summary>
        ///     <para xml:lang="en">
        ///         Instantiates <c>card.tscn</c> without <see cref="NCard.Create" />, so export never competes with the
        ///         shared <c>NodePool</c>.
        ///     </para>
        ///     <para xml:lang="zh-CN">
        ///         不通过 <see cref="NCard.Create" /> 实例化 <c>card.tscn</c>，因此导出绝不会与共享 <c>NodePool</c> 竞争。
        ///     </para>
        /// </summary>
        private static NCard InstantiateExportNCard(CardModel card)
        {
            if (TestMode.IsOn)
                throw new InvalidOperationException("NCard export is unavailable in TestMode.");

            var nCard = PreloadManager.Cache.GetScene(CardScenePath)
                .Instantiate<NCard>();
            nCard.OnInstantiated();
            nCard.Model = card;
            nCard.Visibility = ModelVisibility.Visible;
            return nCard;
        }

        /// <summary>
        ///     <para xml:lang="en">Refreshes card visuals after the <see cref="NCard" /> enters the scene tree.</para>
        ///     <para xml:lang="zh-CN">在 <see cref="NCard" /> 进入场景树后刷新其视觉效果。</para>
        /// </summary>
        private static void RefreshMainExportCardVisuals(NCard nCard)
        {
            ApplyCardLibraryStyleExportVisuals(nCard, PileType.None);
        }

        private static void ApplyCardLibraryStyleExportVisuals(NCard nCard, PileType pileType)
        {
            nCard.UpdateVisuals(pileType, CardPreviewMode.Normal);
            if (nCard.Model is { IsUpgraded: true })
                nCard.ShowUpgradePreview();
        }

        private static void PopulateHoverLayouts(VBoxContainer refCardsColumn, VBoxContainer textTipsColumn,
            CardModel card, List<NCard> refHoverTipCardNodes)
        {
            foreach (var tip in IHoverTip.RemoveDupes(card.HoverTips))
                switch (tip)
                {
                    case HoverTip hoverTip:
                        AddTextHoverRow(textTipsColumn, hoverTip);
                        break;
                    case CardHoverTip refTip:
                        AddGameCardHoverTip(refCardsColumn, refTip, refHoverTipCardNodes);
                        break;
                }
        }

        private static void AddTextHoverRow(VBoxContainer column, HoverTip hoverTip)
        {
            var control = PreloadManager.Cache.GetScene(HoverTipScenePath)
                .Instantiate<Control>();
            column.AddChild(control);

            var title = control.GetNode<MegaLabel>("%Title");
            if (hoverTip.Title == null)
                title.Visible = false;
            else
                title.SetTextAutoSize(hoverTip.Title);

            var desc = control.GetNode<MegaRichTextLabel>("%Description");
            desc.Text = hoverTip.Description;
            desc.AutowrapMode = hoverTip.ShouldOverrideTextOverflow
                ? TextServer.AutowrapMode.Off
                : TextServer.AutowrapMode.WordSmart;

            control.GetNode<TextureRect>("%Icon").Texture = hoverTip.Icon;
            if (hoverTip.IsDebuff)
                control.GetNode<CanvasItem>("%Bg").Material =
                    PreloadManager.Cache.GetMaterial(HoverTipDebuffMaterialPath);

            control.CustomMinimumSize = new(HoverTipTargetWidth, 0f);
            control.ResetSize();
        }

        /// <summary>
        ///     <para xml:lang="en">Adds a referenced-card hover column matching the in-game card tooltip.</para>
        ///     <para xml:lang="zh-CN">添加与游戏内卡牌悬停提示一致的引用卡牌悬停列。</para>
        /// </summary>
        private static void AddGameCardHoverTip(VBoxContainer refCardsColumn, CardHoverTip refTip,
            List<NCard> refHoverTipCardNodes)
        {
            var control = PreloadManager.Cache.GetScene(CardHoverTipScenePath).Instantiate<Control>();
            refCardsColumn.AddChild(control);

            var padded = ComputePaddedCardViewportSize(CardHoverTipSceneCardScale);
            control.CustomMinimumSize = new(padded.X, padded.Y);
            control.ResetSize();

            var node = control.GetNode<NCard>("%Card");
            node.Model = refTip.Card;
            node.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
            node.Scale = Vector2.One * CardHoverTipSceneCardScale;
            var minLocal = CardExportContentMinInNCardLocal();
            node.Position = new(
                Mathf.Round(-minLocal.X * CardHoverTipSceneCardScale),
                Mathf.Round(-minLocal.Y * CardHoverTipSceneCardScale));
            refHoverTipCardNodes.Add(node);
        }

        internal static string BuildSafeFileStem(string entry, string fallback)
        {
            var sanitized = Path.GetInvalidFileNameChars()
                .Aggregate(entry, (current, character) => current.Replace(character, '_'))
                .TrimEnd(' ', '.');
            if (string.IsNullOrEmpty(sanitized))
                sanitized = fallback;
            if (string.Equals(sanitized, entry, StringComparison.Ordinal))
                return sanitized;

            var digest = BuildStableDigest(entry);
            return $"{sanitized}-{digest}";
        }

        internal static IReadOnlyDictionary<string, string> BuildSafeFileStemLookup<T>(
            IReadOnlyList<T> models,
            Func<T, string> getEntry,
            Func<T, string> getLocalizedTitle,
            bool useLocalizedFileNames,
            string fallback)
        {
            var entries = models
                .Select(model =>
                {
                    var entry = getEntry(model);
                    var title = entry;
                    try
                    {
                        if (useLocalizedFileNames)
                            title = getLocalizedTitle(model);
                    }
                    catch (Exception ex) when (RitsuLibExceptionPolicy.IsRecoverable(ex))
                    {
                        title = entry;
                    }

                    var source = string.IsNullOrWhiteSpace(title) ? entry : title.Trim();
                    return (Entry: entry, Stem: BuildSafeFileStem(source, fallback));
                })
                .ToArray();
            var duplicateStems = entries
                .GroupBy(value => value.Stem, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return entries.ToDictionary(
                value => value.Entry,
                value => duplicateStems.Contains(value.Stem)
                    ? $"{value.Stem}-{BuildStableDigest(value.Entry)}"
                    : value.Stem,
                StringComparer.Ordinal);
        }

        private static string BuildStableDigest(string value)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..12]
                .ToLowerInvariant();
        }

        private sealed class BuiltCaptureViewport
        {
            public required SubViewport Viewport { get; init; }
            public required Control Root { get; init; }
            public ColorRect? Background { get; init; }
            public HBoxContainer? HoverRow { get; init; }
            public NCard? MainCard { get; init; }
            public required List<NCard> RefHoverTipCards { get; init; }
            public int CardWidth { get; init; }
            public int CardHeight { get; init; }
        }
    }
}
