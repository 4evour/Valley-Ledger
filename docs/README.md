# Valley Ledger 开发基线 v0.2

- 中文名：星谷万物簿；英文名：Valley Ledger。
- GitHub：`4evour/Valley-Ledger`；本地目录：`D:\Valley Ledger`。
- 代码标识：`ValleyLedger`；SMAPI ID：`ValleyLedger.Core`。
- 日期：2027-01-01。**状态：0.2.0 已实现跨箱汇总与逐箱工作区；后续继续按最新要求推进。**
- 目的：让上下文压缩、切换会话之后也能按相同目标继续，不靠聊天记忆猜需求。

当前对外版本为 **0.2.0**（新增默认跨箱汇总、来源条、逐箱多标签与单箱独立取放；联机目标协议 v2；本机双进程 localhost 与隔离单人已测，不同电脑、并发和断线重连仍未测，不宣称覆盖全部稳定认证）。玩家入口见仓库根README，开发历程见 [版本记录](VERSION-HISTORY.md)。

当前实现：默认“跨箱汇总”保留自动跨箱取放，选中物品显示所在箱子来源条与实际经过箱数；次要“逐个箱子”支持多标签，每箱只操作当前箱，目标令牌绑定房主活箱子锚点，失效不降级。生产离线百科 1,901 条，完整栏目仍未完成。原生菜单右上角“日历”直接复用游戏原版日历。详见当前接续入口及证据。

## 恢复入口与阅读顺序

| 文件 | 用途 |
| --- | --- |
| [00-handoff.md](00-handoff.md) | 恢复上下文先读：当前状态、证据、下一步、不能声称的完成项 |
| [baseline.json](baseline.json) | 机器可读的当前范围、交付和环境决定 |
| [01-product.md](01-product.md) | 产品范围、全栏目百科、独立生成模式、完成定义 |
| [02-architecture.md](02-architecture.md) | 优先原版/开源机制、联机与物品安全约束、未定技术方案 |
| [03-encyclopedia.md](03-encyclopedia.md) | 批量来源、字段、版本、许可与正确性管线 |
| [04-native-ui.md](04-native-ui.md) | 原生菜单、取放/生成区分、阅读与异常交互 |
| [05-verification.md](05-verification.md) | 本机验证、游戏与双人验证、发布门槛，不要求 Docker |
| [06-delivery-plan.md](06-delivery-plan.md) | 内部里程碑与持续开发方式，不要求逐阶段用户验收 |
| [07-decisions-status.md](07-decisions-status.md) | 最新决定、当前实现状态和风险 |
| [08-development.md](08-development.md) | 本地构建、测试复现及各类证据边界 |
| [09-multiplayer-notes.md](09-multiplayer-notes.md) | 原生箱锁/根同步调查、当前实现与未证明边界 |
| [11-item-categories.md](11-item-categories.md) | 原版分类依据、全目录数量、正文缺口及优先级 |
| [12-chest-container-selection.md](12-chest-container-selection.md) | **0.2.0 已实现**：跨箱汇总默认、逐箱标签页、目标协议、原版世界地图参考与验证边界 |
| [10-knowledge-pipeline.md](10-knowledge-pipeline.md) | 捕获、正文/表格编译、离线读取、授权与覆盖分离及复现 |
| [TEST-PACKAGE.md](TEST-PACKAGE.md) | 技术测试包范围、隔离安装和恢复/卸载说明 |
| [traceability.json](traceability.json) | 需求到模块、验收定义与已有证据 |
| [最新决策记录](decisions/2026-12-05-delivery-validation-creative.md) | 用户最新补充要求及旧提案处置 |
| [验证证据说明](evidence/README.md) | 可随仓库查看的有限测试证据与复现方式 |
| [CHANGELOG.md](CHANGELOG.md) | 文档基线变化 |

## 最新开发与分发优先级

用户明确：先把百科内容补齐、把包做好方便他人使用；必要构建与快速冒烟即可，暂时测不了的双人场景不阻塞开发和分发。0.2.0 沿用 1,901 个随包物品条目；栏目完整覆盖仍未完成。分发为一个 ZIP，解压 ValleyLedger 到 Mods，附记事本可读的先读我与中文说明，玩家无需 Python/Docker/编译。见[安装与使用](INSTALL.zh-CN.md)、[百科许可](KNOWLEDGE-LICENSE.md)与[10](10-knowledge-pipeline.md)。

## 当前明确的执行原则

1. 直接持续做到完整最终版本。内部测试版是工程产物，不要求用户逐阶段验收，不等同于交付最终需求。
2. 共享库存、详细百科、原生 UI 都保留；另加入清晰独立的创造/物品生成模式，不拿生成替代真实取放。
3. 所有支持箱子默认共享；首批四类普通箱；默认跨箱汇总继续一键自动取放；逐箱页可多开但只操作当前箱，不补数、不转存、目标失效不降级。
4. 百科全部已讨论栏目保留，批量复用现成 Wiki；只列客观事实，不判断当前任务/献祭完成度。
5. 优先研究和复用原版/成熟开源实现，不预设复杂持久化中转。旧候选实现不是用户批准的设计。
6. 首个环境是正常 Windows Steam、中文、键鼠、不同电脑合作联机；不让广泛兼容性和 Docker 成为前置阻塞。
7. 真实联机正确性和资料正确性仍需证明。不要把用户不要求中间验收理解为可以省掉开发验证。

## 文档优先级与变更

用户最新明确指示优先；随后是本 v0.2 基线与最新决策。`docs/archive/` 和 `research/` 为历史/研究证据，不与当前需求争夺解释权。旧稿中“Wiki 辅助、等待用户逐项核定、中转已定”的说法不得用于覆盖最新要求。

普通技术细节自主推进；只有真正改变范围、数据/存档影响、必要依赖、分发许可或不可逆外部动作时才再核定。每次阶段变化更新 handoff、状态与证据。没有新证据就不把“尚未验证”改为“已验证”。
