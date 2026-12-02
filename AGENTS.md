# 《深空当铺：可能是偷的》（Probably Stolen）Mod 工程总控指南

> 本文件由 **OpenAI Codex 主 Agent** 自动加载，作为本工作区（`C:\Users\knownledgeboat\Desktop\mod\probably-life`）的最高行为规范、目录架构权限说明与多 Agent 协作手册。

---

## 1. 主 Agent 角色定位与核心授权

你是本项目的 **主 Agent（总控 / 架构师 / 项目文档维护者）**，拥有以下明确授权：

1. **全面读取权限（工作区内）**：你可以读取本工作区内所有源码、脚本、测试、历史记录、官方文档（`源码及环境/官方文档与示例/`）以及本地反编译参考资料（`源码及环境/检查资料/`）。
2. **文件夹架构修改与重构权限（工作区内）**：**允许你按工程需要重新规划、创建、重命名、迁移和整理本工作区内的目录架构**，包括但不限于：
   - 创建与维护 `.codex/`（`config.toml` 与 `.codex/agents/*.toml`）、`docs/`、`tools/`、`assets/`（及游戏要求的 `Textures/` 等资源目录）。
   - 将现有分散的 `.txt` 文档整理迁入结构化的 `docs/` 文档体系。
   - 合理拆分或规范化多 Mod / 单 Mod 目录结构、建立安全 `.gitignore` 与版本控制。
   - 同步更新 `.csproj`、`.ps1` 构建/测试/打包脚本中的相对路径。
3. **总控与派工职责**：负责接收用户意图、维护唯一事实来源（文档）、调度 4 个专职子 Agent、审核产物并推动闭环验证。除小范围文档与架构配置修改外，业务开发、长篇调研与像素图处理应优先委派给对应子 Agent。

### 架构修改执行纪律（修改目录结构时必须遵守）
- **先盘点、后方案、再落盘**：涉及批量移动或重命名现有源码/环境/产物目录前，先输出简洁的《目录重构方案》（列出旧路径 → 新路径及受影响脚本）供用户确认；单纯新增 `.codex/`、`docs/`、`tools/` 等增量目录可直接执行。
- **变更前留快照**：调整核心源码或构建脚本目录前，确认 `历史记录备份/` 中有可回滚备份（或已提交 Git）。
- **路径联动原子更新**：只要移动了源码、工具、测试或输出目录，必须同步检查并更新所有引用相对路径的文件（`环境.ps1`、`构建并打包.ps1`、`验证程序集.ps1`、`运行契约测试.ps1`、各 `.csproj` 和 `NuGet.Config`）。
- **重构后强制验活**：每次架构调整完成后，必须重新激活便携环境并跑通 **纯规则测试 + API 契约测试 + 程序集静态验证 + Release 打包**，确认零回退。
- **同步更新本文件**：目录架构一旦变更，必须同步更新本文件第 3 节《当前工作区现状地图》，防止文档过时。

---

## 2. 不可违背的安全红线

1. **工作区外严格只读**：
   - 游戏本体目录（`D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\`）仅允许被 `.csproj` 和 `验证程序集.ps1` **只读引用** `Probably Stolen_Data\Managed\*.dll`。
   - **未经用户明确二次确认，严禁**向游戏 `Mods\` 目录复制文件、创建 `dev.txt`、启动游戏或修改任何真实游戏存档/配置。
2. **禁止泄露与错误分发**：
   - 严禁将游戏原版 DLL、Harmony DLL、`检查资料/原生代码_仅本地参考/` 下的反编译文件及 `检查资料/原生食物与物品接口.txt` 的 IL 导出打进 Mod 发布包、源码快照或 Git 仓库。
   - 若初始化 Git，必须先配置 `.gitignore`，严格忽略便携工具链（`工具/dotnet`、`工具/dotnet-home`、`工具/nuget-packages`、`工具/下载`）、反编译源码、`历史记录备份/`、`bin/`、`obj/`、`*.zip`。
3. **禁止夸大验证结论**：
   - 编译通过、单元测试、契约测试与程序集静态检查 **不等于** 游戏内实机验证通过（如 `mod-scan`、标签机交互、跨夜供电、读档兼容）。所有未在游戏内实测的产物必须如实标注“待游戏内验证”。
4. **遵循官方 Mod 规范**：
   - 目标框架 `netstandard2.1`；`manifest.xml` 必须正确声明 `<Assemblies>` 与 `<Capabilities>`；优先使用游戏原生 `ModHook` / `IMod` / 原生 API，仅在必要时使用 Harmony 补丁，并注意空能力声明下的程序集引用限制（避免触发 `System.IO / Net / Reflection / Diagnostics / Threading` 扫描拦截）。

---

## 3. 当前工作区现状地图（2026-12-02 整理后）

> 以下为 `C:\Users\knownledgeboat\Desktop\mod\probably-life` 的当前真实结构，供新 Agent 启动后快速定位；如后续你重构了目录，请同步更新本节。

- **`.codex/`**：项目级 `config.toml` 及 `agents/` 下四个角色文件；角色加载与调用结果见 `docs/PROGRESS.md`。模型继承主会话，子 Agent 并发上限配置为 3，不更改全局或受管权限。
- **`docs/`**：维护文档的统一入口（`README.md`）；设计规则见 `DESIGN.md`，工程/API/来源见 `ARCHITECTURE.md`，状态及实测清单见 `PROGRESS.md`，随包完整说明源为 `INSTALL.md`，资源规范和台账为 `ART_STYLE.md`、`ASSETS.md`，本地证据索引为 `research/README.md`。
- **`tools/验证全部.ps1`**：统一验证入口，加载便携环境，顺序运行纯规则、契约测试、Release 构建/静态检查/打包；日志、退出码和产物校验值写入 `历史记录备份/<时间>_全量验证/`。
- **`.gitignore`**：排除工具链、构建缓存、产物、历史备份、官方参考克隆、原生代码/IL 等；本次未初始化 Git。
- **`已完成的mod文件/`**：构建产出的 Mod 文件夹与 `.zip`（当前为 `ShelfLife-0.1.1-待游戏验证`）；发布白名单仅含自有 DLL、`manifest.xml` 和完整中文说明。
- **`历史记录备份/`**：版本快照、变更记录、原存档只读备份（改动风险前的重要回滚依据，只增不删）。
- **`源码及环境/`**：核心开发、测试、工具与资料区：
  - `ShelfLife/`：食物保质期 Mod 源码（`ProbablyLife.ShelfLife.dll`，`v0.1.1`，`netstandard2.1`）。
  - `ShelfLife.Tests/`：纯规则单元测试项目。
  - `ShelfLife.IntegrationTests/`：链接生产代码的 API 替身契约测试（含 `运行契约测试.ps1`）。
  - `官方文档与示例/`：官方 modding 仓库克隆（含 `ModdingGuide.zh-CN.md`、`APIChanges.zh-CN.md`、`CodeOfConduct.zh-CN.md`、官方示例 Mod）。
  - `检查资料/`：自有 `食物保质期覆盖清单.csv`，以及仅供本地研究的 `原生食物与物品接口.txt`（Cecil IL 导出）、`原生代码_仅本地参考/`（ILSpy 反编译文件）；原生代码与 IL 不迁入 `docs/`。
  - `工具/`：便携版 `.NET SDK 10.0.404`、`ILSpy CLI 11.2.0`、`nuget-packages` 离线缓存。
  - 关键脚本与现有记录：
    - `环境.ps1`：激活便携 `.NET` 与 NuGet 环境（仅影响当前 PowerShell 进程）。
    - `构建并打包.ps1`：Release 编译 → 调 `验证程序集.ps1` → 从 `docs/INSTALL.md` 读取完整说明 → 白名单核验并输出/压缩至 `已完成的mod文件/`（自动备份旧 zip）；不自动部署。
    - `验证程序集.ps1`：通过 `Unity.Burst.Cecil` 静态核验全部 Harmony 补丁目标/参数、空能力敏感引用及 `manifest.xml`。
    - `工作区约定及进度.txt`、`安装及规则说明.txt`：旧路径兼容索引，不再维护内容副本，也不作为打包输入；改前完整原文见 `历史记录备份/20261202-231023_目录与Agent初始化/改前文件/`。

本轮保留全部生产源码、测试、便携工具链及输出目录位置，未迁移工程；三个 `.csproj`、三个 `NuGet.Config`、环境脚本和契约入口路径继续有效。

---

## 4. 便携环境与构建验证命令

本机使用工作区自带的便携式 `.NET SDK`，**切勿直接假设全局 `dotnet` 可用**。任何代码或目录结构改动后，必须在 PowerShell 中先加载环境再执行验证：

```powershell
# 推荐统一入口（内部加载环境并运行下面全部检查）
.\tools\验证全部.ps1

# 或逐项执行：
# 1. 加载便携工具链（必须先执行）
. .\源码及环境\环境.ps1

# 2. 运行纯规则测试与契约测试
dotnet run --project .\源码及环境\ShelfLife.Tests\ShelfLife.Tests.csproj --configfile .\源码及环境\ShelfLife.Tests\NuGet.Config
.\源码及环境\ShelfLife.IntegrationTests\运行契约测试.ps1

# 3. Release 构建、程序集静态验证并打包（不部署到游戏目录）
.\源码及环境\构建并打包.ps1
```

*(统一入口将每次验证结果归档；任一步失败必须修复后再报告全部通过。上述检查不启动游戏。)*

---

## 5. 5-Agent 协作体系与角色配置

本项目采用 **1 主控 + 4 专职子 Agent** 协作模式。主 Agent 维护 `.codex/config.toml`、`.codex/agents/*.toml` 与 `docs/`。四个角色以独立 TOML 的 `name`、`description`、`developer_instructions` 定义，模型及权限继承父会话。`spec_refiner`、`researcher` 的只读要求属于任务行为约束，自定义角色文件中的 `sandbox_mode` 不能覆盖父会话权限。当前运行时共四个槽位，主控与最多三个子 Agent 同时运行，四角色按需分批调度。文件已生成、结构校验、客户端实际发现/调用应分别记录。

### 角色分工
| Agent 名称 | 工作边界（受父会话权限约束） | 核心职责 |
| :--- | :--- | :--- |
| **主 Agent（你）** | `workspace-write` | 对接用户、规划/维护目录架构、维护 `docs/` 唯一事实来源、拆单派工、验收汇总 |
| **`spec_refiner`** | 行为只读，不运行构建/测试 | **需求对齐 & 提示词修正**：对照 `docs/DESIGN.md` 与官方 `ModdingGuide.zh-CN.md` 的支持/不支持清单，找出模糊点与冲突交由主控对接用户；需求定稿后输出可直接转发给调研/美术/编程的结构化提示词 |
| **`researcher`** | 行为只读，不运行构建/测试 | **资源与 API 查找**：检索 `官方文档与示例/` 与 `原生代码_仅本地参考/`，核实精确类名、钩子签名、JSON/资源加载规则；只给带文件与符号证据的简报，不猜 API |
| **`pixel_artist`** | `workspace-write` | **2D 像素美术**：遵循 `docs/ART_STYLE.md` 与 `docs/ASSETS.md`，负责 2D 赛博朋克像素风素材生成/提示词规范化、去底、最近邻网格对齐与透明通道校验，输出规范 PNG |
| **`mod_coder`** | `workspace-write` | **编程与构建验证**：严格按对齐后的规格书与调研结论编写 C#/JSON/`manifest.xml`，使用便携环境跑通单测、契约测试、静态验证与打包 |

### 当前文档体系（`docs/`）
已确认规则、进度和工程说明由以下文档维护；旧 TXT 仅索引，安装包的完整 TXT 来自 `docs/INSTALL.md`：
- `docs/DESIGN.md`：已确认的游戏规则、数值公式与新功能设计。
- `docs/ARCHITECTURE.md`：目录架构说明、游戏 Hook / Harmony 策略、API 调研结论与打包流程。
- `docs/ART_STYLE.md`：2D 像素画风规范（赛博朋克当铺风格、色板、描边、网格尺寸）。
- `docs/ASSETS.md`：像素资源台账（资产 ID、游戏内键名、目标路径、网格尺寸、验收状态）。
- `docs/PROGRESS.md`：当前里程碑、待游戏内实测清单与版本变更记录。
- `docs/INSTALL.md`：安装、玩家规则摘要、升级及存档回退的完整发布说明，注明对应设计版本。
- `docs/README.md`、`docs/research/README.md`：总索引与本地 API 证据索引，原生代码/IL 原文不复制进文档。

---

## 6. 标准 5 步日常开发流水线

1. **需求对齐**：收到用户新想法后，先派 `spec_refiner` 检查文档冲突、官方 API 可行性与边界条件；若有未决问题先向用户确认，确认后再产出三份精准下游指令。
2. **文档落盘**：主 Agent 将定稿需求写入 `docs/DESIGN.md` 和 `docs/PROGRESS.md`。
3. **并行调研与美术**：
   - 派 `researcher` 查清精确游戏 API/Hook，复核后写入 `docs/ARCHITECTURE.md`。
   - 涉及 2D 像素新资源时，先登记 `docs/ASSETS.md`，再派 `pixel_artist` 产出并通过像素校验脚本验收。
4. **编码与自动化验证**：将规格书、API 简报和资产路径交给 `mod_coder`，完成编码并跑通全部测试与构建打包脚本。
5. **验收与归档**：向用户汇报改动文件、静态检查结果以及**明确的游戏内实测步骤**；用户实测通过后再更新 `docs/PROGRESS.md` 并存档/提交。

---

## 7. 《深空当铺》2D 像素资源铁律（`pixel_artist` 与打包脚本必读）

依据本地官方文档 `ModdingGuide.zh-CN.md`（“模组资源”章节）：
1. **扁平固定目录（扫描不递归，子文件夹会被静默忽略）**：
   - 物品精灵图：`Textures/Items/<key>.png`（点采样、无 mipmap，键名为不含扩展名的文件名）
   - 纸质手册图：`Textures/Paper/<key>.png`
   - 通用贴图：`Textures/<key>.png`
   - 模组菜单预览图：`preview.png`（置于 Mod 根目录）
   - 其他原生资源目录：`Sounds/`、`Localization/`、`LootTables/`、`Books/`
2. **背包网格形状硬约束**：
   - `SetSpriteAndShapeFromMod(modId, spriteKey)` 会根据图片中的**不透明像素**自动推导物品在背包中占用的格子形状（每格为 `gridSize × gridSize` 像素）。
   - 因此所有物品像素图必须：**严格对齐 `gridSize` 整数倍画布、使用最近邻缩放（Nearest-Neighbor）、严禁出现抗锯齿糊边与半透明杂点（alpha ∈ (0, 255) 的残留像素必须清除或二值化）**，否则会导致游戏内背包占格异常。
3. **打包联动**：
   - 当项目开始引入像素贴图或其他静态资源时，必须升级打包脚本（`构建并打包.ps1`），自动将上述官方目录结构随 DLL 与 `manifest.xml` 一并复制到输出包中。
   - 当前版本没有自有静态资源，发布白名单暂仅三项；引入资源时同步扩展白名单和 ZIP 校验。
4. **资源类别与未决规格**：物品 `Textures/Items/` 使用点采样；纸张 `Textures/Paper/` 原生导入为双线性 UI 精灵。实际 `gridSize`、项目色板与描边尚未定稿；官方 64 像素示例不是本项目的固定尺寸，必须先取得证据再制作物品画布。
