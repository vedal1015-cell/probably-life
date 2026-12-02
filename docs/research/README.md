# API 与本地研究资料索引

研究只输出有文件和符号证据的结论，不猜 API。当前规则见 [DESIGN.md](../DESIGN.md)，生产使用的接口及路径关系见 [ARCHITECTURE.md](../ARCHITECTURE.md)。本页不复制原生反编译源码或 IL 转储。

## 官方参考

本地位置为 `源码及环境/官方文档与示例/`，记录提交 `f1ec77b3021af7124d01478aae58e7a754d43609`；本轮未拉取更新。

| 文件 | 查阅用途 |
| --- | --- |
| `ModdingGuide.zh-CN.md` | 支持边界、`IMod`、ModHook、资源目录、物品精灵图、能力扫描及打包规范 |
| `APIChanges.zh-CN.md` | 已记录的 API 变更与兼容注意事项 |
| `CodeOfConduct.zh-CN.md` | 原生模组行为与发布要求 |
| `Modding/LearnerMod/` | 官方源代码示例，仅作参考，不混入自有发布包 |
| `Mods/LearnerMod/` | 官方示例包布局参考 |

资源章节的精确证据：`ModdingGuide.zh-CN.md:274` 为“模组资源”；`:303` 说明目录名和非递归扫描；`:316` 说明物品点采样、无 mipmap；`:325` 说明按不透明像素推导占格及 `gridSize` 示例；`:385` 说明 Paper 美术双线性导入。64 像素在该处仅为例子，实际本机 `gridSize` 待核实。

## 当前生产证据入口

| 结论 | 自有源码证据 |
| --- | --- |
| 原生启用/禁用钩子 | `源码及环境/ShelfLife/ModEntry.cs`：`OnEnable`、`OnDisable` |
| 保质期单位、阈值、倍率 | `ShelfLife/Core/ShelfLifeRules.cs`：`UnitsPerDay`、`DailyDecay`、`GetFreshness`、`PriceMultiplier`、`CalorieMultiplier` |
| 37 个明确配置、11 个水酒 ID 与分类排除 | `ShelfLife/FoodProfiles.cs`：`TotalDays`、`VanillaWaterAndAlcoholIds`、`TryGetTotalDays` |
| 原生标签机及末段价格 | `ShelfLife/GameFeatures.cs`：`EnsureRegistered`、`SetFreshness`、`ShelfLifeCustomerRecognitionPatch` |
| 原版成功供冷标记 | `ShelfLife/StorageAdapter.cs`：`GetOvernightMode`、`NormalizeOvernightMarkers`、`ShelfLifeNightStoragePatch` |
| 原生保存标签、混合、拆分与热量维护 | `ShelfLife/ShelfLifeRuntime.cs` 及其 `[HarmonyPatch]` 声明 |
| API 签名静态核实 | `源码及环境/验证程序集.ps1` 对本机 `Assembly-CSharp.dll` 的只读检查 |

表中未写全工作区前缀的 `ShelfLife/...` 均相对于 `源码及环境/`。研究报告应进一步给出具体行号、完整类名/方法签名、参数、调用时机、已证实内容和仍待验证的部分；代码使用一个方法不等于真实运行行为已经验证。

## 保留在原处的本地资料

| 路径 | 分类与处理 |
| --- | --- |
| `源码及环境/检查资料/食物保质期覆盖清单.csv` | 自有覆盖台账；与 `FoodProfiles.cs` 对照维护，本轮保留原路径 |
| `源码及环境/检查资料/原生食物与物品接口.txt` | 原生类型/成员及 IL 指令转储，仅本地参考；不得整体迁入 docs、源码快照、Git 或发布包 |
| `源码及环境/检查资料/原生代码_仅本地参考/` | ILSpy 反编译文件，仅本地参考；不得进入源码快照、Git 或发布包 |
| 游戏 `Probably Stolen_Data/Managed/*.dll` | 外部游戏引用，仅允许生产项目及程序集验证脚本只读使用，不复制分发 |

`.gitignore` 需要同时排除反编译目录和原生 IL TXT；不能因为 TXT 位于反编译目录之外就当作可分发文档。摘要可记录必要符号、签名和自己的研究结论，避免搬运原生实现。

## 研究交付格式

每份简报写明研究问题、来源版本、文件/行号/符号、可行入口、精确签名、调用时机、能力或资源约束、最小实施建议以及验证缺口。需求不清晰时交由主 Agent 汇总给用户；不把推测直接写成设计确认项。

真实 `gridSize`、未使用的新 Hook、Unity/ES3 生命周期、游戏内 `mod-scan` 和工坊兼容仍需各自证据。研究完成后由主 Agent 将稳定结论并入 `ARCHITECTURE.md`，实际执行结果并入 `PROGRESS.md`，本地原生资料继续保留在原路径。
