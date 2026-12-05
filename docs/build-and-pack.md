# 编译与打包（M2）

> 目标：Slay the Spire 2 `v0.114.0`（.NET 9）+ BaseLib `>= 3.4.0`（创意工坊）。
> 工程目录：`sts-xuegod-mod/src/`

## 1. 前置条件

| 依赖 | 版本 | 说明 |
| :--- | :--- | :--- |
| .NET SDK | `9.0.x` | 必须和游戏运行时一致，`dotnet --version` 自查 |
| 游戏本体 | `v0.114.0` | 提供 `data_sts2_windows_x86_64/sts2.dll`、`GodotSharp.dll`、`0Harmony.dll` |
| BaseLib | `>= 3.4.0` | 创意工坊订阅即可，DLL 位于 `steamapps/workshop/content/2868840/<itemid>/BaseLib/BaseLib.dll` |

游戏目录和 BaseLib 目录**不需要手填**：

- `src/Sts2PathDiscovery.props` 依次尝试 `STS2_PATH` 环境变量 → Steam 卸载注册表 → `HKCU\Software\Valve\Steam@SteamPath` → 常见默认路径；
- `src/WorkshopDiscovery.props` 从 `<steamapps>/workshop/content/2868840/*/BaseLib/BaseLib.dll` 里取第一个命中项。

自动发现失败时（多盘、多 Steam 库、绿色版）：

```powershell
Copy-Item src/local.props.example src/local.props
# 然后编辑 src/local.props 填 Sts2Path / BaseLibPath
```

`local.props` 已在 `.gitignore` 里，不会被提交。

## 2. 编译

```powershell
dotnet build src/XueGod.csproj -c Release
```

- 产物：`src/bin/Release/XueGod.dll`
- `DeployToGame` 目标会自动把 `XueGod.dll`、`XueGod.json`、`localization/**`、`custom_portraits/README.txt` 复制到 `<游戏目录>/mods/XueGod/`
- 只想验证能不能编译：`dotnet build src/XueGod.csproj -c Release -p:SkipDeploy=true`
- 想部署到别处：`-p:ModDeployDir="D:\somewhere\XueGod"`

## 3. 首次启动检查

1. 确认 `mods/XueGod/` 下**没有** `XueGod.json.off`（历史遗留的禁用标记要删掉，否则加载器会跳过本 Mod）。
2. 启动游戏 → 主菜单 `Mods` 里确认 `XueGod` 状态为 `Loaded`，`BaseLib` 已勾选。
3. 选人界面出现「学神」，初始牌组 10 张（鸟喷 ×4 / 格挡 ×4 / 凶恶 / 压力着你）。
4. 进战斗打一张「压力着你」：能量 +2、状态栏出现「压力 2」，下回合能量被扣。
5. 连打透支到 6 层：应触发「破防」（易伤 +1、手牌多一张「走神」）。

## 4. 打包 .pck（M3）

M2 的 `XueGod.json` 是 `has_pck: false`，不需要 `.pck`。
等占位美术做完后：

```powershell
# 需要 Godot 4.5.1 (.NET) 与 src/project.godot
Godot_v4.5.1-stable_mono_win64_console.exe --headless --path src --export-pack "Windows Desktop" XueGod.pck
```

导出后把清单改成 `has_pck: true`，并把 `.pck` 一起放进 `mods/XueGod/`。

## 5. 发布到创意工坊

```powershell
ModUploader.exe upload -w <workspace>
```

`workshop.json` 的 `changeNote` 记得写 M2 的改动摘要（见 `docs/m2-card-expansion.md`）。

## 6. 已知风险点（首次编译时要盯的地方）

本工程的 API 都是按 `v0.114.0 + BaseLib 3.4.9` 的真实签名写的，但有 17 个接口属于「一次都没在本机编译验证过」的推断点，如果 `dotnet build` 报 CS1061 / CS0115 / CS0506 / CS0117，按下面的位置改。
M3-4 新增的遗物 / 药水签名单独列在本文末尾的「M3-4 新增 API 核对清单」里（含逐条退路）。

| 位置 | 用了什么 | 若报错的替代写法 |
| :--- | :--- | :--- |
| `Core/XueGodCombat.cs` `GetCurrentEnergy` | `player.PlayerCombatState.Energy` | ✅ **v0.3.0 编译已通过**，无需退路 |
| `Core/XueGodTurnState.cs` | ~~`player.PlayerCombatState.CardsPlayedThisTurn`~~ | ❌ 该成员不存在；`ICombatState`/`CombatState` 也没有 `History`。已改为自维护追踪，见下方「首张攻击牌」专条 |
| 全工程 `GetPower<T>()` | `Creature.GetPower<T>()` | `player.Creature.Powers.OfType<T>().FirstOrDefault()` |
| `Character/XueGodCharacter.cs` | `ModelDb.RelicPool<T>()` / `ModelDb.PotionPool<T>()` | 直接 `new XueGodRelicPool()`（仅当框架允许时）或 `ModelDb.Get<T>()` |
| `Relics/TopStudentNotes.cs` | `RelicRarity.Starter` | `RelicRarity.Boss`（先能跑） |
| `Cards/XueGodFeast.cs` | `CreatureCmd.Heal` | `CreatureCmd.GainMaxHp` / `PlayerCmd.Heal` |
| `Cards/Daydream.cs` | `CreatureCmd.LoseHp` | `CreatureCmd.Damage(..., ValueProp.Unblockable)` |
| `Cards/XueGodCommonUtilityCards.cs`（传纸条/借作业抄） | `CardMultiplayerConstraint.MultiplayerOnly` | 先试 `CardMultiplayerConstraint.Multiplayer`；都没有就自定义一个 `CardMultiplayerConstraint` 值或用 `CanBeGeneratedInCombat` 兜底 |
| 同上 | `override MultiplayerConstraint` | 若该属性不是 `virtual`，删掉 override：联机牌会同时出现在单人卡池（可接受，只是单人也能抽到）；不要用反射去改 |
| 同上 | `cardPlay.Target.Player`（拿队友 Player） | `cardPlay.Target` 是 `Creature`，`Player` 属性名若不对就换 `Owner.CombatState.Players.FirstOrDefault(p => p.Creature == cardPlay.Target)` 这类查找 |
| `Cards/XueGodCommonHeavyCards.cs`（题海战术） | `override bool HasEnergyCostX` | 该属性若不可 override，就改在构造函数里设置（`CustomCardModel` 若无此入参），或退化成「0 费、按当前能量手算 X」并把卡面写成“消耗所有能量” |
| 同上 | ~~`cardPlay.EnergySpent`~~（X 的取值） | ❌ 不存在；正解是 `cardPlay.Resources.EnergySpent`（`CardPlay.Resources` 是 `ResourceInfo`），v0.4.0 已改并编译通过 |
| `Cards/Daydream.cs` / `XueGodUncommonM3Cards.cs` | `CardKeyword.Retain` / `CardKeyword.Exhaust` / `CardKeyword.Innate` | 枚举成员名若不同（如 `Retain`→`Retained`），按报错改成实际名字；实在没有对应成员就删掉该关键词（`走神`会失去保留、`押题冲刺`少一个卖点，但不会崩） |
| `Cards/XueGodUncommonM3Cards.cs`（复习计划） | `CanonicalKeywords => IsUpgraded ? [Innate] : []` | 若升级后关键词不刷新（表现为升级了仍不固有），退路一：改成**一直固有**（把 Innate 无条件放进 `CanonicalKeywords`）；退路二：在 `OnUpgrade` 里调用框架的加关键字方法（若存在 `AddKeyword`） |
| `Powers/XueGodM3Powers.cs` | `PowerModel.CombatState`（能力造成全体伤害时需要战斗状态） | 若 `PowerModel` 上没有该属性，改用 `Owner.CombatState`；再不行就用 `Owner.Player.RunState.CurrentCombatState`（名字按报错调整） |
| `Cards/XueGodRareM3Cards.cs`（奖状护体） | `PileType.Hand.GetPile(Owner).Cards.Count`（手牌计数） | `GetPile` 是扩展方法，若不在 `BaseLib.Extensions` / `Entities.Cards` 里，改用 `Owner.GetPile(PileType.Hand)` 或 `Owner.PlayerCombatState.Hand.Cards.Count`；实在不行就把这张牌改成固定甲 |
| `Powers/XueGodM3RarePowers.cs` | `StrengthPower`（原版力量能力） | 若命名不同（如 `StrengthUpPower`），按 `_tmp/api-*.txt` 里 `MegaCrit.Sts2.Core.Models.Powers` 下的实际类型名替换 |

> 已核验：`TargetType.AnyAlly` 确实存在于 `v0.114.0` 的 `TargetType` 枚举（见 `_tmp/api-types.txt` 的类型转储），这一项不需要退路。
> `CardModel` 上确实存在 `HasEnergyCostX` 属性（见 `_tmp/api-card.txt` 第 33/146 行），只是「能否 override / 如何取值」未验证。

### M3-4 新增 API（遗物 `/` 药水）核对清单

本批引入的全部新签名都按 **`v0.114.0` 的 `data_sts2_windows_x86_64/sts2.xml`（官方 XML 文档）+ BaseLib 3.4.9 源码 + `reference/WatcherMod` 同版本用法** 逐条核对过，
但**仍未在本机 `dotnet build` 验证**；下表是「用了什么 / 依据 / 报错时怎么退」。

> 说明：`_tmp/api-*.txt` 的转储只覆盖 `CardModel` / `CharacterModel` / `AbstractModel` 的一部分，
> **没有** `PotionModel`、`RelicRarity`、`PotionUsage` 这些类型；因此这几条改为对照游戏自带 `sts2.xml`
> 的 `<member name="M:...PotionModel.OnUse(...)">` 等条目，以及 BaseLib / WatcherMod 里同版本的可用写法。

| 位置 | 用了什么 | 核对结果 | 若报错的替代写法 |
| :--- | :--- | :--- | :--- |
| `Relics/XueGodRelics.cs` | `RelicRarity.Common / Uncommon / Rare / Shop / Boss` | ✅ `Shop` 见 WatcherMod `Melange`；`Boss`/`Rare`/`Common` 见 `_tmp/api-types.txt` 同族枚举与官方遗物池；`Starter` 已在用 | 没有 `Shop` → 改 `Uncommon` 并 `IsAllowedInShops => true`；没有 `Boss` → 改 `Rare`（先能跑） |
| 同上 | 遗物回合钩子 `public override Task BeforeHandDraw(Player, PlayerChoiceContext, ICombatState)` | ✅ `sts2.xml` 的 `AbstractModel.BeforeHandDraw`；WatcherMod `HolyWater`/`Damaru` 同签名 | CS0115 → 改 `AfterPlayerTurnStart(PlayerChoiceContext, Player)`；再不行退到 `AfterEnergyReset(Player)` 发奖 |
| 同上 | `player.PlayerCombatState.TurnNumber` | ✅ `sts2.xml` `P:...PlayerCombatState.TurnNumber`；WatcherMod `HolyWater` 用 `is { TurnNumber: 1 }` | 没有该属性 → 用 `combatState.RoundNumber == 1`；再不行就用「每场战斗首次」记账代替 |
| 同上 | `player.Creature.CombatState` + `ICombatState.HittableEnemies` | ✅ `sts2.xml` `P:...Creature.CombatState`、`P:...ICombatState.HittableEnemies` | `HittableEnemies` 不存在 → `combatState.Enemies`；再不行 → `combatState.GetOpponentsOf(player.Creature)` |
| 同上 | `PowerCmd.Apply<T>(ctx, IEnumerable<Creature>, decimal, Creature, CardModel?, bool)` | ✅ `sts2.xml` 的 `PowerCmd.Apply` 两个重载（单体 + 集合） | 没有集合重载 → `foreach (var e in enemies) await PowerCmd.Apply<T>(...)`，结果等价 |
| 同上 | `CreatureCmd.Heal(Creature, decimal)` | ✅ `sts2.xml` 第三参 `playAnim` 有默认值；`冰红茶`/`狂宴` 已在用两参调用 | 没有默认参 → 显式传 `true` |
| 同上 | `DamageCmd.Attack(x).WithValueProp(...).TargetingAllOpponents(combatState).Execute(ctx)` | ✅ 已在 `Powers/XueGodM3Powers.cs` 用过同一串 | 不用改；只需要保证 `combatState != null` |
| 同上 | 能量上限钩子 `AbstractModel.ModifyMaxEnergy(Player, decimal)` | ✅ 存在（`sts2.xml` `M:...AbstractModel.ModifyMaxEnergy`、`Hook.ModifyMaxEnergy`），但**本批未使用** | 以后要做「能量上限 +1」遗物时再用；当前「每回合 +1 能量」用 `PlayerCmd.GainEnergy` 在 `BeforeHandDraw` 发放 |
| `Potions/XueGodPotions.cs` | 基类 `BaseLib.Abstracts.CustomPotionModel` + `[Pool(typeof(XueGodPotionPool))]` | ✅ BaseLib 3.4.9 的 `BaseLib.dll` 含 `CustomPotionModel`；源码 `Abstracts/CustomPotionModel.cs` 只加图像/本地化虚属性，无额外抽象成员 | 解析不到 → 直接继承 `MegaCrit.Sts2.Core.Models.PotionModel`，并在构造函数调用 `CustomContentDictionary.AddModel(typeof(你的药水))` |
| 同上 | `override PotionRarity Rarity` / `override PotionUsage Usage` / `override TargetType TargetType` | ✅ `PotionRarity`/`PotionUsage` 位于 `MegaCrit.Sts2.Core.Entities.Potions`；WatcherMod `Ambrosia`/`StancePotion` 同写法（`CombatOnly`） | `Usage` 报错 → 删掉 override；`TargetType` 报错 → 删掉 override（Self 类药水仍能喝） |
| 同上 | `protected override Task OnUse(PlayerChoiceContext, Creature?)` | ✅ `sts2.xml` `M:PotionModel.OnUse(PlayerChoiceContext, Creature)`；WatcherMod 同签名 | 参数表不同 → 按 `_tmp/api-*.txt` 实际转储改；效果体本身不依赖参数顺序 |
| 同上 | `target?.Player`、`PotionModel.Owner` | ✅ WatcherMod `Ambrosia` 用 `target?.Player`；`sts2.xml` `P:PotionModel.Owner` | 没有 `Player` 属性 → 用 `target` 与 `Owner.Creature` 比对 |
| `localization/*/potions.json` | `XUEGOD-XUE_GOD_*_POTION.title/.description` | ✅ 键名规则见 `m2-card-expansion.md` §5（BaseLib `PrefixIdPatch`：根命名空间大写 + `-` + 类型名 SCREAMING_SNAKE） | 药水名空白 → 用 `_tmp/api-*.txt` 确认 `ModelId.Entry` 后改 JSON 键 |
| `localization/*/relics.json` | 学霸笔记的键名 | ⚠️ **已修正**：BaseLib 规则产出 `XUEGOD-TOP_STUDENT_NOTES.*`（对照 `XUEGOD-DAYDREAM` 可证）；旧键 `XUEGOD-XUE_GOD_TOP_STUDENT_NOTES.*` 多了一段，现两键都保留（旧键只作兼容，不影响加载） | 若实测仍只读旧键 → 删掉新键即可回滚 |
| `Relics/*.cs` 的「每场战斗首次」记账 | 私有字段 `PlayerCombatState? _usedFor` + `ReferenceEquals` | ✅ 沿用 `TopStudentNotes` 已实现的写法（换战斗即新对象）；`TopStudentNotes` 从未实测存档序列化 | 若存档/读档报错或状态残留 → 改成 `bool _usedThisCombat` 并在 `BeforeCombatStart()` 里重置；仍不行就用「本场战斗第几回合」的 `int` 记账 |

> 另：BaseLib 的 `CustomContentDictionary.AddModel` 在模型**没有** `[Pool]` 时会直接 `throw`（源码 `Patches/Content/ContentPatches.cs`），
> 所以 7 件遗物、3 瓶药水一个都不能漏标；这一点比签名错误更容易在启动时就暴露（`godot.log` 里能看到异常文本）。
>
> 还有一条**非签名类**风险：遗物 / 药水的图标路径是按 ModelId 拼出来的（`images/atlases/relic_atlas.sprites/`、
> `potion_atlas.sprites/`），本批没有随包提供 `.tres`，所以首次进游戏要确认「只是空图标 + 一条资源加载警告」，
> 而不是崩在奖励界面；若会崩，给对应模型 override `CustomPackedImagePath` / `CustomPackedOutlinePath` 指向一张
> 原版图集，或直接把占位图打进 `.pck`（`docs/build-and-pack.md` §4）。

### 「本回合首张攻击牌」判定（`XueGodChalkSnipe`）

`Core/XueGodTurnState.cs` 原先读 `PlayerCombatState.CardsPlayedThisTurn`，v0.4.0 实测确认：**该成员不存在**，
`ICombatState` 与具体类 `CombatState` 上也**没有** `History`（战斗历史只在内部管理，不对外暴露）。
现在的实现是自维护追踪：

1. `ConditionalWeakTable<PlayerCombatState, TurnRecord>`，`TurnRecord { int TurnNumber; bool AttackPlayed }`；
   换战斗就是新的 `PlayerCombatState`，天然清零；联机时每个玩家各一份，互不影响。
2. `IsFirstAttackThisTurn(player, card)` 先按 `pcs.TurnNumber` 判断是否需要重置，再读 `AttackPlayed`。
3. `NoteAttackPlayed(player)` 由 `XueGodCombat.Attack` 在出伤前调用——本角色所有攻击牌都走这个出口。
4. **已知限制**：不经过 `XueGodCombat.Attack` 的攻击（原生卡牌、遗物/能力触发的攻击）不计入，
   表现为「首张攻击牌」判定偏宽松。若以后学神能拿到原生攻击牌，需要改成挂在 `AbstractModel.AfterCardPlayed` 上的监听。
5. 拿不到 `PlayerCombatState` 时返回 `false`（不给额外伤害），保持保守策略不变。

> 注：这三张 M2.1 攻击牌都只吃 **基础数值 + 条件加成**，没有引入新的 DynamicVar 名字，
> 所以卡面 `{Damage:diff()}` / `{Block:diff()}` 的显示不依赖上述判定，判定挂了也只是少给伤害、不会显示错数。

### M4（v0.4.0）新增 API 核对清单

本批 9 张卡 + `XueGodFlowStatePower` 引入了 6 类此前没用过的 `sts2.dll` 接口。
下表逐条写明**核对到什么程度**（反射 SIG/IL 转储 = 签名级证据；`dotnet build 0 error` = 编译级证据；
两者都**不等于**游戏内行为已被验证）：

| 位置 | 用了什么 | 核对结果 | 若游戏内异常的退路 |
| :--- | :--- | :--- | :--- |
| `Cards/XueGodM4ScalingInfiniteCards.cs`（错题滚雪球） | `override Task AfterCardDrawn(PlayerChoiceContext, CardModel, bool fromHandDraw)` | ✅ 签名（反射确认，`AbstractModel` 上的 combat-only 钩子）；`sts2.xml` 文档写明“会发给 powers / relics / **cards in a combat pile**”。⚠️ **没有**实测“卡牌自己能否收到”，也没实测 `fromHandDraw` 的取值时机 | 抽牌不涨伤害 → 挂一个隐藏 Power 接收 `AfterCardDrawn`，再转发给手牌/抽牌堆里的实例；再不行改成「每次打出时按本场已抽到次数结算」 |
| 同上（连环压轴 / 考场开悟） | `ConditionalWeakTable<PlayerCombatState, …>` 记本场累计值 + 直接改手牌实例的 `DynamicVars` | ✅ 编译通过；键跟着 `PlayerCombatState` 走，换战斗即新实例，天然清零 | 联机下若出现串号 → 改成以 `Player` 为键 + `PlayerCombatState` 版本号双重校验 |
| 同上（真题汇编 / 传家笔记） | `[SavedProperty] public int PermanentDamage { get; set; }` + `CardModel.DeckVersion` 双写 | ⚠️ `DeckVersion` 属性已反射确认；`SavedPropertyAttribute` 的构造器与 `SavedProperties.From/Fill` 已确认；**卡牌是否真的走这条序列化链路没有实测**（`[SavedProperty]` 只能打在属性上，打字段会编译失败） | 读档后加成丢失 → 改成「本场战斗内成长」（去掉 `[SavedProperty]`，语义降级）；或另存一份到遗物/`RunState` 的自定义字段 |
| 同上（无限刷题） | `override int MaxUpgradeLevel`（=999）+ `DamageAt(CurrentUpgradeLevel)` | ✅ 属性和 `OnUpgrade` 都在编译级通过；`UpgradeInternal` 的 IL 顺序是 `CurrentUpgradeLevel += 1` → `OnUpgrade()` → `DynamicVars.RecalculateForUpgradeOrEnchant()` | 营地/事件里升级次数被 UI 拦住 → 把上限降到 99 或 9（公式不变） |
| 同上（撕卷子） | `CardSelectCmd.FromHand(ctx, player, prefs, filter, this)` + `CardSelectorPrefs(ExhaustSelectionPrompt, 1, picks){ Cancelable = true }` + `CardCmd.Exhaust(...)` | ✅ 全部签名反射确认；`CardCmd.Exhaust` 返回 `Task<CardPileAddResult?>`，**null = 没进消耗堆（未被消耗）**，据此判断“成功消耗” | `Cancelable` 是 init-only；若想允许多选 0 张，改 `new CardSelectorPrefs(prompt, 0, picks)` |
| 同上（所有攻击牌） | `DamageCmd.Attack(...).FromCard(...)`（**不**再设 `DamageProps`） | ⚠️ `AttackCommand.DamageProps` 的 setter 是 private，公开 API 只有 `Unpowered()`（把 `Unpowered` 或进 props）。原生卡牌同样从不设置 props，故默认值应当就是“卡牌攻击” | 若发现力量/虚弱/格挡对伤害不生效 → 说明默认 props 不是 `Move`；此时没有公开 API，只能退回「在 `XueGodCombat.Attack` 里自己乘算力量」或等 BaseLib 补丁 |
| `Core/XueGodPressure.cs` + `Powers/XueGodM4Powers.cs` | `0 → >0` 时回调 `XueGodFlowStatePower.OnPressureEntered(ctx, player)`；`FlowTotal` 统计“获得 + 主动清除” | ✅ 自家代码，编译通过 | 若抽牌触发在抽牌动画中导致卡顿 → 把回调改成排队（`PlayerChoiceContext` 已有，问题不大） |
| `Powers/XueGodM4Powers.cs` | `PowerModel.Flash()`（能力闪一下） | ✅ 在子类里可见（protected） | — |

> 顺带记下两条 M4 期间确认、**会误导后来者**的结论：
> 1. `RelicRarity` 没有 `Boss`，对应档位是 `Ancient`；`Creature` 没有 `IsDead`（用 `CurrentHp` 前后比较判斩杀）。
> 2. `CreatureCmd` 没有 `LoseHp`；掉血请用 `CreatureCmd.Damage(..., ValueProp.Unblockable, ...)`（`走神` 已按此实现）。
