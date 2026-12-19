---
title: "文档总览"
description: "RitsuLib 专题指南与公开 API 参考导航。"
---

# 文档总览

如果是首次创建《杀戮尖塔 2》模组，建议从 [快速入门](/zh-cn/guide/getting-started) 开始；也可以按当前正在开发的功能直接查阅对应专题。

## 入门与核心

- [快速入门](/zh-cn/guide/getting-started) — 项目配置、程序集引用与最小 `[ModInitializer]` 示例。
- [框架架构与术语](/zh-cn/guide/framework-design) — 运行时分层、注册冻结时机与核心术语说明。
- [诊断与版本兼容](/zh-cn/guide/diagnostics-and-compatibility) — STS2 兼容基线、诊断面板与自检报告。
- [更新检查](/zh-cn/guide/update-checks) — 更新清单契约与游戏内更新提示。

## 内容与玩法

- [内容编写工具链](/zh-cn/guide/content-authoring-toolkit) — 模组内容注册与模板总览。
- [内容包与注册表](/zh-cn/guide/content-packs-and-registries) — 声明式内容包、注册表与自动注册特性。
- [角色与解锁脚手架](/zh-cn/guide/character-and-unlock-scaffolding) — 构建自定义角色与相关配置。
- [卡牌、动态变量与牌堆](/zh-cn/guide/card-dynamic-var-toolkit) — 卡牌扩展、动态变量、标签与自定义牌堆。
- [自定义事件](/zh-cn/guide/custom-events) — 添加自定义事件与先古遭遇。
- [时间线与解锁](/zh-cn/guide/timeline-and-unlocks) — 故事、历史节点与解锁规则。
- [战斗扩展与次级资源](/zh-cn/guide/secondary-resources) — 次级资源系统与战斗钩子。

## 视听与场景资源

- [资源配置与回退](/zh-cn/guide/asset-profiles-and-fallbacks) — 资源配置文件、覆写与缺失回退链。
- [Godot 场景编写](/zh-cn/guide/godot-scene-authoring) — 脚本注册、场景工厂与节点挂载。
- [角色视觉与动画](/zh-cn/guide/creature-visuals-and-animation) — Spine / 非 Spine 动画后端与视觉提示。
- [FMOD 与音频](/zh-cn/guide/fmod-and-audio) — 音频库加载、虚拟事件与音频路由。

## 运行时、补丁与本地化

- [生命周期事件](/zh-cn/guide/lifecycle-events) — 框架与游戏运行生命周期钩子。
- [Harmony 补丁指南](/zh-cn/guide/patching-guide) — 类型化补丁注册、回滚与编写规范。
- [数据持久化](/zh-cn/guide/persistence-guide) — 全局/存档作用域存储、局内数据与迁移。
- [联机自定义校验和](/zh-cn/guide/net-checksums) — 确定性自定义联机校验和、对等协商与回放安全规则。
- [本地化与关键词](/zh-cn/guide/localization-and-keywords) — 模组关键词、多语言表与标准图标令牌。
- [SmartFormat 占位符](/zh-cn/guide/loc-string-placeholder-resolution) — 占位符解析与格式化规则。

## 界面、设置与运维

- [模组设置与 BaseLib](/zh-cn/guide/mod-settings) — 声明式设置页面与 BaseLib 设置列表集成。
- [UI 壳层与主题](/zh-cn/guide/shell-theme) — Shell 主题、层级、弹窗、轻提示与顶部栏。
- [调试控制台与日志查看器](/zh-cn/guide/debug-log-viewer) — 控制台命令、调试面板扩展与浏览器日志查看器。
- [遥测与公开看板](/zh-cn/guide/telemetry-backend) — 可选遥测、公开统计面板与自托管说明。

## 参考

- [公开 API 参考](/zh-cn/api/) — 从 `src/` 自动生成的全部公开模块、类型与 XML 文档。
- [赞助与支持](/zh-cn/support) — 赞助渠道与项目链接。
