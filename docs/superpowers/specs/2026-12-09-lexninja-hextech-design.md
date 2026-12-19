# LexNinjaHextech Design Specification

- **Date:** 2026-12-09
- **Project Directory:** `LexNinjaHextech`
- **Target Game & Mod Versions:** Windows Steam *Slay the Spire 2* v0.114.0, `LexNinja2` v3.1.2, `HextechRunes` v0.10.4 (`lib/0.114.0/HextechRunes.dll`), `STS2-RitsuLib` (`compat/0.114.0` + `shared`), `BaseLib` (transitive via `LexNinja2`).
- **Hard Dependencies:** `LexNinja2`, `HextechRunes`, `STS2-RitsuLib` (strictly **no** dependency on `LexNinjaLegacyCards`).
- **Languages:** Simplified Chinese (`zhs`) and English (`eng`).

---

## 1. Goals & Scope

Create a standalone, compact, high-craft Hextech augment expansion for the modded character **LexNinja2 (蕾忍)**:

- **19 character-exclusive player Hextech augments** across three tiers: **7 Silver**, **6 Gold**, **6 Prismatic**.
- **2 self-contained easter-egg ("私货") token cards and 2 powers** (`射不尽` / `哦Zombie`, `PeaShooter` / `Zombie`), ported from `LexNinjaLegacyCards` with the STS1 dual-side turn-end bug fixed and STS1 `ninja.jar` power icons reused.
- **1 RitsuLib mod setting toggle (`屏蔽私货` / Disable Easter-Egg Content)** that cleanly hides the 2 easter-egg augments from both gameplay pools and the Hextech pool config UI without breaking existing saves.
- **Reuse existing Hextech relic icons** (1-to-1 thematic mapping to `HextechRunes/images/relics/*.png`) rather than creating custom rune art.

Non-goals:
- No enemy hexes, no custom events, no custom attribute forges, no changes to LexNinja2's regular card reward pool.

---

## 2. Architecture & Integration Contract

### 2.1 Mod Packaging & References
- **Project:** `LexNinjaHextech.csproj` targeting `net9.0`, mirroring `LexNinjaLegacyCards.csproj` (`Private="false"` on all game/mod references).
- **Compile References:**
  - `sts2.dll`, `GodotSharp.dll`, `0Harmony.dll` from `<SteamApps>/common/Slay the Spire 2/data_sts2_windows_x86_64`
  - `LexNinja2.dll` from workshop `3747530622`
  - `HextechRunes.dll` implementation assembly from workshop `3747501308/lib/0.114.0/HextechRunes.dll` (note: root `HextechRunes.dll` is the 42 KB `HextechRunes.Loader` bootstrap; compile against `lib/0.114.0/HextechRunes.dll` so metadata binds to `HextechRunes, Version=1.0.0.0` loaded at runtime, matching `HextechRunesSponsorPack`)
  - `STS2-RitsuLib` (`compat/0.114.0` + `shared`, including Settings) from workshop `3747602295`
- **Manifest (`LexNinjaHextech.json`):** Declares dependencies on `HextechRunes`, `LexNinja2`, and `STS2-RitsuLib` so STS2 topologically initializes Hextech's variant loader before `LexNinjaHextech` registers runes.
- **Build & Pack (`build.ps1` + `assets/pack.gd`):** Builds `LexNinjaHextech.dll`, packs `LexNinjaHextech.pck` via Godot 4.5.1 headless, extracts STS1 original card art (`SheBuJin.png`, `OhZombie.png`) and power icons (`PeaShooter84.png`, `Zombie84.png`) from `ninja.jar` (`<SteamApps>/workshop/content/646570/3468618252/ninja.jar`) with bundled fallback assets in `assets/` if `ninja.jar` is absent.

### 2.2 Hextech Rune Registration & Character Exclusivity
Every augment inherits from a shared abstract base `LexHextechRelicBase : HextechRelicBase`:

- Registered during mod initialization via:
  - `HextechRunesApi.RegisterPlayerRune<TRune>(rarity, PlayerRuneFlags.None, characterPool: null, characterOrder: order, tagKey: tagKey, assetModId: "LexNinjaHextech")`
  - `HextechRunesInterop.SetPlayerRuneCharacter(typeof(TRune), typeof(LexNinja2.LexNinja2Code.Character.LexNinja2))` (for character-weighted rolls and character grouping)
- **Strict exclusivity:** `LexHextechRelicBase` overrides `IsAvailableForPlayer(Player player)` to require `player.Character is LexNinja2.LexNinja2Code.Character.LexNinja2` (and for easter-egg runes, also `!LexHextechSettings.DisableEasterEggContent`).
- **Config UI section heading:** Register a dedicated source title via `HextechRunesInterop.RegisterConfigSectionTitle("LexNinjaHextech", "LEX_NINJA_HEXTECH_SOURCE_TITLE")` (localized in `relic_collection.json` as `蕾忍海克斯拓展` / `LexNinja Hextech`).
- **Icon reuse:** `LexHextechRelicBase` overrides the icon path resolution to point directly to `res://HextechRunes/images/relics/{ExistingIconFile}` (verified against `HextechRelicBase` during implementation; if `HextechRelicBase` requires `assetModId`-owned paths, `build.ps1` can fall back to copying the referenced PNGs from `HextechRunes.pck` into `LexNinjaHextech.pck`, keeping zero hand-drawn art).

### 2.3 RitsuLib Settings Toggle (`屏蔽私货`)
- Register a `SaveScope.Global` settings slot `"settings"` (`settings.json`) via `ModDataStore.For("LexNinjaHextech")` and a matching `SaveScope.Global` `ModSettingsValueBinding<LexHextechConfig, bool>` for `DisableEasterEggContent` (default `false`).
- Register a main-menu settings page via `RitsuLibFramework.RegisterModSettings("LexNinjaHextech", ...)` with toggle label `屏蔽私货` / `Disable Easter-Egg Content` and description explaining that it hides `豌豆射手` and `射不尽形态` from both the Hextech pool and config menu.
- **Dynamic gating behavior when enabled:**
  1. `PeaShooterRune.IsAvailableForPlayer` and `InfinitePeaFormRune.IsAvailableForPlayer` return `false`.
  2. Harmony postfix on `HextechCatalog.IsPlayerRuneTypeShownInUi(Type)` returns `false` for those two types so their rows disappear from Hextech's pool config UI.
  3. Both rune types and both token card/power types remain registered at startup so existing saves containing them never break.

### 2.4 Self-Contained Easter-Egg Cards & Powers
- Cards: `HextechSheBuJin` (`射不尽`) and `HextechOhZombie` (`哦Zombie`), both registered via `[RegisterCard(typeof(TokenCardPool))]` with `CardRarity.Token`, `CanBeGeneratedInCombat => false`, and `CanBeGeneratedByModifiers => false`. Do **not** inherit `LexNinja2Card` (which auto-registers to `LexNinja2CardPool`).
- Powers: `HextechPeaShooterPower` and `HextechZombiePower` (distinct mod-owned IDs, no collision with `LexNinjaLegacyCards`).
- **Card mechanics:**
  - `HextechSheBuJin` (`射不尽`, base cost `0`, Skill, Token): Gains `2` (`3` upgraded) `HextechPeaShooterPower`. Unless owner has `InfinitePeaFormRune`, converts existing `HextechZombiePower` stacks into `HextechPeaShooterPower` and removes `HextechZombiePower` (under `InfinitePeaFormRune`, both buffs stack independently without converting or removing each other). Immediately shoots `2` unpowered random-target damage per stack of `HextechPeaShooterPower`. Plays `LexNinja2` audio `SheBuJin.mp3`.
  - `HextechOhZombie` (`哦Zombie`, base cost `0`, Skill, Token): Gains `2` (`3` upgraded) `HextechZombiePower`. Unless owner has `InfinitePeaFormRune`, converts existing `HextechPeaShooterPower` stacks into `HextechZombiePower` and removes `HextechPeaShooterPower` (under `InfinitePeaFormRune`, both buffs stack independently without converting or removing each other). Immediately gains `2 × stacks` unpowered Block. Plays `LexNinja2` audio `OhZombie.mp3`.
- **Bug fixes in `HextechPeaShooterPower` & `HextechZombiePower`:**
  - `BeforeSideTurnEnd`: explicitly guard `if (side != Owner.Side) return;` so it fires **only** at the end of the player's turn (fixing the legacy bug where enemy turn-end also triggered it).
  - `ShitPower` easter-egg multiplier: compute `int dmg = Owner.HasPower<ShitPower>() ? 4 : 2;` per trigger instead of cumulatively mutating `EndTurnDamage *= 2`.
  - Under `InfinitePeaFormRune` (`射不尽形态`), `HextechZombiePower` also grants `2 × stacks` unpowered Block at player turn end (so both PeaShooter shots and Zombie block trigger every player turn end without removing each other).
- **Art & icons:** Card portraits from STS1 `ninja.jar` (`img/cards_Ninja/SheBuJin.png`, `OhZombie.png`); power icons from STS1 `ninja.jar` (`img/powers_Ninja/PeaShooter84.png`, `Zombie84.png`), with fallback copies packed in `assets/`.

---

## 3. Complete Augment Specification (19 Augments)

### 3.1 Silver Tier (7 Augments)

| # | Class Name | ZH / EN Name | Effect Specification | Technical Hook & Edge Cases | Hextech Icon Reuse |
|---|---|---|---|---|---|
| 1 | `YiCutUpgradeRune` | **升级：一字切** / `Upgrade: Yi Cut` | Playing `一字切` or `影分身十字斩` grants **1 蕾克拉** for each enemy hit (per damage hit). | Hook attack/damage resolution where `cardSource` is `Cards.Basics.YiCut` or `Cards.Ancients.ShadeCrossSlash`; grant 1 `LexKela` per hit enemy (`TotalDamage >= 0` on valid target). Inactive `YiCut` deals no hit and grants 0. | `sweepingBladeRune.png` |
| 2 | `ShakeHandsUpgradeRune` | **升级：握握手** / `Upgrade: Shake Hands` | `握握手，握握双手` no longer applies `虚弱` to you, and grants **1 additional 蕾克拉**. | Harmony transpiler on `AccessTools.AsyncMoveNext(ShakeShakeHands.OnPlay)` to skip `CommonActions.ApplySelf<WeakPower>` when owner holds this rune (preserves Artifact and enemy Weak). Grant +1 `LexKela` in `AfterCardPlayed` for `ShakeShakeHands`. | `bigHandsRune.png` |
| 3 | `SleeveLanBladeRune` | **袖里藏岚** / `Sleeve of Gale` | Every **3** `刀系忍术` cards played adds **1 `岚刀`** to your hand. | Counter persists across turns within each combat (reset on combat start, displayed on relic counter). Uses `NinjaHelper.IsBladeRenShu(card)`. `LanBlade` itself has `Blade` tag and increments the counter normally. | `chainInSleeveRune.png` |
| 4 | `FuelSavingRune` | **节能减排** / `Fuel Saving` | The first `科学忍具` card you play each turn does not spend `蕾克拉`. | Track per-owner per-turn flag; intercept `ScienceSingleton.AfterCardPlayed`'s `LexKela.Spend(owner, 1, card)` call on the first Science card played each turn (even if Kela was 0). Does not waive separate Ninjutsu costs on that card. | `adaptiveCapacitorRune.png` |
| 5 | `NinjutsuMomentumRune` | **忍术蓄势** / `Ninjutsu Momentum` | Whenever you gain `蕾克拉`, gain equal **`活力`** (`VigorPower`). | Implement `ISecondaryResourceHookListener.AfterSecondaryResourceChanged`: filter `context.Player == Owner`, `context.Definition.Id == LexKela.Id`, `context.Delta > 0`, `context.Reason == SecondaryResourceChangeReason.Gain`; apply `VigorPower` equal to `context.Delta`. | `chargeUpRune.png` |
| 6 | `NinjaDeliveryRune` | **忍者外卖** / `Ninja Delivery` | At the start of combat, add **1 random ninja food** card to your hand. | Uses the exact same `TokenCardPool` + `NinjaTags.Food` + `CardFactory.GetDistinctForCombat` pattern as `Relics.KFC` and `Cards.Commons.GodAndBuddha`. | `breadAndButterRune.png` |
| 7 | `PeaShooterRune` *(Easter Egg)* | **豌豆射手** / `Pea Shooter` | Upon pickup, permanently add **1 0-cost `射不尽`** (`HextechSheBuJin`) to your deck. | Gated by `!DisableEasterEggContent` + hidden in config UI when toggled on. Adds card in `AfterObtained()` via `CardPileCmd.Add(..., PileType.Deck)`. | `sowUpgradeRune.png` |

### 3.2 Gold Tier (6 Augments)

| # | Class Name | ZH / EN Name | Effect Specification | Technical Hook & Edge Cases | Hextech Icon Reuse |
|---|---|---|---|---|---|
| 8 | `AngrySnakeBiteUpgradeRune` | **升级：豪蛇怒咬** / `Upgrade: Angry Snake Bite` | Your `豪蛇怒咬` triggers its **忍术** without spending `蕾克拉` (0 cost), and its generated copy is shuffled into your **draw pile** instead of discard pile. | (1) `ISecondaryResourceCostModifier` returns `0` for `Cards.Commons.AngrySnakeBite`'s `"renShu"` line so its Ninjutsu always activates free. (2) Patch `AngrySnakeBite.OnPlay` (transpiler/redirect on `CardPileCmd.AddGeneratedCardToCombat` target pile) to send the clone to `PileType.Draw` at `CardPilePosition.Random` when owner holds this rune. | `snakebiteUpgradeRune.png` |
| 9 | `IAmSandWallRune` | **我是沙壁** / `I Am Sand Wall` | At the start of your turn, whenever `沙壁` grants you Block, deal damage equal to the **Block gained** to all enemies. | Wrap `CreatureCmd.GainBlock` inside `Powers.SandWall.AfterPlayerTurnStart` async state machine; if owner holds this rune and returned Block > 0, deal that amount as `ValueProp.Unpowered` damage to all hittable enemies. Synergizes positively with `寒砂碧泪凝`. | `unmovableMountainRune.png` |
| 10 | `IndustrialRevolutionRune` | **工业革命** / `Industrial Revolution` | Whenever you play a `科学忍具` card, gain **4 Block** for each point of energy cost reduced by `蕾克拉`. | Capture `max(0, before) - max(0, after)` from `ScienceSingleton.TryModifyEnergyCostInCombat` during `CardModel.SpendResources()` for that card play; grant `4 × reduced` unpowered Block in `AfterCardPlayed`. | `tankEngineRune.png` |
| 11 | `HandBladeHarmonyRune` | **手刀合璧** / `Hand & Blade Harmony` | Whenever you alternate playing `手系忍术` and `刀系忍术` cards, draw **1 card**. | Track per-turn last played style (`None`, `Hand`, `Blade`, `Both`). A card alternates if `(prev == Hand && isBlade) || (prev == Blade && isHand) || (prev == Both && (isHand || isBlade))`. When both `isHand && isBlade` (e.g., via `万术归宗`), update `prev` to `Both` so any Hand/Blade continues the chain! Non-Hand/non-Blade cards do not reset the tracker. | `masterOfDualityRune.png` |
| 12 | `SharpenBladeRune` | **磨刀不误砍柴工** / `Hone the Edge` | Whenever you play a `刀系忍术` card in combat, gain **1 `磨刀`** (`Powers.BladePowerUp`). | Hook `AfterCardPlayed` when `NinjaHelper.IsBladeRenShu(play.Card)` is true; apply `1` stack of `Powers.BladePowerUp` (boosts all Blade attacks including `岚刀`). | `swordsmanshipRune.png` |
| 13 | `CrazyThursdayVipRune` | **疯狂星期四 VIP** / `Crazy Thursday VIP` | At the start of each turn, add **1 random ninja food** card to your hand. Whenever you play a ninja food card, gain **1 Strength**. | Turn-start generation uses `TokenCardPool` + `NinjaTags.Food`; `AfterCardPlayed` checks `play.Card.Tags.Contains(NinjaTags.Food)` and applies `1` `StrengthPower`. | `goldCardCustomerRune.png` |

### 3.3 Prismatic Tier (6 Augments)

| # | Class Name | ZH / EN Name | Effect Specification | Technical Hook & Edge Cases | Hextech Icon Reuse |
|---|---|---|---|---|---|
| 14 | `AllArtsUnifiedRune` | **万术归宗** / `All Arts Unified` | Your `手系忍术` and `刀系忍术` cards count as **both**, and your `科学忍具` cards also count as both `手系忍术` and `刀系忍术`. (Non-Science cards do **not** gain the `科学忍具` keyword.) | Use STS2 native `TryModifyKeywordsInCombat(CardModel card, ISet<CardKeyword> keywords)`: read `keywords` directly (never re-enter `card.Keywords`); if `card.Owner == Owner` and `keywords` contains `Hand`, `Blade`, or `Science` (or card has `OstyAttack`/`HandOfGreed`/`Shiv`), add both `NinjaKeyword.Hand` and `NinjaKeyword.Blade`. Zero unwanted cost reduction or Kela drain. | `myriadManifestationsRune.png` |
| 15 | `DoubleCastRune` | **双重咏唱** / `Double Cast` | Whenever you play a card that triggers **忍术**, **replay it 1 time** (without spending additional `蕾克拉`). | Hook native `ModifyCardPlayCount(CardModel card, Creature? target, int count)`: when `card.Owner == Owner` and the play's Ritsu secondary-resource ledger has `"renShu"` activated (or check in the card play planning/replay pipeline cleanly so Ritsu reuses the same paid ledger without charging Kela twice). Note: verify during implementation whether `ModifyCardPlayCount` runs before or after ledger commit — if before, evaluate affordability via `SecondaryResourcePaymentResolver.Plan(card)` and ensure the replay shares the single committed payment. | `echoRune.png` |
| 16 | `InfiniteChakraRune` | **无限查克拉** / `Infinite Chakra` | Triggering **忍术** no longer spends `蕾克拉` (you must still have enough `蕾克拉` to meet the requirement). | Patch `SecondaryResourcePaymentResolver.ResolveLine`: for lines with key `"renShu"` / `LexKela.Id` owned by a player holding this rune, if the line is activated (player meets threshold / X > 0), keep `Activated = true` and `CapturedValue` intact (preserving X-cost cards like `哈利路小旋风` and `元神旋风术`), and set `AmountToSpend = 0`. Does not affect `科学忍具`'s separate 1-Kela spend. | `overflowRune.png` |
| 17 | `GrandmasterShinobiRune` | **上上上忍** / `Grandmaster Shinobi` | Whenever you alternate playing `手系忍术` and `刀系忍术`, draw **1 card**, and the next non-X card of the **opposite** style you play this turn costs **0 energy**. | Uses the same alternation tracker as `手刀合璧` (and stacks cleanly if both are held!). Sets a per-turn pending 0-cost buff for `NextHandFree` or `NextBladeFree` (or `NextHandOrBladeFree` if triggered by a dual-tagged card), applied via `TryModifyEnergyCostInCombat` (`modifiedCost = 0m`) and consumed when a matching non-X card is played (energy-X cards leave the discount armed). | `bladeWaltzRune.png` |
| 18 | `RepeaterRune` | **复读机** / `Repeater` | Whenever you play a card with the **same name** as the previous card you played, gain **1 Energy**, **1 蕾克拉**, and draw **1 card** (up to **5 times per turn**). | Mirrors `BlackSnakeHeartPower`: store last played `CardModel` type in combat state (`currentCard.GetType() == lastCard.GetType()`), reset per-turn trigger counter (cap 5) at turn start. Relic counter shows remaining/current triggers. | `mirrorReflectionRune.png` |
| 19 | `InfinitePeaFormRune` *(Easter Egg)* | **射不尽形态** / `Endless Pea Form` | At the start of combat, add a **0-cost `射不尽+`** and a **0-cost `哦Zombie+`** to your hand. Your `豌豆射手` and `僵尸` no longer remove each other, and both trigger at the end of your turn. | Gated by `!DisableEasterEggContent` + hidden in config UI when toggled on. Creates upgraded `HextechSheBuJin` and `HextechOhZombie` (non-Exhaust, persist in deck cycle for that combat) in `AfterCombatStart` / turn 1 start. Disables mutual removal in both cards and enables turn-end Block trigger on `HextechZombiePower`. | `orbSymbiosisRune.png` |

---

## 4. Verification & Delivery Plan

1. **Plan Approval & Implementation Workflow** (following user's `AGENTS.md` / `COMMANDER_HANDOFF.md` CSA protocol):
   - Use `cli-subagents` MCP tools on `backup` / `account_LE` (never `primary`, never `claude`).
   - **Plan Approver** (`gpt-6.2-astra`, `high`, `read`) reviews the implementation plan before coding.
   - **Implementer** (`gpt-6.2-sol`, `high`, `edit`) scaffolds `LexNinjaHextech`, implements all 19 runes, 2 easter-egg cards/powers, settings toggle, localization (`zhs` + `eng`), and `build.ps1` / Godot PCK pack script, then builds and runs a reflection/runtime smoke test.
   - **Independent Code Reviewer** (`gpt-6.2-astra`, `high`, `read`) audits the implementation for hook bugs, multiplayer/save safety, and spec compliance before delivery.
2. **Build & Smoke Verification:**
   - Clean `dotnet build -c Release` against STS2 v0.114.0, `LexNinja2` v3.1.2, `HextechRunes` v0.10.4, `STS2-RitsuLib`.
   - Godot 4.5.1 headless PCK creation with verified `zhs`/`eng` localization JSONs, STS1 `ninja.jar` card/power art extraction (plus fallback test).
   - Automated metadata/smoke verification checking all 19 rune registrations, icon paths, localization keys, `IsAvailableForPlayer` exclusivity, and `DisableEasterEggContent` gating.
   - Copy built `LexNinjaHextech` folder into STS2 `mods/` for user in-game verification if requested.
