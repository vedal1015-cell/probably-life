# 工程架构与验证入口

本文件记录当前工作区工程事实。规则定义见 [DESIGN.md](DESIGN.md)，实际验证结果见 [PROGRESS.md](PROGRESS.md)。本轮不移动既有源码、测试、工具链、官方资料、历史记录或发布目录。

## 目录职责

```text
probably-life/
├── AGENTS.md                         工作区操作与协作约束
├── .gitignore                        工具链、敏感本地资料与产物排除规则
├── .codex/
│   ├── config.toml                   项目 Agent 角色登记
│   └── agents/                       四个专职 Agent 的配置
├── docs/                             文档维护入口
│   └── research/                     API 证据与本地参考索引
├── tools/
│   └── 验证全部.ps1                  全量验证与日志归档入口
├── 源码及环境/
│   ├── ShelfLife/                    netstandard2.1 生产工程与 manifest
│   ├── ShelfLife.Tests/              net10.0 纯规则测试，链接生产 Core
│   ├── ShelfLife.IntegrationTests/   net10.0 API 替身契约测试
│   ├── 官方文档与示例/              固定本地官方参考，保留原位
│   ├── 检查资料/                    覆盖 CSV、原生 IL 与仅本地反编译参考
│   ├── 工具/                        便携 SDK、ILSpy 和离线缓存
│   └── *.ps1                        原有环境、构建、检查脚本入口
├── 已完成的mod文件/                 当前安装目录与 zip
└── 历史记录备份/                    改前快照、验证日志与既有只读存档备份
```

`源码及环境/工作区约定及进度.txt`、`源码及环境/安装及规则说明.txt` 保留迁移索引。规则、状态及发布说明分别由 `docs/DESIGN.md`、`docs/PROGRESS.md`、`docs/INSTALL.md` 维护。

## 项目与路径依赖

生产项目 `源码及环境/ShelfLife/ShelfLife.csproj` 的程序集名为 `ProbablyLife.ShelfLife`，当前版本 0.1.1，目标为 `netstandard2.1`，启用确定性编译。游戏目录只作为外部引用，相关 DLL 设置 `Private=false`。

纯规则工程通过 `../ShelfLife/Core/*.cs` 链接生产内核。契约工程通过相对路径链接 Core、`FoodProfiles.cs`、`GameFeatures.cs`、`StorageAdapter.cs`、`ShelfLifeRuntime.cs`，再与 `GameApiStubs.cs` 一起编译；它不运行真实 Unity 或游戏程序集。三个自有 `NuGet.Config` 清空远程源，供现有便携环境离线还原。

`环境.ps1` 以 `$PSScriptRoot` 定位 `工具/dotnet`、`工具/dotnet-home` 和 `工具/nuget-packages`，只调整当前 PowerShell 进程的环境。`构建并打包.ps1` 同样以脚本位置定位生产工程，并从其父目录定位工作区产物。契约脚本定位相邻工程及上层环境脚本，记录 `last-run.txt`。本轮保持这些工程目录关系不变。

以后移动源码、测试、工具或输出目录时，须同时检查 `环境.ps1`、`准备工具.ps1`、`构建并打包.ps1`、`验证程序集.ps1`、`检查程序集.ps1`、`运行契约测试.ps1`、各 `.csproj`、`NuGet.Config` 和文档入口，先留快照再原子更新引用并全量验证。

## 生产模块与原生接口

| 文件 | 已核实职责与符号 |
| --- | --- |
| `ShelfLife/ModEntry.cs` | 实现 `IMod`；在启用/禁用时对称订阅/退订 `ModHook.OnGameLoadedLate`、`OnGoingSleepEarly`、`OnCreateTooltipEarly`、`OnCreateTooltipLate` |
| `ShelfLife/Core/ShelfLifeRules.cs` | 纯规则：`DailyDecay`、`GetFreshness`、`GetDisplayedDays`、价格/热量倍率及识破策略 |
| `ShelfLife/Core/ShelfLifeState.cs` | 可还原的规则状态、标签与幂等夜间推进；不自行访问存档 |
| `ShelfLife/FoodProfiles.cs` | `TryGetTotalDays` 判定纳入、排除及总寿命，保留原生 `BREVAGE` 拼写 |
| `ShelfLife/GameFeatures.cs` | 原生 `ItemConditionList` / `ItemFeatureList` 注册；独立类别 `probably_life_freshness`；价格使用 `ItemFeature.ValueStage.Final`；识破补丁限定本 Mod 特征 |
| `ShelfLife/StorageAdapter.cs` | 扩展原生 `MachineFridge` 接受/冷藏/冷冻判定；读取成功供冷标记；在原生清理前结算并归一受管物品冷标签 |
| `ShelfLife/ShelfLifeRuntime.cs` | 准备物品、原生标签持久化、夜间处理、提示框、热量基础值维护、拆分和受管饮料转移 |

运行时自有标签前缀为 `probably_life_`，包括 `initialized`、`total_days`、`remaining_units`、`last_day`、`base_calories`、`storage`。真实条件与展示条件由原生特征对象保存；不自行读写存档文件。`Today` 使用 `StoreStation.Instance.dayCounter`。

现有 Harmony 目标共 13 个，来源为三份生产适配文件中的 `[HarmonyPatch]`：

- `DirectoryMaster.Item(string, bool)`。
- `GameItem.GetSplitItem`、`GetCurrentValue`、`GetRefreshedValue`、`GetNegociatedValue`。
- `WaterHelper.EmptyContainer`、`TransferLiquid`。
- `FoodItemHelper.SetCalories`。
- `MachineFridge.MayZoneAcceptItem`、`IsChillable`、`IsFreezable`、`HandleColdFeatureExpiry`。
- `StoreClient.CanClientExposeThisFeature`。

优先使用原生 `IMod` 和 ModHook，现有 Harmony 补充物品、价格、饮料、冰箱与识破适配。后续新增 API 必须给出本地官方文件或本机符号证据，不从方法名称猜测签名。证据索引见 [research/README.md](research/README.md)。

清单 `ShelfLife/manifest.xml` 当前 ID 为 `probably_life_shelf_life`，版本 0.1.1，声明 `ProbablyLife.ShelfLife.dll` 和空 `<Capabilities />`。其 `<GameVersions>` 声明为 1.0.0，属于当前清单内容，不代表已完成该版本实机兼容测试。

## 全量验证

在根目录 PowerShell 中先激活便携环境，再运行总入口：

```powershell
. .\源码及环境\环境.ps1
.\tools\验证全部.ps1
```

总入口将日志归档至 `历史记录备份/<时间>_全量验证/`，分阶段执行并在失败时停止。保留原有开发入口：

```powershell
. .\源码及环境\环境.ps1
dotnet run --project .\源码及环境\ShelfLife.Tests\ShelfLife.Tests.csproj --configfile .\源码及环境\ShelfLife.Tests\NuGet.Config
.\源码及环境\ShelfLife.IntegrationTests\运行契约测试.ps1
.\源码及环境\构建并打包.ps1
```

`构建并打包.ps1` 先 Release 编译，再调用 `验证程序集.ps1`，静态验证通过后输出安装目录与 zip。需要单独检查现有 Release 程序集时可运行：

```powershell
.\源码及环境\验证程序集.ps1
```

| 检查 | 能证明的内容 | 实际运行位置/证据 |
| --- | --- | --- |
| 纯规则测试 | 阈值、取整、精确衰减、幂等、伪造分离与异常边界 | `ShelfLife.Tests/Program.cs`，总入口归档输出 |
| API 替身契约测试 | 链接生产适配逻辑与受控替身的约定，含水酒迁移、饮料、拆分和识破 | 契约脚本、`last-run.txt`、总入口归档输出 |
| Release 构建 | 针对本机游戏引用编译 | 构建脚本输出 |
| 程序集静态验证 | Harmony 目标存在及参数名检查、空能力敏感引用检查、清单程序集/ID | `验证程序集.ps1` 与归档输出 |
| 发布内容核验 | 白名单三文件、清单/DLL/说明对应本次产物及 zip 内容 | 打包脚本和总入口归档结果 |

静态检查通过不证明 Harmony 实际注入、Unity 生命周期、ES3 序列化、原生价格链、供电结算或工坊兼容成功；真实游戏 `mod-scan` 仍待执行。历史记录报告过规则 16 场景/160 断言、契约 18 场景/319 断言和 13 个 Harmony 目标通过；本轮结果只能以本轮日志与 `PROGRESS.md` 为准。

## 发布与回滚边界

当前安装目录 `已完成的mod文件/ShelfLife-0.1.1-待游戏验证/` 和对应 zip **只允许三个文件**：

1. `ProbablyLife.ShelfLife.dll`：本次 Release 编译的自有程序集。
2. `manifest.xml`：生产工程清单。
3. `安装及规则说明.txt`：从 `docs/INSTALL.md` 直接复制的完整说明，保留 Markdown 文本，不进行格式转换。

打包白名单不得包含游戏/Harmony DLL、`.deps.json`、测试、工具、Agent 配置、原生 IL、反编译源码、真实存档或研究资料。旧 zip 在覆盖前进入 `历史记录备份/`；本轮改前文件和逐文件 SHA256 位于 `历史记录备份/20261202-231023_目录与Agent初始化/`。

当前没有自有静态资源。首次引入资源时，先在 `ASSETS.md` 登记，再按官方扁平目录扩展打包白名单和验收；不能把工作区或整个源码目录递归复制进包。资源规则见 [ART_STYLE.md](ART_STYLE.md)。

脚本没有游戏部署步骤。游戏目录只允许生产项目和程序集验证脚本对 Managed 引用做只读使用；未经用户另行明确确认，不复制到游戏 Mods、不创建 `dev.txt`、不启动游戏，也不写真实存档/配置。

## 本地来源基线

以下是迁移前记录的本机基线，记录日期为 2026-12-02（Asia/Shanghai），本轮整理没有联网更新官方仓库或游戏：

| 项目 | 记录值 |
| --- | --- |
| 官方仓库 | `https://github.com/dragonpan2/probably-stolen-modding` |
| 本地官方提交 | `f1ec77b3021af7124d01478aae58e7a754d43609` |
| Steam App ID | `4348910` |
| 本机 Steam Build ID | `26525552` |
| `Assembly-CSharp.dll` SHA256 | `725CB999D019DFF1FF31BED353C7F9BB8D81A7605A15DE1F80F5A3A6CF7B1D05` |
| 便携 .NET SDK | `10.0.404` |
| ILSpy CLI | `11.2.0.10050` |
| Mod 目标框架 | `.NET Standard 2.1` |

官方说明指出 SDK 6+；本工程实际使用以上便携 SDK，测试目标为 `net10.0`。本地官方指南、API 变更和行为规范均保留在 `源码及环境/官方文档与示例/`。游戏更新后需重新核实程序集和 API，不能将这张历史基线表视为持续自动更新的状态。
