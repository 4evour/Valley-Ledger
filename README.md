# Valley Ledger · 星谷万物簿

> A Stardew Valley multiplayer mod for shared chest access and a source-backed item encyclopedia.

仓库：`4evour/Valley-Ledger`。**开发中：尚无可用于正式存档的发布版本。**

## 目标

- 原生游戏菜单搜索全部受支持箱子，保留品质/实例属性，真实取出与存入。
- 第一版正常合作联机，房主与使用者安装；不局限客机当前地图。
- 完整栏目物品百科，批量复用 Wiki 知识、来源与条件可查；只列事实，不判断任务进度。
- 首批普通木/石箱及大号变体，全部默认共享。
- 独立创造/物品生成模式，与真实库存搬运明确区分。

## 开发基线

当前为 v0.2。先读 [上下文恢复入口](docs/00-handoff.md) 和 [开发基线](docs/README.md)。持续做到完整版本，内部测试不要求用户逐阶段验收，不要求 Docker。

首个场景为 Windows Steam、中文、键鼠、不同电脑合作联机。初始本机版本记录 1.6.15 / SMAPI 4.5.2，实际测试时复核；不承诺其他平台或任意 Mod 的广泛兼容。

## 当前状态

已有原生菜单/物品目录、房主真实跨箱取放、分页客机全地图库存展示快照和独立生成路径，Release 编译通过。61 项核心检查（含 640,000 次种子随机移动）、18 项真实游戏程序集的合成适配检查、26 项离线知识管线回归已通过。**这不是运行中的游戏或双人实测。客机真实取放、完整 Wiki 百科仍未完成，不是可用于正式存档的成品。**

开发可复现命令与证据见 [本地开发](docs/08-development.md)、[验证证据](docs/evidence/README.md) 和 [当前状态](docs/07-decisions-status.md)。技术测试包由 `scripts/Build-TestPackage.ps1` 生成，限制见 [测试包说明](docs/TEST-PACKAGE.md)；不会自动发布 GitHub Release。

## 安全与许可

不在正式存档实验、不覆盖现有 Mod。优先原版/开源存取机制，持久化中转尚未选定。生成不替代真实取放的正确性。

原创代码 MIT；第三方百科与游戏资源不因此获得 MIT 授权。SDK、游戏 DLL/贴图、存档、认证信息和未经许可的 Wiki 缓存不进入仓库或分发包。
