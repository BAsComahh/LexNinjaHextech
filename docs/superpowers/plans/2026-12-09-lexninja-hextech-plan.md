# LexNinjaHextech Implementation Plan (Rev 2 — Plan Approver Revisions Applied)

> **For agentic workers:** Follow the user's `AGENTS.md` check-and-balance workflow: Plan Approver (`gpt-6.2-astra`, `high`, `read`) approves this plan before Implementer (`gpt-6.2-sol`, `high`, `edit`) writes code, followed by Independent Code Reviewer (`gpt-6.2-astra`, `high`, `read`).

**Goal:** Build the standalone STS2 v0.114.0 Hextech augment expansion mod `LexNinjaHextech` for `LexNinja2`, delivering 19 character-exclusive augments (7 Silver, 6 Gold, 6 Prismatic), 2 self-contained easter-egg token cards/powers (`射不尽` & `哦Zombie`) with STS1 `ninja.jar` art/icons and bug fixes, direct Hextech relic icon reuse, bilingual localization (`zhs` + `eng`), a `STS2-RitsuLib` global toggle (`屏蔽私货` / Disable Easter-Egg Content), plus package and runtime smoke verification.

**Architecture:** Standalone `.NET 9` + Godot 4.5.1 PCK mod depending on `LexNinja2` (`>= 3.1.2`), `HextechRunes` (`>= 0.10.4`, compiling against `lib/0.114.0/HextechRunes.dll` with `Private="false"`), and `STS2-RitsuLib` (`>= 0.6.18`, importing `RitsuLib.References.props` with `RitsuLibReferenceTarget=0.114.0`). Zero dependency on `LexNinjaLegacyCards`. STS2 `ModManager.SortModList` initializes declared dependencies synchronously before `LexNinjaHextech`, so no loader waiter is required.

**Tech Stack:** C# (.NET 9 via `%TEMP%\lex-dotnet9\dotnet.exe` or `-Dotnet`), Godot 4.5.1 headless (`%TEMP%\lex-godot\Godot_v4.5.1-stable_win64_console.exe` or `-Godot`), `0Harmony`, `STS2-RitsuLib` 0.6.18, `HextechRunes` 0.10.4, `LexNinja2` 3.1.2, PowerShell (`build.ps1`), Python (`tests/test_package.py`), and conditional `HEXTECH_SMOKE_TEST` (`tests/RuntimeSmoke.cs`).

## Global Constraints

- Target STS2 `v0.114.0` (`D:/steam/steamapps/common/Slay the Spire 2/data_sts2_windows_x86_64`), `LexNinja2` `v3.1.2` (`workshop/content/2868840/3747530622`), `HextechRunes` `0.10.4` (`workshop/content/2868840/3747501308/lib/0.114.0/HextechRunes.dll`), `STS2-RitsuLib` `0.6.18` (`workshop/content/2868840/3747602295`).
- Manifest (`LexNinjaHextech.json`) declares dependencies:
  - `{ "id": "HextechRunes", "min_version": "0.10.4" }`
  - `{ "id": "LexNinja2", "min_version": "3.1.2" }`
  - `{ "id": "STS2-RitsuLib", "min_version": "0.6.18" }`
- Zero dependency on `LexNinjaLegacyCards`.
- All 19 runes directly reuse existing Hextech icons by overriding `public override string PackedIconPath` and `protected override string BigIconPath` to `res://HextechRunes/images/relics/<existing>.png` (all 19 filenames and `.import` entries verified in `HextechRunes.pck`; no PNG extraction/duplication). Keep `assetModId: "LexNinjaHextech"` for source grouping.
- Easter-egg cards (`射不尽`, `哦Zombie`) live in `TokenCardPool` (`CardRarity.Token`, `CanBeGeneratedInCombat = false`, `CanBeGeneratedByModifiers = false`) with STS1 `ninja.jar` card art (`img/cards_Ninja/SheBuJin.png`, `OhZombie.png`) and power icons (`img/powers_Ninja/PeaShooter84.png`, `Zombie84.png`), plus bundled fallback PNGs in `assets/LexNinjaHextech/art/`.
- `屏蔽私货` (`DisableEasterEggContent`) lives in `STS2-RitsuLib` main-menu settings (`SaveScope.Global` for both store and binding) and hides `PeaShooterRune` & `InfinitePeaFormRune` from candidate offers and `HextechCatalog.IsPlayerRuneTypeShownInUi(Type)` while keeping both types registered for save compatibility.
- Bilingual localization (`zhs` and `eng`) following exact table conventions:
  - `relics.json`: `<ModelDb.GetId(type).Entry>.title`, `.description`, `.flavor` (slugified class names, e.g. `YI_CUT_UPGRADE_RUNE.title`).
  - `relic_collection.json`: `LEX_NINJA_HEXTECH_SOURCE_TITLE` and `HEXTECH_POOL.LEX_NINJA`.
  - `cards.json` & `powers.json`: Ritsu `MOD_CATEGORY_TYPENAME` entries (e.g. `LEX_NINJA_HEXTECH_CARD_HEXTECH_SHE_BU_JIN.title`, `LEX_NINJA_HEXTECH_POWER_HEXTECH_PEA_SHOOTER_POWER.description` / `.smartDescription`).
  - `settings_ui.json`: exact keys passed to `ModSettingsText.LocString("settings_ui", key, fallback)` (`.title`, `.description`, plus page & section heading keys).

---

## File Map

- `LexNinjaHextech/LexNinjaHextech.csproj`
- `LexNinjaHextech/LexNinjaHextech.json`
- `LexNinjaHextech/LexHextechMod.cs`
- `LexNinjaHextech/LexHextechSettings.cs`
- `LexNinjaHextech/LexHextechRelicBase.cs`
- `LexNinjaHextech/Runes/SilverRunes.cs`
- `LexNinjaHextech/Runes/GoldRunes.cs`
- `LexNinjaHextech/Runes/PrismaticRunes.cs`
- `LexNinjaHextech/Patches/LexHextechPatches.cs`
- `LexNinjaHextech/EasterEgg/EasterEggCards.cs`
- `LexNinjaHextech/EasterEgg/EasterEggPowers.cs`
- `LexNinjaHextech/tests/RuntimeSmoke.cs` (compiled when `HEXTECH_SMOKE_TEST` is defined)
- `LexNinjaHextech/tests/test_package.py`
- `LexNinjaHextech/assets/project.godot` & `LexNinjaHextech/assets/pack.gd`
- `LexNinjaHextech/assets/LexNinjaHextech/localization/{zhs,eng}/{relics,cards,powers,settings_ui,relic_collection}.json`
- `LexNinjaHextech/assets/LexNinjaHextech/art/{SheBuJin,OhZombie,PeaShooter84,Zombie84}.png`
- `LexNinjaHextech/build.ps1`
- `LexNinjaHextech/README.md`

---

## Tasks

### Task 1: Project Scaffold, Mod Bootstrap, Settings & Hextech Base
**Files:** `LexNinjaHextech.csproj`, `LexNinjaHextech.json`, `LexHextechMod.cs`, `LexHextechSettings.cs`, `LexHextechRelicBase.cs`

1. `LexNinjaHextech.csproj`: target `net9.0`, `Private="false"` on `sts2.dll`, `GodotSharp.dll`, `0Harmony.dll`, `LexNinja2.dll`, `HextechRunes` (`lib/0.114.0/HextechRunes.dll`), and import `$(RitsuDir)/RitsuLib.References.props` with `RitsuLibReferenceTarget=0.114.0` (falling back cleanly to explicit `compat/0.114.0` + `shared` refs if needed). Support `HEXTECH_SMOKE_TEST` conditional compilation symbol.
2. `LexHextechSettings`: register `SaveScope.Global` slot `"settings"` (`settings.json`) and matching `SaveScope.Global` `ModSettingsValueBinding<LexHextechConfig, bool>` for `DisableEasterEggContent` (default `false`); register RitsuLib main-menu page with localized page title, section title, and `屏蔽私货` / `Disable Easter-Egg Content` toggle.
3. `LexHextechRelicBase : HextechRelicBase`:
   - `protected abstract string HextechIconFile { get; }`
   - `public override string PackedIconPath => $"res://HextechRunes/images/relics/{HextechIconFile}";`
   - `protected override string BigIconPath => $"res://HextechRunes/images/relics/{HextechIconFile}";`
   - `protected virtual bool IsEasterEgg => false;`
   - `public override bool IsAvailableForPlayer(Player player)` requires `player.Character is LexNinja2.LexNinja2Code.Character.LexNinja2 && (!IsEasterEgg || !LexHextechSettings.DisableEasterEggContent)`.
   - Shared helpers:
     - `AddRandomNinjaFoodToHand(Player owner)`: exact `KFC` / `GodAndBuddha` pattern using unlocked `TokenCardPool` filtered by `c.Tags.Contains(NinjaTags.Food)` + `CardFactory.GetDistinctForCombat(owner, candidates, 1, owner.RunState.Rng.CombatCardGeneration)`.
     - `HandBladeStyleTracker`: independent per-relic per-turn tracker (`None`, `Hand`, `Blade`, `Both`) checking `NinjaHelper.IsHandRenShu(card)` and `NinjaHelper.IsBladeRenShu(card)`; non-matching cards do not reset; dual-tagged `Both` plays alternate with any prior `Hand`/`Blade`/`Both` and set state to `Both`.
4. `LexHextechMod.Initialize()`:
   - `ModTypeDiscoveryHub.RegisterModAssembly(Id, Assembly.GetExecutingAssembly())`.
   - Initialize `LexHextechSettings`.
   - Validate and cache all reflection handles (including `SecondaryResourcePlayLedgerRuntime.ActiveBindingScopes` and internal `HextechCatalog.IsPlayerRuneTypeShownInUi(Type)`).
   - Register all 19 runes via:
     - `HextechRunesApi.RegisterPlayerRune<TRune>(rarity, PlayerRuneFlags.None, characterPool: null, characterOrder: order, tagKey: tagKey, assetModId: Id)`
     - `HextechRunesInterop.SetPlayerRuneCharacter(typeof(TRune), typeof(LexNinja2.LexNinja2Code.Character.LexNinja2))`
     - `HextechRunesInterop.SetPlayerRunePoolLabel(typeof(TRune), "LEX_NINJA")`
   - Call `HextechRunesInterop.RegisterConfigSectionTitle(Id, "LEX_NINJA_HEXTECH_SOURCE_TITLE")`.
   - Apply all Harmony patches in `LexHextechPatches`.
   - Under `#if HEXTECH_SMOKE_TEST`, schedule `RuntimeSmoke`.

### Task 2: Self-Contained Easter-Egg Cards & Powers (`射不尽`, `哦Zombie`)
**Files:** `EasterEgg/EasterEggCards.cs`, `EasterEgg/EasterEggPowers.cs`

1. Define `[RegisterPower(Inherit = true)] public abstract class HextechEasterEggPower : ModPowerTemplate` with `PowerType.Buff`, `PowerStackType.Counter`, and STS1 icon asset loader (`res://LexNinjaHextech/original/{Name}84.res`, fallback `res://LexNinjaHextech/art/{Name}84.res`).
2. `HextechPeaShooterPower.BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)`:
   - Guard **`if (side != Owner.Side || !participants.Contains(Owner)) return;`** (prevents both enemy-turn triggers and teammate extra-turn triggers).
   - Recompute `int damage = Owner.HasPower<ShitPower>() ? 4 : 2;` each trigger (non-cumulative).
   - Play `ShootOnThis.mp3` via `NinjaAudio` and deal `damage` unpowered random-target damage `Amount` times.
   - Keep immediate `Shoot(context, 2)` at 2 damage per stack.
3. `HextechZombiePower.BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)`:
   - Guard **`if (side != Owner.Side || !participants.Contains(Owner)) return;`**.
   - If `Owner.Player` owns `InfinitePeaFormRune`, flash and grant `Amount * 2` unpowered Block.
4. `HextechSheBuJin` & `HextechOhZombie`:
   - Both `[RegisterCard(typeof(TokenCardPool))]`, `CardRarity.Token`, base cost `0`, `CardType.Skill`, `TargetType.Self`, `CanBeGeneratedInCombat => false`, `CanBeGeneratedByModifiers => false`.
   - Upgrade increases stack gain from `2` to `3`.
   - When owner does **not** hold `InfinitePeaFormRune`, convert and remove opposite power; when owner **holds** `InfinitePeaFormRune`, stack own power independently without converting or removing the opposite power.
   - Immediately shoot (`2` dmg × `PeaShooter` stacks) / grant Block (`2` × `Zombie` stacks) and play `SheBuJin.mp3` / `OhZombie.mp3`.
   - Portraits load from `res://LexNinjaHextech/original/{SheBuJin|OhZombie}.res` with fallback `res://LexNinjaHextech/art/{SheBuJin|OhZombie}.res`.

### Task 3: Silver Tier Augments (7 Runes)
**Files:** `Runes/SilverRunes.cs`, `Patches/LexHextechPatches.cs`

1. `YiCutUpgradeRune` (`sweepingBladeRune.png`): Override `AfterDamageGiven(PlayerChoiceContext, Creature? dealer, DamageResult, ValueProp, Creature target, CardModel? cardSource)`; when `dealer == Owner.Creature`, `target.Side != Owner.Creature.Side`, and `cardSource is Cards.Basics.YiCut or Cards.Ancients.ShadeCrossSlash`, grant `1` `LexKela` (counts blocked and lethal hits; inactive `YiCut` makes 0 attacks, inactive `ShadeCrossSlash` makes 1, active `ShadeCrossSlash` makes 3).
2. `ShakeHandsUpgradeRune` (`bigHandsRune.png`): Async `MoveNext` transpiler on `Cards.Basics.ShakeShakeHands.OnPlay` replaces `CommonActions.ApplySelf<WeakPower>(choiceContext, card, false)` with `Task.FromResult<WeakPower?>(null)` when owner holds this rune (preserving Artifact, existing self-Weak, enemy Weak, and normal Kela gain). `AfterCardPlayed` grants `+1` `LexKela` for owner's `ShakeShakeHands`.
3. `SleeveLanBladeRune` (`chainInSleeveRune.png`): Combat-scoped counter (reset at combat start, displayed on relic); every `3` owner cards matching `NinjaHelper.IsBladeRenShu(play.Card)` adds `1` `Cards.Tokens.LanBlade` to hand (`LanBlade` has `Blade` keyword and increments normally).
4. `FuelSavingRune` (`adaptiveCapacitorRune.png`): Track per-owner per-turn `Science` play count (reset at owner turn start); Harmony patch on `ScienceSingleton.AfterCardPlayed` skips `LexKela.Spend(owner, 1, card)` on the owner's first Science card played each turn (consuming the allowance even if current Kela is 0, leaving Ninjutsu costs intact).
5. `NinjutsuMomentumRune` (`chargeUpRune.png`): Implement `ISecondaryResourceHookListener.AfterSecondaryResourceChanged(SecondaryResourceChangeContext context)`; when `context.Player == Owner && context.Definition.Id == LexKela.Id && context.Delta > 0 && context.Reason == SecondaryResourceChangeReason.Gain`, apply `context.Delta` `VigorPower`.
6. `NinjaDeliveryRune` (`breadAndButterRune.png`): Override owner-filtered `AfterPlayerTurnStart`; when `IsOwnersFirstTurn`, call `AddRandomNinjaFoodToHand(Owner)`.
7. `PeaShooterRune` (`sowUpgradeRune.png`, `IsEasterEgg => true`): Override `AfterObtained()`: create `Owner.RunState.CreateCard<HextechSheBuJin>(Owner)` and add permanently to `PileType.Deck` via `CardPileCmd.Add`.

### Task 4: Gold Tier Augments (6 Runes)
**Files:** `Runes/GoldRunes.cs`, `Patches/LexHextechPatches.cs`

1. `AngrySnakeBiteUpgradeRune` (`snakebiteUpgradeRune.png`):
   - Harmony **prefix** on `SecondaryResourcePaymentResolver.ResolveLine`: when `player` holds this rune, `card is Cards.Commons.AngrySnakeBite`, `definition.Id == LexKela.Id`, `use.Id == "renShu"`, and `use.Kind == SecondaryResourceUseKind.OptionalSpend`, replace `ref SecondaryResourcePlayUse use` with `use = use with { Cost = SecondaryResourceCost.Free }` so its optional line activates at 0 Kela without affecting other lines.
   - Harmony transpiler on `AngrySnakeBite.OnPlay` async `MoveNext`: redirect `CardPileCmd.AddGeneratedCardToCombat(CardModel, PileType, Player?, CardPilePosition)` from `(PileType.Discard, ...)` to `(PileType.Draw, CardPilePosition.Random)` when owner holds this rune, preserving unconditional clone creation before Ninjutsu check.
2. `IAmSandWallRune` (`unmovableMountainRune.png`):
   - Harmony patch wrapping `CreatureCmd.GainBlock(Creature, decimal, ValueProp, CardPlay?, bool)` inside `Powers.SandWall.AfterPlayerTurnStart` async `MoveNext`: await the call, preserve the subsequent `BuildSandWallPower` decay logic, and when owner holds this rune and returned Block > 0, deal that exact amount as `ValueProp.Unpowered` damage to all hittable enemies.
3. `IndustrialRevolutionRune` (`tankEngineRune.png`):
   - Capture the clamped Science reduction `max(0, before) - max(0, after)` **strictly scoped around `EnergyCost.GetAmountToSpend()` inside `CardModel.SpendResources()`** (ignoring preview queries, autoplay without energy payment, and energy-X cards); store keyed to that card play payment and award `4 × reduced` unpowered Block **once** per payment (not duplicated by native replays of the same payment).
4. `HandBladeHarmonyRune` (`masterOfDualityRune.png`):
   - Uses its own `HandBladeStyleTracker` (reset on owner turn start); on each valid alternation, draw `1` card.
5. `SharpenBladeRune` (`swordsmanshipRune.png`):
   - On `AfterCardPlayed` for owner's card where `NinjaHelper.IsBladeRenShu(play.Card)` is true, apply `1` stack of `Powers.BladePowerUp`.
6. `CrazyThursdayVipRune` (`goldCardCustomerRune.png`):
   - Owner-filtered `AfterPlayerTurnStart` (after hand draw): call `AddRandomNinjaFoodToHand(Owner)`.
   - `AfterCardPlayed`: when `play.Card.Owner == Owner && play.Card.Tags.Contains(NinjaTags.Food)`, apply `1` `StrengthPower`.

### Task 5: Prismatic Tier Augments (6 Runes)
**Files:** `Runes/PrismaticRunes.cs`, `Patches/LexHextechPatches.cs`

1. `AllArtsUnifiedRune` (`myriadManifestationsRune.png`):
   - Override `TryModifyKeywordsInCombat(CardModel card, ISet<CardKeyword> keywords)`: when `card.Owner == Owner`, inspect `keywords` directly (never re-enter `card.Keywords`), plus `card is HandOfGreed`, `card.Tags.Contains(CardTag.OstyAttack)`, `card.Tags.Contains(CardTag.Shiv)`. If card is Hand, Blade, or Science, add both `NinjaKeyword.Hand` and `NinjaKeyword.Blade` independently (never add `NinjaKeyword.Science`).
2. `DoubleCastRune` (`echoRune.png`):
   - Override `int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)`: when `card.Owner == Owner`, look up the **current scoped ledger** via cached+validated reflection on `SecondaryResourcePlayLedgerRuntime.ActiveBindingScopes` (`TryGetValue(card, out scopes)` → last scope's `Ledger`). If a scope exists and `ledger.Activated("renShu")` is true, return `playCount + 1`; otherwise return `playCount`.
   - Because `ModifyCardPlayCount` runs once per `OnPlayWrapper` after RitsuLib commits payment and before `CardPlay` binding, this works even when the play spent the last Kela, preserves X values across both plays, avoids double-charging Kela, and never triggers recursive loops.
3. `InfiniteChakraRune` (`overflowRune.png`):
   - Harmony **postfix** on `SecondaryResourcePaymentResolver.ResolveLine` (omitting internal `freeMode` parameter, using `ref SecondaryResourcePaymentLine __result`): when `player` holds this rune, `definition.Id == LexKela.Id`, `use.Id == "renShu"`, `use.Kind == SecondaryResourceUseKind.OptionalSpend`, and `__result.Activated` is true, set `__result = __result with { AmountToSpend = 0 }`. Preserves `Activated` and `Value` for both fixed-cost and X-cost Ninjutsu (`HolyLittleStorm`, `GenshinStorm`), and leaves `Science` 1-Kela spend untouched.
4. `GrandmasterShinobiRune` (`bladeWaltzRune.png`):
   - Independent `HandBladeStyleTracker` (stacks with `HandBladeHarmonyRune`).
   - Per-turn armed discount enum (`None`, `NextHandFree`, `NextBladeFree`, `NextHandOrBladeFree`), cleared at turn end.
   - `TryModifyEnergyCostInCombat`: pure side-effect-free hook returning `bool` and writing `modifiedCost = 0m` when card is owned by `Owner`, is a non-X energy card, and matches the currently armed discount. Matching energy-X plays leave the armed discount intact.
   - On play: **first** check and consume any previously armed discount matched by a non-X played card; **then** evaluate alternation — if alternated, draw `1` card and arm the next opposite-style discount (`NextBladeFree` after Hand, `NextHandFree` after Blade, `NextHandOrBladeFree` after dual-tagged `Both`).
5. `RepeaterRune` (`mirrorReflectionRune.png`):
   - Tracks `Type? _lastPlayedCardType` (persists across turns within combat, cleared at combat start) and `int _triggersThisTurn` (reset to `0` at owner turn start, cap `5`, exposed via relic counter).
   - On `AfterCardPlayed` for `play.Card.Owner == Owner`: capture `bool matched = _lastPlayedCardType == play.Card.GetType() && _triggersThisTurn < 5;`, **immediately** update `_lastPlayedCardType = play.Card.GetType()` and reserve `if (matched) _triggersThisTurn++` **before** awaiting `PlayerCmd.GainEnergy(1, Owner)`, `LexKela.Gain(Owner, 1, this)`, and `CardPileCmd.Draw(context, 1, Owner)`.
6. `InfinitePeaFormRune` (`orbSymbiosisRune.png`, `IsEasterEgg => true`):
   - Owner-filtered `AfterPlayerTurnStart`: when `IsOwnersFirstTurn`, create `HextechSheBuJin` and `HextechOhZombie` via `CombatState.CreateCard<...>(Owner)`, upgrade both via `CardCmd.Upgrade`, and add both to hand via `CardPileCmd.AddGeneratedCardToCombat(..., PileType.Hand, Owner)`.
   - Enables coexistence in `EasterEggCards` and turn-end Block in `HextechZombiePower`.

### Task 6: Assets, Localization, Build Pipeline, Package Test & Runtime Smoke Test
**Files:** `assets/project.godot`, `assets/pack.gd`, `assets/LexNinjaHextech/localization/{zhs,eng}/*.json`, `assets/LexNinjaHextech/art/*.png`, `build.ps1`, `tests/test_package.py`, `tests/RuntimeSmoke.cs`, `README.md`

1. Localization (`zhs` and `eng`):
   - `relics.json`: `.title`, `.description`, `.flavor` for all 19 slugified rune IDs.
   - `relic_collection.json`: `LEX_NINJA_HEXTECH_SOURCE_TITLE` and `HEXTECH_POOL.LEX_NINJA`.
   - `cards.json`: `LEX_NINJA_HEXTECH_CARD_HEXTECH_SHE_BU_JIN.*` and `LEX_NINJA_HEXTECH_CARD_HEXTECH_OH_ZOMBIE.*`.
   - `powers.json`: `LEX_NINJA_HEXTECH_POWER_HEXTECH_PEA_SHOOTER_POWER.*` and `LEX_NINJA_HEXTECH_POWER_HEXTECH_ZOMBIE_POWER.*` (`.title`, `.description`, `.smartDescription`).
   - `settings_ui.json`: page title, section heading, toggle `.title` & `.description` (`屏蔽私货` / `Disable Easter-Egg Content`).
2. `assets/pack.gd` & `build.ps1`:
   - Auto-discover `dotnet` (`PATH` or `%TEMP%\lex-dotnet9\dotnet.exe`) and `Godot` (`-Godot` or `%TEMP%\lex-godot\Godot_v4.5.1-stable_win64_console.exe`).
   - Pack `LexNinjaHextech` localization JSONs + fallback art PNGs + extract `SheBuJin.png`, `OhZombie.png`, `PeaShooter84.png`, `Zombie84.png` from STS1 `ninja.jar` into `res://LexNinjaHextech/original/*.res`.
   - Support `-SmokeTest` switch compiling with `HEXTECH_SMOKE_TEST` into `dist-smoke/`.
3. `tests/test_package.py`:
   - Verify manifest schema + all 3 dependencies (`HextechRunes >= 0.10.4`, `LexNinja2 >= 3.1.2`, `STS2-RitsuLib >= 0.6.18`).
   - Verify non-empty `dist/LexNinjaHextech.dll` and `dist/LexNinjaHextech.pck`.
   - Verify all 19 runes, 2 cards, 2 powers, settings keys, and `relic_collection` keys exist and are non-empty in both `zhs` and `eng`.
   - Verify PCK contains all expected localization JSONs and original/fallback art `.res` entries.
4. `tests/RuntimeSmoke.cs` (compiled under `HEXTECH_SMOKE_TEST`, mirroring `LexNinjaLegacyCards/tests/RuntimeSmoke.cs`):
   - Automated headless/in-game verification harness checking:
     - All 19 runes registered with LexNinja2 character exclusivity + `LEX_NINJA` pool label + resolved `PackedIconPath`/`BigIconPath` resources existing.
     - Both `DisableEasterEggContent = false` and `true`: verifying `IsAvailableForPlayer` and `HextechCatalog.IsPlayerRuneTypeShownInUi` hide/show `PeaShooterRune` & `InfinitePeaFormRune` while keeping already-owned hidden rune types resolvable in `ModelDb`.
     - Reflection handle validation for `SecondaryResourcePlayLedgerRuntime.ActiveBindingScopes` and all Harmony patches applied cleanly without target mismatches.
     - Automated combat/unit simulation checks where callable: fixed-cost Ninjutsu at & below threshold, X-cost Ninjutsu at 0 & positive Kela, `InfiniteChakraRune` + `DoubleCastRune` (including spending last Kela), `AngrySnakeBiteUpgradeRune` free activation + Draw pile clone, `FuelSavingRune` + `IndustrialRevolutionRune` single payment vs replay, `GrandmasterShinobiRune` alternation + non-X 0-cost + preview side-effect freedom, `RepeaterRune` 5-trigger cap, and `HextechPeaShooterPower` / `HextechZombiePower` participant guard (no trigger on enemy turn or teammate extra turn).
