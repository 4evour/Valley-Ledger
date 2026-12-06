# 星谷万物簿 · Valley Ledger

**在游戏里查物品、看百科，把箱子里的实物直接取到背包。**

适用于《星露谷物语》的 SMAPI 模组，使用游戏原生菜单，支持中文搜索、跨箱真实取放、离线物品百科，以及独立的物品生成模式。

[下载中文安装包](https://github.com/4evour/Valley-Ledger/raw/refs/heads/main/downloads/ValleyLedger-0.1.0-zh-CN.zip) · [安装说明](docs/INSTALL.zh-CN.md) · [更新记录](docs/CHANGELOG.md) · [反馈问题](https://github.com/4evour/Valley-Ledger/issues)

**当前版本：0.1.0 正式版。** 下载下方安装包，解压到 Mods 后即可使用。

## 三步开始

前提：Windows Steam 版《星露谷物语》并已安装 [SMAPI](https://smapi.io/)。本项目目前使用的环境为游戏 **1.6.15**、SMAPI **4.5.2**。

1. **下载成品 ZIP**：[ValleyLedger-0.1.0-zh-CN.zip](https://github.com/4evour/Valley-Ledger/raw/refs/heads/main/downloads/ValleyLedger-0.1.0-zh-CN.zip)。
2. **退出游戏并解压到 Mods**：把 ZIP 内整个 `ValleyLedger` 文件夹放进游戏的 `Mods` 文件夹。
3. **通过 SMAPI 启动游戏**，加载农场后按 **B** 打开星谷万物簿。

正确的文件位置：

```text
Stardew Valley/
└─ Mods/
   └─ ValleyLedger/
      ├─ manifest.json
      ├─ ValleyLedger.dll
      └─ assets/
```

不要把整个 ZIP 放进去，也不要多套一层文件夹。GitHub 的 **Code → Download ZIP** 下载的是源码；玩家请使用上方安装包。

包内已含离线百科和中文入门，**不需要 Python、Docker、编译工具、额外百科下载或服务器**。房主和使用功能的队友安装同一版本。

## 可以做什么

| 功能 | 使用方式 |
| --- | --- |
| 跨箱搜索 | 汇总普通木箱、石箱及其大号版本中的物品，支持按名称、物品 ID、分类与品质查找。支持的箱子默认共享。 |
| 真实取放 | 选择箱内物品和数量，点击“箱子 → 背包”；选择本人背包物品，点击“背包 → 箱子”。移动真实物品，保留品质和实例属性。 |
| 离线百科 | 在“物品百科”中按25个分类查物品，阅读获取、用途、加工、送礼等栏目，支持滚动与展开阅读。 |
| 独立生成 | 默认关闭，由房主在“设置 / 帮助”里开启；“生成到背包”不扣除箱内物品。 |
| 快捷键与帮助 | 在“设置 / 帮助”修改打开按键；B 冲突时可在 SMAPI 控制台输入 `valleyledger_open`。 |

真实取放默认启用，无需打开取放开关。生成模式独立控制。

## 界面预览

**库存与取放**：左侧查看箱内物品，下方选择背包物品，右侧阅读百科并执行取放。

![库存与取放界面，右侧展示防风草种子百科](docs/images/inventory-preview.png)

**物品百科**：搜索物品后，在不同栏目查看其获取、用途和加工资料。

![物品目录与百科界面，选中上古水果](docs/images/encyclopedia-preview.png)

截图由使用者提供。界面排布和按钮名称随版本调整，实际界面以当前安装版本为准。

## 百科目前有哪些内容

当前随包 **1,901 个物品条目**，目录保留 **2,446 条原版注册记录**。注册记录包含环境物件和旧定义，不能当作可获得物品种数；文章已关联也不代表每个栏目都完整。

- **作物、种子、矿物、武器**：已有相应文章，种子的购买、种植、生长和产物说明按栏目整理。
- **工艺制品**：27个基础条目已有正文，包括果酒、果干、蘑菇干等；保留加工原料、时间及例外条件。
- **工具**：36个工具条目，包含等级、升级材料、价格、时间与能力信息。
- **机器与材料**：39个实际运行设备有对应文章；扩充原料、产物、运行条件，以及材料的打造、烹饪和升级用途。
- **常用物品**：补充能量滋补水、肌肉回复药、针对性鱼饵等。服装与家具保留已有资料，继续扩充的优先级较低。

资料随包离线读取，游戏中不抓取 Wiki，也不要求打开浏览器。缺失栏目显示“暂无资料”；来源、修订和许可集中在“来源”。不判断当前任务或献祭进度。

详见 [物品分类与覆盖](docs/11-item-categories.md) 和 [本版内容审计](docs/evidence/knowledge-priority-alpha12.json)。

## 更新、卸载与联机

- **更新**：退出游戏，保留旧的 `config.json`，替换整个 ValleyLedger 模组文件夹，再放回配置。不要混用新旧 DLL。
- **卸载**：退出游戏后移走 `Mods/ValleyLedger`。已经取放或明确生成的物品不会自动撤销。
- **联机**：房主和使用功能的队友安装同一版本。百科在各端本地读取，无需额外配置服务。
- **遇到问题**：到 [Issues](https://github.com/4evour/Valley-Ledger/issues) 提供 Mod／游戏／SMAPI 版本、房主或队友身份、操作步骤和相关报错；请勿公开上传完整存档或私密信息。

详细步骤见 [中文安装说明](docs/INSTALL.zh-CN.md)。已验证范围与待验证场景记录在 [开发验证文档](docs/05-verification.md)。

## 开发与许可

项目路径和需求接续入口见 [开发文档](docs/README.md)，各版本与提交见 [开发历程](docs/VERSION-HISTORY.md)，构建方式见 [开发说明](docs/08-development.md)。仓库保留源码、必要验证与正式安装包；游戏／SMAPI DLL、游戏贴图、存档及原始 Wiki 缓存不随仓库分发。两张预览图是用户授权展示的游戏界面截图。

原创代码采用 [MIT](LICENSE)。百科文字来自星露谷物语官方中文维基贡献者，衍生文字按 **CC BY-SA 3.0** 分发，与代码许可分开；逐条来源和修改说明随资料保留。详情见 [百科许可](docs/KNOWLEDGE-LICENSE.md) 与 [第三方声明](THIRD-PARTY-NOTICES.md)。
