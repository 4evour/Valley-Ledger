# 已执行验证的有限证据

`core-tests.json` 是 2026-12-05 本地重新执行的核心测试报告：25 项通过，640,000 次固定种子移动。仅覆盖无游戏依赖的假物品适配器、RequestFence 和 CreativeGate 策略/请求边界，**不证明游戏适配、实际物品生成、原生菜单、网络同步或双人取放**。

复现（先安装 .NET 6 SDK，或使用未提交的本地便携 SDK）：

```powershell
./scripts/Test-Core.ps1 -ReportPath ./work/core-test-report.json
./scripts/Check-Docs.ps1
```

`core-tests-provenance.json` 记录本次关联源码的 SHA-256（UTF-8 无 BOM 文本，CRLF 归一到 LF）。它不是数字签名或不可伪造的证明；用于识别旧报告是否对应当前代码。报告中的运行时长不作为通过门槛。

新代码必须重新运行测试，不能只沿用本报告。游戏/双人验证仍未进行。

另有 26 项纯合成夹具的知识管线回归，通过 `scripts/Test-Knowledge.ps1` 执行；未复制 Wiki 原文作为夹具。覆盖受限 Lua、重复模块、歧义连接、来源与禁分发标记等，不证明百科语义完整或来源内容正确。
