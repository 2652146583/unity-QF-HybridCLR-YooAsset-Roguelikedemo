using System.Linq;
using HotUpdate.Battle;
using NUnit.Framework;
using QFramework;

namespace CardboardBattle.Tests
{
    public class GrowthTests
    {
        private IArchitecture _a;
        private IBattleSystem _battle;
        private IBattleModel _state;
        private IRunProgressSystem _growth;
        private IRunProgressModel _progress;
        [SetUp] public void SetUp()
        {
            _a=TestBattleArchitecture.Interface;_battle=_a.GetSystem<IBattleSystem>();_state=_a.GetModel<IBattleModel>();
            _growth=_a.GetSystem<IRunProgressSystem>();_progress=_a.GetModel<IRunProgressModel>();
        }
        [TearDown] public void TearDown(){_a.Deinit();}
        private void Tick(float seconds){for(int i=0;i<(int)System.Math.Ceiling(seconds/.02f);i++)_battle.Tick(.02f);}
        private BattleSettings Config(params UpgradeKind[] kinds)
        {
            var c=new BattleSettings{RandomSeed=42};c.Turret.Range=.1f;
            c.Growth.ExperienceCurve=new[]{10,100000};c.Growth.MaxLevel=10;
            c.Growth.Upgrades=GrowthSettings.Defaults().Where(u=>kinds.Contains(u.Kind)).ToArray();
            return c;
        }
        private void Offer(int xp=10){_growth.AddExperience(xp);_battle.Tick(.02f);Assert.That(_state.Status,Is.EqualTo(BattleStatus.ChoosingUpgrade));}
        private void Pick(UpgradeKind kind)
        {
            int index=_progress.Choices.ToList().FindIndex(c=>c.Kind==kind);Assert.That(index,Is.GreaterThanOrEqualTo(0));
            Assert.That(_a.SendCommand(new ChooseUpgradeCommand(index,_progress.OfferToken)),Is.True);
        }

        [Test] public void ConfiguredKillExperienceTriggersExactThreshold()
        {
            var c=Config(UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Reinforce);
            c.Turret.Range=30;c.Turret.ProjectileSpeed=100;c.Plane.Health=1;c.Plane.Experience=7;
            c.Growth.ExperienceCurve=new[]{7,50};_battle.StartBattle(c);Tick(2);
            Assert.That(_state.Killed,Is.EqualTo(1));Assert.That(_progress.Level.Value,Is.EqualTo(2));
            Assert.That(_progress.TotalExperience,Is.EqualTo(7));Assert.That(_progress.Experience.Value,Is.Zero);
            Assert.That(_progress.Choices.Select(u=>u.Kind).Distinct().Count(),Is.EqualTo(3));
        }

        [Test] public void OverflowProducesSequentialChoicesAndRejectsOldTokens()
        {
            var c=Config(UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Reinforce);
            c.Growth.ExperienceCurve=new[]{5,7,9};c.Growth.MaxLevel=4;_battle.StartBattle(c);Offer(30);
            int old=_progress.OfferToken;Assert.That(_progress.Level.Value,Is.EqualTo(2));
            Assert.That(_battle.ChooseUpgrade(0,old),Is.True);
            Assert.That(_progress.Level.Value,Is.EqualTo(3));Assert.That(_progress.Experience.Value,Is.EqualTo(18));
            Assert.That(_battle.ChooseUpgrade(0,old),Is.False);
            Assert.That(_battle.ChooseUpgrade(0,_progress.OfferToken),Is.True);Assert.That(_progress.Level.Value,Is.EqualTo(4));
            Assert.That(_battle.ChooseUpgrade(0,_progress.OfferToken),Is.True);
            Assert.That(_state.Status,Is.EqualTo(BattleStatus.Running));Assert.That(_progress.MaxLevelReached,Is.True);
            Assert.That(_progress.RequiredExperience.Value,Is.Zero);_growth.AddExperience(100);Assert.That(_progress.TotalExperience,Is.EqualTo(30));
        }

        [Test] public void ChoiceAndBackgroundPauseFreezeEverythingUntilValidSelection()
        {
            _battle.StartBattle(Config(UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Reinforce));Offer();
            float time=_state.Elapsed;int spawned=_state.Spawned;_battle.Tick(3600);
            Assert.That(_state.Elapsed,Is.EqualTo(time));Assert.That(_state.Spawned,Is.EqualTo(spawned));Assert.That(_battle.CastSkill(),Is.False);
            _battle.SetPaused(true);Assert.That(_battle.ChooseUpgrade(0,_progress.OfferToken),Is.False);
            Tick(10);_battle.SetPaused(false);Assert.That(_state.Status,Is.EqualTo(BattleStatus.ChoosingUpgrade));
            int token=_progress.OfferToken;Assert.That(_battle.ChooseUpgrade(0,token),Is.True);
            Assert.That(_battle.ChooseUpgrade(0,token),Is.False);_battle.Tick(.02f);
            Assert.That(_state.Elapsed-time,Is.EqualTo(.02f).Within(.0001));
        }

        [Test] public void ConfiguredValuesApplyToRuntimeWithoutMutatingSourceAndRestartClearsThem()
        {
            var c=Config(UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Reinforce);
            c.Growth.Upgrades.First(u=>u.Kind==UpgradeKind.Damage).Amount=.37f;
            _battle.StartBattle(c);c.Growth.Upgrades.First(u=>u.Kind==UpgradeKind.Damage).Amount=.9f;
            Offer();Pick(UpgradeKind.Damage);Assert.That(_state.AttackDamage,Is.EqualTo(41));
            Assert.That(_state.Config.Turret.Damage,Is.EqualTo(30));Assert.That(_progress.StackCount(UpgradeKind.Damage),Is.EqualTo(1));
            _battle.StartBattle(c);Assert.That(_state.AttackDamage,Is.EqualTo(30));Assert.That(_progress.Level.Value,Is.EqualTo(1));
            Assert.That(_progress.Experience.Value,Is.Zero);Assert.That(_progress.ChoicePending,Is.False);Assert.That(_state.Modifiers.ExtraShots,Is.Zero);
        }

        [TestCase(UpgradeKind.FireRate)] [TestCase(UpgradeKind.SkillDamage)] [TestCase(UpgradeKind.SkillRadius)]
        [TestCase(UpgradeKind.SkillCooldown)] [TestCase(UpgradeKind.Reinforce)]
        public void EveryStatRouteUsesConfiguredAmount(UpgradeKind kind)
        {
            var c=Config(kind);c.Growth.Upgrades[0].Amount=.5f;_battle.StartBattle(c);Offer();Pick(kind);
            switch(kind)
            {
                case UpgradeKind.FireRate:Assert.That(_state.FireInterval,Is.EqualTo(c.Turret.FireInterval/1.5f).Within(.0001));break;
                case UpgradeKind.SkillDamage:Assert.That(_state.SkillDamage,Is.EqualTo(225));break;
                case UpgradeKind.SkillRadius:Assert.That(_state.SkillRadius,Is.EqualTo(4.8f).Within(.001));break;
                case UpgradeKind.SkillCooldown:Assert.That(_state.SkillCooldown,Is.EqualTo(6));break;
                case UpgradeKind.Reinforce:Assert.That(_state.MaxHealth,Is.EqualTo(1500));Assert.That(_state.Health.Value,Is.EqualTo(1500));break;
            }
        }

        [Test] public void CappedAndZeroWeightUpgradesAreExcludedAndSuppliesFillThreeSlots()
        {
            var c=Config(UpgradeKind.Damage,UpgradeKind.FireRate,UpgradeKind.Reinforce);
            c.Growth.ExperienceCurve=new[]{1};c.Growth.CurveGrowth=1;c.Growth.Upgrades[0].MaxStacks=1;
            _battle.StartBattle(c);Offer(1);Pick(UpgradeKind.Damage);Offer(1);
            Assert.That(_progress.Choices.Any(u=>u.Kind==UpgradeKind.Damage),Is.False);
            Assert.That(_progress.Choices.Count,Is.EqualTo(3));Assert.That(_progress.Choices.Any(u=>u.Kind==UpgradeKind.SpareScore),Is.True);
            c.Growth.Upgrades[0].Weight=0;_battle.StartBattle(c);Offer(1);
            Assert.That(_progress.Choices.Any(u=>u.Kind==UpgradeKind.Damage),Is.False);
        }

        [Test] public void MultipleShotsUseDifferentTargetsAndExplosionDamagesNeighbours()
        {
            var c=Config(UpgradeKind.Multishot);c.Turret.Range=30;c.Turret.ProjectileSpeed=.1f;c.Plane.Health=100000;
            c.Phases=new[]{new SpawnPhase{Interval=100,Batch=3}};_battle.StartBattle(c);Offer();Pick(UpgradeKind.Multishot);
            for(int i=0;i<100&&_state.Projectiles.Count==0;i++)_battle.Tick(.02f);
            Assert.That(_state.Projectiles.Count,Is.EqualTo(2));Assert.That(_state.Projectiles.Select(p=>p.Direction).Distinct().Count(),Is.EqualTo(2));
            c=Config(UpgradeKind.Splash);c.Growth.Upgrades[0].Amount=1;c.Growth.Upgrades[0].Radius=5;
            c.Turret.Range=30;c.Turret.ProjectileSpeed=100;c.Turret.Damage=10;c.Turret.FireInterval=10;c.Plane.Health=10;
            c.HalfWidth=1;c.Phases=new[]{new SpawnPhase{Interval=100,Batch=3}};
            _battle.StartBattle(c);Offer();Pick(UpgradeKind.Splash);Tick(2);
            Assert.That(_state.Killed,Is.EqualTo(3));Assert.That(_progress.Experience.Value,Is.EqualTo(30));
        }

        [Test] public void ConfigurableGlobalCapsAndDescriptionsMatchValues()
        {
            var c=Config(UpgradeKind.SkillCooldown);c.Growth.MaxCooldownReduction=.2f;c.Growth.Upgrades[0].Amount=.5f;
            _battle.StartBattle(c);Offer();Assert.That(_progress.Choices.First(u=>u.Kind==UpgradeKind.SkillCooldown).DisplayDescription,Does.Contain("50%"));
            Pick(UpgradeKind.SkillCooldown);Assert.That(_state.SkillCooldown,Is.EqualTo(9.6f).Within(.001));
            c=Config(UpgradeKind.Multishot);c.Growth.MaxExtraShots=4;c.Growth.Upgrades[0].Amount=3;
            _battle.StartBattle(c);Offer();Pick(UpgradeKind.Multishot);Assert.That(_state.Modifiers.ExtraShots,Is.EqualTo(3));
        }
    }
}
