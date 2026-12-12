namespace STS2RitsuLib.Ui
{
    /// <summary>
    ///     <para xml:lang="en">
    ///         Defines standardized Godot <c>CanvasLayer.Layer</c> z-order bands so game UI, mod HUDs, workspaces,
    ///         modals, dialogs, popups, toasts, and tooltips stack predictably without colliding.
    ///     </para>
    ///     <para xml:lang="zh-CN">
    ///         定义标准化的 Godot <c>CanvasLayer.Layer</c> 层级区间，使游戏原生界面、模组 HUD、工作区、
    ///         模态框、对话框、弹出菜单、浮动通知与提示卡能够按预期有序叠放而互不遮挡。
    ///     </para>
    /// </summary>
    public static class RitsuUiLayer
    {
        /// <summary>
        ///     <para xml:lang="en">Below the game root canvas (<c>-10</c>).</para>
        ///     <para xml:lang="zh-CN">位于游戏根画布之下（<c>-10</c>）。</para>
        /// </summary>
        public const int BehindGame = -10;

        /// <summary>
        ///     <para xml:lang="en">Default game root canvas layer (<c>0</c>).</para>
        ///     <para xml:lang="zh-CN">默认游戏根画布层（<c>0</c>）。</para>
        /// </summary>
        public const int GameRoot = 0;

        /// <summary>
        ///     <para xml:lang="en">In-combat HUD overlays just above the combat scene (<c>4</c>).</para>
        ///     <para xml:lang="zh-CN">紧邻战斗场景之上的战斗 HUD 叠层（<c>4</c>）。</para>
        /// </summary>
        public const int CombatHud = 4;

        /// <summary>
        ///     <para xml:lang="en">Reference band for the native developer console (<c>10</c>).</para>
        ///     <para xml:lang="zh-CN">原版开发者控制台所在的参考层级（<c>10</c>）。</para>
        /// </summary>
        public const int NativeDevConsole = 10;

        /// <summary>
        ///     <para xml:lang="en">Combat-scoped floating overlays and tool windows (<c>20</c>).</para>
        ///     <para xml:lang="zh-CN">战斗作用域的浮动叠层与工具窗口（<c>20</c>）。</para>
        /// </summary>
        public const int CombatOverlay = 20;

        /// <summary>
        ///     <para xml:lang="en">Persistent run-wide or cross-screen mod HUD panels (<c>30</c>).</para>
        ///     <para xml:lang="zh-CN">跨房间或常驻型模组 HUD 面板（<c>30</c>）。</para>
        /// </summary>
        public const int PersistentHud = 30;

        /// <summary>
        ///     <para xml:lang="en">Mod overlays that remain visible above capstone/map screens (<c>60</c>).</para>
        ///     <para xml:lang="zh-CN">在原生顶层界面或地图界面之上仍保持可见的模组叠层（<c>60</c>）。</para>
        /// </summary>
        public const int AboveCapstone = 60;

        /// <summary>
        ///     <para xml:lang="en">Full-window mod workspaces positioned below RitsuLib Mod Settings (<c>80</c>).</para>
        ///     <para xml:lang="zh-CN">位于 RitsuLib 模组设置工作区之下的大型模组工作区（<c>80</c>）。</para>
        /// </summary>
        public const int ModWorkspace = 80;

        /// <summary>
        ///     <para xml:lang="en">RitsuLib primary workspace band for Mod Settings and Developer Tools (<c>100</c>).</para>
        ///     <para xml:lang="zh-CN">RitsuLib 模组设置与开发者工具的主工作区层级（<c>100</c>）。</para>
        /// </summary>
        public const int Workspace = 100;

        /// <summary>
        ///     <para xml:lang="en">Base band for modal dialogs (<c>120</c>; nested modals cap at <see cref="MaxModal" />).</para>
        ///     <para xml:lang="zh-CN">模态对话框基础层级（<c>120</c>；嵌套模态上限为 <see cref="MaxModal" />）。</para>
        /// </summary>
        public const int Modal = 120;

        /// <summary>
        ///     <para xml:lang="en">Maximum layer reserved for nested modals, strictly below <see cref="BlockingProgress" /> (<c>127</c>).</para>
        ///     <para xml:lang="zh-CN">嵌套模态对话框的最高层级，严格低于 <see cref="BlockingProgress" />（<c>127</c>）。</para>
        /// </summary>
        public const int MaxModal = 127;

        /// <summary>
        ///     <para xml:lang="en">Blocking progress overlays (<c>128</c>).</para>
        ///     <para xml:lang="zh-CN">阻塞式进度遮罩层（<c>128</c>）。</para>
        /// </summary>
        public const int BlockingProgress = 128;

        /// <summary>
        ///     <para xml:lang="en">High-priority dialogs such as file pickers (<c>132</c>).</para>
        ///     <para xml:lang="zh-CN">高优先级对话框，如文件选择器（<c>132</c>）。</para>
        /// </summary>
        public const int Dialog = 132;

        /// <summary>
        ///     <para xml:lang="en">Transient dropdowns, context menus, and popovers (<c>148</c>).</para>
        ///     <para xml:lang="zh-CN">瞬态下拉列表、右键菜单与弹出面板（<c>148</c>）。</para>
        /// </summary>
        public const int Popup = 148;

        /// <summary>
        ///     <para xml:lang="en">Global toast notification overlay (<c>160</c>).</para>
        ///     <para xml:lang="zh-CN">全局浮动通知层（<c>160</c>）。</para>
        /// </summary>
        public const int Toast = 160;

        /// <summary>
        ///     <para xml:lang="en">Rich custom tooltips above toasts and popups (<c>180</c>).</para>
        ///     <para xml:lang="zh-CN">位于通知与弹出菜单之上的富文本提示层（<c>180</c>）。</para>
        /// </summary>
        public const int Tooltip = 180;

        /// <summary>
        ///     <para xml:lang="en">Topmost diagnostics and UI inspectors (<c>200</c>).</para>
        ///     <para xml:lang="zh-CN">最顶层诊断与界面检查器层（<c>200</c>）。</para>
        /// </summary>
        public const int TopmostInspector = 200;
    }
}
