#if HEXTECH_SMOKE_TEST
using System.Buffers.Binary;
using Godot;
using HextechRunes;
using LexNinja2.LexNinja2Code.Api;
using LexNinja2.LexNinja2Code.Cards.Basics;
using LexNinja2.LexNinja2Code.Cards.Commons;
using LexNinja2.LexNinja2Code.Cards.Rares;
using LexNinja2.LexNinja2Code.Cards.Tokens;
using LexNinja2.LexNinja2Code.Cards.Uncommons;
using LexNinja2.LexNinja2Code.Character;
using LexNinja2.LexNinja2Code.Powers;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;
using LexCharacter = LexNinja2.LexNinja2Code.Character.LexNinja2;

namespace LexNinjaHextech;

internal static class RuntimeSmoke
{
    internal static void Schedule()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        async void AtMenu()
        {
            if (NGame.Instance?.MainMenu is null)
                return;
            tree.ProcessFrame -= AtMenu;
            try
            {
                var player = Player.CreateForNewRun<LexCharacter>(UnlockState.all, 1);
                VerifyRegistration(player);
                VerifyReversedAudio();
                await VerifyCombat(tree, player);
                Log.Info("HEXTECH SMOKE PASSED: registration, art, toggle, Harmony bindings, reversed audio and combat");
                tree.Quit();
            }
            catch (Exception error)
            {
                Log.Error("HEXTECH SMOKE FAILED: " + error);
                tree.Quit(1);
            }
        }
        tree.ProcessFrame += AtMenu;
    }

    private static void VerifyRegistration(Player lex)
    {
        Require(LexHextechPatches.AllPatchesBound(), "Some Harmony patches were not installed");
        var standard = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
        var types = typeof(LexHextechRelicBase).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(HextechRelicBase))).ToArray();
        Require(types.Length == 26, "Incorrect rune count");

        var toggle = LexHextechSettings.EasterEggToggle;
        bool previous = toggle.Read();
        try
        {
            foreach (bool disable in new[] { false, true })
            {
                toggle.Write(disable);
                foreach (var type in types)
                {
                    var rune = (HextechRelicBase)ModelDb.GetById<RelicModel>(ModelDb.GetId(type));
                    bool hidden = disable && (type == typeof(PeaShooterRune) || type == typeof(InfinitePeaFormRune));
                    Require(rune.IsAvailableForPlayer(lex) == !hidden && !rune.IsAvailableForPlayer(standard),
                        type.Name + " availability does not match the settings or character");
                    Require((bool)LexHextechPatches.RuneVisibleInUi.Invoke(null, [type])! == !hidden,
                        type.Name + " has incorrect UI visibility");
                    Require((string)LexHextechPatches.RunePoolKey.Invoke(null, [rune])! == LexHextechMod.PoolKey,
                        type.Name + " is not in the LexNinja pool");
                    Require(rune.Title.Exists() && rune.DynamicDescription.Exists() && rune.Flavor.Exists(),
                        type.Name + " localization");
                    Require(rune.PackedIconPath.StartsWith("res://HextechRunes/images/relics/")
                        && ResourceLoader.Exists(rune.PackedIconPath) && rune.BigIcon is not null,
                        type.Name + " has a missing Hextech icon");
                }
            }
        }
        finally
        {
            toggle.Write(previous);
        }

        CheckPoolCard<HextechSheBuJin>("SheBuJin", CardRarity.Common);
        CheckPoolCard<HextechOhZombie>("OhZombie", CardRarity.Uncommon);
        Require(ResourceLoader.Load<Texture2D>(EasterEggAssets.TexturePath("PeaShooter84")) is not null, "Pea icon");
        Require(ResourceLoader.Load<Texture2D>(EasterEggAssets.TexturePath("Zombie84")) is not null, "Zombie icon");
        foreach (var clip in LexHextechAudio.AllRuneClips)
            Require(ResourceLoader.Exists(LexHextechAudio.Path(clip)), "Missing LexNinja2 audio clip: " + clip);
    }

    private static void VerifyReversedAudio()
    {
        Require(!LexHextechAudio.IsReversing, "Audio started reversed");
        using (LexHextechAudio.BeginReverseScope())
        {
            using (LexHextechAudio.BeginReverseScope())
                Require(LexHextechAudio.IsReversing, "Reverse scope was inactive");
            Require(LexHextechAudio.IsReversing, "Inner scope closed the outer scope");
        }
        Require(!LexHextechAudio.IsReversing, "Reverse scope leaked");

        int rate = (int)MathF.Round(AudioServer.GetMixRate());
        const int frames = 5000;
        var data = new byte[frames * 4];
        for (int i = 0; i < frames; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 4), (short)(1000 + i));
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 4 + 2), (short)(-12000 + i));
        }
        using var original = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = rate, Data = data
        };
        var wav = (AudioStreamWav)LexHextechAudio.GetReversedOrOriginal("smoke.wav", original);
        Require(!ReferenceEquals(wav, original) && wav.Stereo && wav.MixRate == rate
            && wav.Format == AudioStreamWav.FormatEnum.Format16Bits && wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled,
            "Reversed clip has incorrect PCM format");
        var pcm = wav.Data;
        Require(pcm.Length == data.Length, $"Reversed PCM length {pcm.Length} instead of {data.Length}");
        for (int i = 0; i < frames; i++)
        {
            int left = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 4));
            int right = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 4 + 2));
            int source = frames - i - 1;
            Require(Math.Abs(left - (1000 + source)) <= 1 && Math.Abs(right - (-12000 + source)) <= 1,
                $"Reversed PCM frame {i} has channels {left}, {right}");
        }
        Require(original.Data.SequenceEqual(data) &&
            ReferenceEquals(wav, LexHextechAudio.GetReversedOrOriginal("smoke.wav", original)),
            "Reversal changed the source or missed the cache");

        var path = LexHextechAudio.Path(LexHextechAudio.XiangPiaoPiao);
        var clip = ResourceLoader.Load<AudioStreamMP3>(path);
        var reversed = (AudioStreamWav)LexHextechAudio.GetReversedOrOriginal(path, clip);
        Require(Math.Abs(reversed.GetLength() - clip.GetLength()) < 0.01 && reversed.Data.Any(b => b != 0),
            "Reversed XiangPiaoPiao.mp3 was silent or changed duration");
    }

    private static void CheckPoolCard<T>(string name, CardRarity rarity) where T : CardModel
    {
        var card = ModelDb.Card<T>();
        var pool = ModelDb.CardPool<LexNinja2CardPool>();
        Require(pool.AllCards.Contains(card) && card.Rarity == rarity, name + " pool eligibility");
        Require(card.TitleLocString.Exists() && card.Portrait is not null, name + " title or portrait");
        Require(card.EnergyCost.GetWithModifiers(CostModifiers.None) == 1, name + " Energy cost");
    }

    private static async Task VerifyCombat(SceneTree tree, Player player)
    {
        var run = RunState.CreateForNewRun([player],
            ModelDb.ActsByIndex.Select(acts => acts[0].ToMutable()).ToArray(), [], GameMode.Standard, false, 0, "LEXHEXTECH");
        var manager = RunManager.Instance;
        manager.SetUpNewSingleplayer(run, shouldSave: false);
        await PreloadManager.LoadRunAssets([player.Character]);
        await manager.FinalizeStartingRelics();
        manager.Launch();
        NGame.Instance!.RootSceneContainer.SetCurrentScene(NRun.Create(run));
        // Enter the test fight directly so it does not wait for a player to pick an act-start rune.
        await manager.SetActInternal(0);
        var encounter = ModelDb.AllEncounters.First(model => model.Id.Entry == "SLIMES_NORMAL").ToMutable();
        bool turnStarted = false;
        void OnTurnStarted(CombatState _) => turnStarted = true;
        CombatRoom room;
        CombatManager.Instance.TurnStarted += OnTurnStarted;
        try
        {
            room = (CombatRoom)await manager.EnterRoomDebug(RoomType.Monster, model: encounter, showTransition: false);
            for (int frame = 0; frame < 600 && !turnStarted; frame++)
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        finally
        {
            CombatManager.Instance.TurnStarted -= OnTurnStarted;
        }
        Require(turnStarted && player.PlayerCombatState?.Energy > 0, "Combat did not reach the play phase");

        var context = new ThrowingPlayerChoiceContext();
        var owner = player.Creature;
        var combat = room.CombatState;
        await VerifyRewind(context, player, room);
        var target = combat.HittableEnemies.First();
        var snake = combat.CreateCard<AngrySnakeBite>(player);
        await CardPileCmd.AddGeneratedCardToCombat(snake, PileType.Hand, player);
        var doubleCast = ModelDb.Relic<DoubleCastRune>().ToMutable();
        player.AddRelicInternal(doubleCast);

        await LexKela.Set(player, 1);
        Require(!SecondaryResourcePaymentResolver.Plan(snake).Lines.Single().Activated, "Below-threshold Ninjutsu");
        await LexKela.Set(player, 2);
        await SecondaryResourcePaymentResolver.Commit(SecondaryResourcePaymentResolver.Plan(snake));
        using (SecondaryResourcePlayLedgerRuntime.BeginPendingScope(snake))
            Require(LexKela.Get(player) == 0 && ((DoubleCastRune)doubleCast).ModifyCardPlayCount(snake, target, 1) == 2,
                "Double Cast lost the payment after spending the last Kela");

        var shakeRune = (ShakeHandsUpgradeRune)ModelDb.Relic<ShakeHandsUpgradeRune>().ToMutable();
        player.AddRelicInternal(shakeRune);
        await LexKela.Set(player, 0);
        var shakeCard = combat.CreateCard<ShakeShakeHands>(player);
        await CardPileCmd.AddGeneratedCardToCombat(shakeCard, PileType.Hand, player);
        await CardCmd.AutoPlay(context, shakeCard, null);
        Require(owner.GetPowerAmount<WeakPower>() == 0 && shakeRune.DisplayAmount == 1,
            "Upgrade: Shake Hands did not waive self-Weak or arm a free Handjutsu charge");
        await LexKela.Set(player, 0);
        var monk = combat.CreateCard<MonkHand>(player);
        await CardPileCmd.AddGeneratedCardToCombat(monk, PileType.Hand, player);
        Require(monk.EnergyCost.GetWithModifiers(CostModifiers.All) == 0 && monk.EnergyCost.GetAmountToSpend() == 0,
            "Upgrade: Shake Hands did not make the next Handjutsu cost 0 Energy");
        var monkLine = SecondaryResourcePaymentResolver.Plan(monk).Lines.Single();
        Require(monkLine.Activated && monkLine.AmountToSpend == 0,
            "Upgrade: Shake Hands did not make the next Handjutsu Ninjutsu free at 0 Kela");
        var manualMonkPlay = new CardPlay
        {
            Card = monk, Player = player, Target = target, ResultPile = PileType.Discard,
            Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1
        };
        await shakeRune.BeforeCardPlayed(manualMonkPlay);
        await shakeRune.AfterCardPlayed(context, manualMonkPlay);
        Require(shakeRune.DisplayAmount == 0 && monk.EnergyCost.GetWithModifiers(CostModifiers.All) > 0,
            "Upgrade: Shake Hands did not consume its free Handjutsu charge after manual play");

        var xpp = (XiangPiaoPiaoRune)ModelDb.Relic<XiangPiaoPiaoRune>().ToMutable();
        player.AddRelicInternal(xpp);
        await LexKela.Set(player, 0);
        await xpp.AfterPlayerTurnStart(context, player);
        Require(LexKela.Get(player) == 2, "Xiang Piao Piao did not grant 2 Kela at 0 Kela");
        await xpp.AfterPlayerTurnStart(context, player);
        Require(LexKela.Get(player) == 2, "Xiang Piao Piao triggered when Kela was non-zero");

        var frogNano = (FrogFrogNanoRune)ModelDb.Relic<FrogFrogNanoRune>().ToMutable();
        player.AddRelicInternal(frogNano);
        int poisonBefore = combat.HittableEnemies.Sum(enemy => enemy.GetPowerAmount<PoisonPower>());
        var exhaustCard = combat.CreateCard<DefendIronclad>(player);
        await frogNano.AfterCardExhausted(context, exhaustCard, false);
        int poisonAfter = combat.HittableEnemies.Sum(enemy => enemy.GetPowerAmount<PoisonPower>());
        Require(poisonAfter == poisonBefore + 4, "Kero Kero Nano did not apply 4 Poison on Exhaust");

        var painful = (TooPainfulRune)ModelDb.Relic<TooPainfulRune>().ToMutable();
        player.AddRelicInternal(painful);
        await LexKela.Set(player, 0);
        int strBefore = owner.GetPowerAmount<StrengthPower>();
        await PowerCmd.Apply<WeakPower>(context, owner, 1, target, null);
        Require(LexKela.Get(player) == 2 && owner.GetPowerAmount<StrengthPower>() == strBefore + 1,
            "So Painful did not trigger on receiving a debuff");
        await PowerCmd.Remove<WeakPower>(owner);
        Require(LexKela.Get(player) == 2 && owner.GetPowerAmount<StrengthPower>() == strBefore + 1,
            "So Painful falsely triggered on debuff removal");
        await PowerCmd.Apply<StrengthPower>(context, owner, -2, target, null);
        Require(LexKela.Get(player) == 4 && owner.GetPowerAmount<StrengthPower>() == strBefore,
            "So Painful did not trigger on enemy negative Strength debuff");
        await PowerCmd.Apply<StrengthPower>(context, owner, -1, owner, null);
        Require(LexKela.Get(player) == 4 && owner.GetPowerAmount<StrengthPower>() == strBefore - 1,
            "So Painful falsely triggered on temporary stat wear-off");
        await CreatureCmd.Damage(context, owner, 1, ValueProp.Unblockable | ValueProp.Unpowered, target);
        Require(LexKela.Get(player) == 4 && owner.GetPowerAmount<StrengthPower>() == strBefore - 1,
            "So Painful falsely triggered on enemy damage");
        await CreatureCmd.Damage(context, owner, 1, ValueProp.Unblockable | ValueProp.Unpowered, owner);
        Require(LexKela.Get(player) == 6 && owner.GetPowerAmount<StrengthPower>() == strBefore,
            "So Painful did not trigger on self-inflicted HP loss");

        player.AddRelicInternal(ModelDb.Relic<InfiniteChakraRune>().ToMutable());
        await LexKela.Set(player, 2);
        var free = SecondaryResourcePaymentResolver.Plan(snake).Lines.Single();
        Require(free.Activated && free.AmountToSpend == 0, "Infinite Chakra did not waive fixed Ninjutsu");
        await LexKela.Set(player, 0);
        Require(!SecondaryResourcePaymentResolver.Plan(snake).Lines.Single().Activated, "Infinite Chakra bypassed the threshold");
        var storm = combat.CreateCard<HolyLittleStorm>(player);
        await CardPileCmd.AddGeneratedCardToCombat(storm, PileType.Draw, player);
        Require(!SecondaryResourcePaymentResolver.Plan(storm).Lines.Single().Activated, "Zero Kela activated X Ninjutsu");
        await LexKela.Set(player, 3);
        var x = SecondaryResourcePaymentResolver.Plan(storm).Lines.Single();
        Require(x.Activated && x.Value == 3 && x.AmountToSpend == 0, "Infinite Chakra changed the captured X value");
        await LexKela.Set(player, 0);

        player.AddRelicInternal(ModelDb.Relic<AngrySnakeBiteUpgradeRune>().ToMutable());
        Require(SecondaryResourcePaymentResolver.Plan(snake).Lines.Single().Activated, "Angry Snake Bite was not free at zero Kela");
        await CardCmd.AutoPlay(context, snake, target);
        Require(PileType.Draw.GetPile(player).Cards.Any(card => card is AngrySnakeBite), "Angry Snake Bite clone is not in Draw");

        var tax = combat.CreateCard<GetPeopleTax>(player);
        await CardPileCmd.AddGeneratedCardToCombat(tax, PileType.Hand, player);
        player.AddRelicInternal(ModelDb.Relic<MoneyComeRune>().ToMutable());
        var taxLine = SecondaryResourcePaymentResolver.Plan(tax).Lines.Single();
        Require(taxLine.Activated && taxLine.AmountToSpend == 0, "Money Come did not make Taxing free at zero Kela");

        await VerifyScience(tree, player);
        await VerifyCardTrackers(context, player);

        player.AddRelicInternal(ModelDb.Relic<InfinitePeaFormRune>().ToMutable());
        await PowerCmd.Apply<HextechPeaShooterPower>(context, owner, 1, owner, null);
        await PowerCmd.Apply<HextechZombiePower>(context, owner, 1, owner, null);
        var pea = owner.GetPower<HextechPeaShooterPower>()!;
        var zombie = owner.GetPower<HextechZombiePower>()!;
        int beforeBlock = owner.Block;
        var enemyHp = combat.HittableEnemies.Sum(enemy => enemy.CurrentHp);
        await pea.BeforeSideTurnEnd(context, target.Side, [target]);
        await zombie.BeforeSideTurnEnd(context, target.Side, [target]);
        await pea.BeforeSideTurnEnd(context, owner.Side, []);
        await zombie.BeforeSideTurnEnd(context, owner.Side, []);
        Require(owner.Block == beforeBlock && combat.HittableEnemies.Sum(enemy => enemy.CurrentHp) == enemyHp,
            "An Easter-egg power fired outside its owner's turn");
        await pea.BeforeSideTurnEnd(context, owner.Side, [owner]);
        await zombie.BeforeSideTurnEnd(context, owner.Side, [owner]);
        Require(owner.Block == beforeBlock + 2 && combat.HittableEnemies.Sum(enemy => enemy.CurrentHp) == enemyHp - 2,
            "Endless Pea Form did not trigger both powers");

        var sheBuJin = combat.CreateCard<HextechSheBuJin>(player);
        CardCmd.Upgrade(sheBuJin);
        await CardPileCmd.AddGeneratedCardToCombat(sheBuJin, PileType.Hand, player);
        await CardCmd.AutoPlay(context, sheBuJin, null);
        Require(owner.GetPowerAmount<HextechPeaShooterPower>() == 4
            && owner.GetPowerAmount<HextechZombiePower>() == 4,
            "Endless Pea Form did not linearly share stacks across both powers");

        var scareRune = (ScareFormUpgradeRune)ModelDb.Relic<ScareFormUpgradeRune>().ToMutable();
        player.AddRelicInternal(scareRune);
        await scareRune.BeforeCombatStart();
        var scareForm = combat.CreateCard<ScareForm>(player);
        await CardPileCmd.AddGeneratedCardToCombat(scareForm, PileType.Draw, player);
        await scareRune.AfterPlayerTurnStartLate(context, player);
        Require(owner.GetPowerAmount<ScarePower>() >= 1, "Upgrade: Frightenlization Form did not auto-play ScareForm");

        player.AddRelicInternal(ModelDb.Relic<OldEightBurgerRune>().ToMutable());
        await CreatureCmd.Damage(context, owner, 20, ValueProp.Unblockable | ValueProp.Unpowered, target);
        await PowerCmd.Apply<StrengthPower>(context, owner, 3, owner, null);
        await PowerCmd.Apply<VulnerablePower>(context, owner, 1, owner, null);
        int strForBurger = owner.GetPowerAmount<StrengthPower>();
        int expectedHeal = (int)Math.Floor((3 + strForBurger) * 1.5m);
        int hpBeforeBurger = owner.CurrentHp;
        var burger = combat.CreateCard<GonnaEatShit>(player);
        await CardPileCmd.AddGeneratedCardToCombat(burger, PileType.Hand, player);
        await CardCmd.AutoPlay(context, burger, null);
        Require(owner.CurrentHp == hpBeforeBurger + expectedHeal,
            $"Old Eight's Secret Burger healed {owner.CurrentHp - hpBeforeBurger} instead of {expectedHeal}");
    }

    private static async Task VerifyRewind(PlayerChoiceContext context, Player player, CombatRoom room)
    {
        var combat = room.CombatState;
        var owner = player.Creature;
        var rune = (RewindNinjutsuRune)ModelDb.Relic<RewindNinjutsuRune>().ToMutable();
        player.AddRelicInternal(rune);
        await rune.BeforeCombatStart();
        await rune.BeforeSideTurnStart(context, owner.Side, combat);
        // Keep the fight alive through both Storm casts, then deliberately invalidate Monk Hand's target.
        foreach (var enemy in combat.HittableEnemies)
            await CreatureCmd.GainMaxHp(enemy, 200);
        var target = combat.HittableEnemies.Last();
        int initialBlock = owner.Block;
        await LexKela.Set(player, 0);
        var monk = combat.CreateCard<MonkHand>(player);
        await CardCmd.AutoPlay(context, monk.CreateDupe(player), target);
        Require(rune.DisplayAmount == 1 && owner.Block > initialBlock, "Scare-style dupe was not recorded at zero Kela");
        var keptTarget = combat.HittableEnemies.First();
        await CardCmd.AutoPlay(context, monk, keptTarget);

        await LexKela.Set(player, 2);
        var storm = combat.CreateCard<HolyLittleStorm>(player);
        await CardCmd.AutoPlay(context, storm, null);
        var history = CombatManager.Instance.History;
        Require(history.CardPlaysStarted.Last().CardPlay.SecondaryResources().Value(LexKela.Id) == 2,
            "Storm did not capture the original X");
        await LexKela.Set(player, 0);
        await rune.BeforeTurnEnd(context, target.Side);
        Require(rune.DisplayAmount == 3 && rune.ShowCounter && rune.Status == RelicStatus.Active,
            "Rewind lost a Ninjutsu or triggered on the wrong side");
        await CreatureCmd.Kill(target);

        int count = history.CardPlaysStarted.Count();
        int energy = player.PlayerCombatState!.Energy;
        int block = owner.Block;
        await rune.BeforeTurnEnd(context, owner.Side);
        var plays = history.CardPlaysStarted.Skip(count).Select(entry => entry.CardPlay).ToArray();
        Require(plays.Length == 3 && plays[0].Card is HolyLittleStorm && plays[1].Card is MonkHand
            && plays[1].Target == keptTarget && plays[2].Card is MonkHand
            && plays.All(play => play.Card.IsDupe && play.IsAutoPlay && play.SecondaryResources().Activated("renShu")),
            "Incorrect Rewind plays: " + string.Join(", ", plays.Select(p => p.Card.GetType().Name)));
        Require(plays[0].SecondaryResources().Value(LexKela.Id) == 2 && LexKela.Get(player) == 0
            && player.PlayerCombatState.Energy == energy, "Rewind lost X or spent resources");
        Require(plays[2].Target is { IsAlive: true } live && combat.HittableEnemies.Contains(live) && owner.Block > block,
            "Rewind did not retarget Monk Hand or activate its fixed-cost Ninjutsu");
        Require(rune.DisplayAmount == 0 && !rune.ShowCounter && rune.Status == RelicStatus.Normal
            && !LexHextechAudio.IsReversing && rune.ReplayX(plays[0].Card) == null, "Rewind leaked replay state");
        await rune.BeforeCardPlayed(plays[0]);
        await rune.BeforeTurnEnd(context, owner.Side);
        Require(rune.DisplayAmount == 0 && history.CardPlaysStarted.Count() == count + 3, "Rewind recorded itself");

        // WePeace blocks all further attacks, including auto-plays, so exercise it on a separate turn.
        await rune.BeforeSideTurnStart(context, owner.Side, combat);
        var peace = combat.CreateCard<WePeace>(player);
        await CardCmd.AutoPlay(context, peace, null);
        Require(rune.DisplayAmount == 1, "Rewind did not reopen next turn");
        await rune.BeforeTurnEnd(context, owner.Side);
        var dupe = history.CardPlaysStarted.Last().CardPlay.Card;
        Require(dupe is WePeace && dupe.IsDupe && dupe.Pile == null && peace.Pile?.Type == PileType.Exhaust
            && !PileType.Exhaust.GetPile(player).Cards.Contains(dupe), "Rewind left a WePeace dupe in Exhaust");
        await rune.BeforeSideTurnStart(context, owner.Side, combat);
        await rune.BeforeCardPlayed(plays[2]);
        await rune.AfterCombatEnd(room);
        Require(rune.DisplayAmount == 0, "Rewind carried recordings across combats");
        await CreatureCmd.LoseBlock(context, owner, owner.Block - initialBlock, null);
        await PowerCmd.Remove<WePeacePower>(owner);
        await PowerCmd.Remove<IntangiblePower>(owner);
    }

    private static async Task VerifyScience(SceneTree tree, Player player)
    {
        player.AddRelicInternal(ModelDb.Relic<FuelSavingRune>().ToMutable());
        player.AddRelicInternal(ModelDb.Relic<IndustrialRevolutionRune>().ToMutable());
        var card = player.Creature.CombatState!.CreateCard<NamiLightning>(player);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        card.ExtraReplayThisTurn = 1;
        await LexKela.Set(player, 3);

        Require(card.EnergyCost.GetAmountToSpend() == 1
            && !LexHextechPatches.TryConsumeScienceReduction(card, out _), "A Science cost preview was recorded as paid");
        int beforeBlock = player.Creature.Block;
        Require(card.TryManualPlay(null), "Science card was not playable by hand");
        for (int frame = 0; frame < 600 && card.Pile?.Type != PileType.Discard; frame++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(card.Pile?.Type == PileType.Discard && player.Creature.Block == beforeBlock + 12
            && LexKela.Get(player) == 2,
            $"Science payment (pile {card.Pile?.Type}, Block gained {player.Creature.Block - beforeBlock}, Kela {LexKela.Get(player)})");
    }

    private static async Task VerifyCardTrackers(PlayerChoiceContext context, Player player)
    {
        var combat = player.Creature.CombatState!;
        var harmony = (HandBladeHarmonyRune)ModelDb.Relic<HandBladeHarmonyRune>().ToMutable();
        var shinobi = (GrandmasterShinobiRune)ModelDb.Relic<GrandmasterShinobiRune>().ToMutable();
        var repeater = (RepeaterRune)ModelDb.Relic<RepeaterRune>().ToMutable();
        player.AddRelicInternal(harmony);
        player.AddRelicInternal(shinobi);
        player.AddRelicInternal(repeater);

        CardPlay Play(CardModel card, bool autoPlay = false) => new()
        {
            Card = card, Player = player, Target = null, ResultPile = PileType.Discard,
            Resources = default, IsAutoPlay = autoPlay, PlayIndex = 0, PlayCount = 1
        };

        var hand = combat.CreateCard<ShakeShakeHands>(player);
        var blade = combat.CreateCard<LanBlade>(player);
        var outer = Play(combat.CreateCard<ShadowBlade>(player));
        var nestedStrike = combat.CreateCard<StrikeIronclad>(player);
        nestedStrike.AddKeyword(NinjaKeyword.Blade);
        var inner = Play(nestedStrike, autoPlay: true);
        var strike = Play(combat.CreateCard<StrikeIronclad>(player));
        int energy = player.PlayerCombatState!.Energy;
        await repeater.BeforeCardPlayed(strike);
        await repeater.AfterCardPlayed(context, strike);
        await repeater.BeforeCardPlayed(outer);
        await repeater.BeforeCardPlayed(inner);
        await repeater.AfterCardPlayed(context, inner);
        await repeater.AfterCardPlayed(context, outer);
        Require(player.PlayerCombatState.Energy == energy, "Nested autoplay falsely triggered Repeater");

        var handPile = PileType.Hand.GetPile(player);
        // Leave room for the generated Blade and both alternation draws.
        await CardPileCmd.Add(handPile.Cards.Skip(5).ToArray(), PileType.Draw);
        var paidBlade = combat.CreateCard<ShadowBlade>(player);
        await CardPileCmd.AddGeneratedCardToCombat(paidBlade, PileType.Hand, player);
        Require(paidBlade.EnergyCost.GetWithModifiers(CostModifiers.All) > 0, "Blade was unexpectedly free before playing Hand");
        foreach (var rune in new LexHextechRelicBase[] { harmony, shinobi })
        {
            var openingHand = Play(hand);
            await rune.BeforeCardPlayed(openingHand);
            await rune.AfterCardPlayed(context, openingHand);
            if (rune == shinobi)
                Require(paidBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0
                    && paidBlade.EnergyCost.GetAmountToSpend() == 0,
                    "Grandmaster did not discount Blade right after the first Hand play");
            await rune.BeforeCardPlayed(outer);
            await rune.BeforeCardPlayed(inner);
            int handCount = handPile.Cards.Count;
            await rune.AfterCardPlayed(context, inner);
            Require(handPile.Cards.Count == handCount, "Nested Blade play took the outer alternation reward");
            await rune.AfterCardPlayed(context, outer);
            Require(handPile.Cards.Count == handCount + 1,
                $"{rune.GetType().Name} lost its alternation reward (hand {handCount} to {handPile.Cards.Count})");
        }

        var x = combat.CreateCard<Whirlwind>(player);
        x.AddKeyword(NinjaKeyword.Hand);
        Require(!shinobi.TryModifyEnergyCostInCombatLate(x, 2, out _), "Grandmaster discounted an energy-X card");
        var xPlay = Play(x);
        await shinobi.BeforeCardPlayed(xPlay);
        await shinobi.AfterCardPlayed(context, xPlay);
        for (int preview = 0; preview < 2; preview++)
            Require(paidBlade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                "Grandmaster discount was missing or consumed by a preview");
        Require(blade.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
            "Grandmaster discount did not apply to Blade token");

        var repeat = combat.CreateCard<DefendIronclad>(player);
        for (int i = 0; i < 7; i++)
        {
            var play = Play(repeat);
            await repeater.BeforeCardPlayed(play);
            await repeater.AfterCardPlayed(context, play);
        }
        Require(player.PlayerCombatState.Energy == energy + 6, "Repeater did not trigger without a turn cap");
        await repeater.BeforeSideTurnStart(context, player.Creature.Side, [player.Creature], combat);
        var openingAutoplay = Play(repeat, autoPlay: true);
        await repeater.BeforeCardPlayed(openingAutoplay);
        await repeater.AfterCardPlayed(context, openingAutoplay);
        Require(player.PlayerCombatState.Energy == energy + 7,
            "Repeater did not remember the last card during the opening draw");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
#endif
