using System;
using System.Linq;
using HotUpdate.Battle;
using NUnit.Framework;
using QFramework;

namespace CardboardBattle.Tests
{
    public sealed class TestBattleArchitecture : Architecture<TestBattleArchitecture>
    {
        protected override void Init()
        {
            RegisterModel<IBattleModel>(new BattleModel());
            RegisterModel<IRunProgressModel>(new RunProgressModel());
            RegisterSystem<IRunProgressSystem>(new RunProgressSystem());
            RegisterSystem<IBattleSystem>(new BattleSystem());
        }
    }

    public class BattleTests
    {
        private IArchitecture _architecture;
        private IBattleModel _model;
        private IBattleSystem _system;
        [SetUp] public void SetUp()
        {
            _architecture = TestBattleArchitecture.Interface;
            _model = _architecture.GetModel<IBattleModel>(); _system = _architecture.GetSystem<IBattleSystem>();
        }
        [TearDown] public void TearDown() { _architecture.Deinit(); }
        private void Advance(float seconds)
        { for (int i = 0; i < (int)Math.Ceiling(seconds / .02f); i++) _system.Tick(.02f); }
        private BattleSettings Settings() => new BattleSettings { RandomSeed = 42, Growth=new GrowthSettings {Enabled=false} };

        [Test] public void NinetySecondsWinAndEndEventOnlyOnce()
        {
            var c = Settings(); c.BaseHealth = 100000;
            int ends = 0; _architecture.RegisterEvent<BattleEndedEvent>(_ => ends++);
            _architecture.SendCommand(new StartBattleCommand(c)); Advance(90.1f);
            Assert.That(_model.Status, Is.EqualTo(BattleStatus.Won));
            Assert.That(_model.Elapsed, Is.EqualTo(90).Within(.001));
            Assert.That(_model.Score.Value, Is.GreaterThan(500)); Assert.That(ends, Is.EqualTo(1));
            Advance(30); Assert.That(ends, Is.EqualTo(1));
        }

        [Test] public void BaseDestroyedLosesBeforeDeadline()
        {
            var c = Settings(); c.BaseHealth = 1; c.SpawnY = 3; c.Plane.Speed = 20;
            c.Turret.Range = .1f;
            _system.StartBattle(c); Advance(5);
            Assert.That(_model.Status, Is.EqualTo(BattleStatus.Lost));
            Assert.That(_model.Health.Value, Is.Zero); Assert.That(_model.Elapsed, Is.LessThan(90));
        }

        [Test] public void ContactAndRangedEnemiesUseDifferentAttacks()
        {
            var c = Settings(); c.SpawnY = 3; c.Turret.Range = .1f;
            c.Plane.Speed = c.Tank.Speed = 20; c.Phases[0].TankChance = 1;
            int rangedShots = 0;
            _architecture.RegisterEvent<BattleVisualEvent>(e => { if (e.Kind == BattleEffect.EnemyShot) rangedShots++; });
            _system.StartBattle(c); Advance(3);
            Assert.That(rangedShots, Is.GreaterThan(0)); Assert.That(_model.Health.Value, Is.LessThan(c.BaseHealth));
            c.Phases[0].TankChance = 0; rangedShots = 0; _system.StartBattle(c); Advance(3);
            Assert.That(rangedShots, Is.Zero); Assert.That(_model.Health.Value, Is.LessThan(c.BaseHealth));
        }

        [Test] public void TurretProjectilesActuallyKillAndAwardPoints()
        {
            var c = Settings(); _system.StartBattle(c); Advance(15);
            Assert.That(_model.Killed, Is.GreaterThan(0));
            Assert.That(_model.Score.Value, Is.GreaterThan(75)); Assert.That(_model.Health.Value, Is.EqualTo(c.BaseHealth));
        }

        [Test] public void AreaSkillDamagesKillsAndRejectsCooldownAndPause()
        {
            var c = Settings(); c.Turret.Range = .1f; c.Skill.Radius = 100; c.Skill.Damage = 10000;
            c.Skill.Cooldown = 2; c.Phases[0].Interval = .1f;
            _system.StartBattle(c); Advance(1);
            int before = _model.Enemies.Count;
            Assert.That(before, Is.GreaterThan(1)); Assert.That(_architecture.SendCommand(new CastSkillCommand()), Is.True);
            Assert.That(_model.SkillPending, Is.True); Assert.That(_model.Killed, Is.Zero);
            Assert.That(_architecture.SendCommand(new CastSkillCommand()), Is.False);
            _system.SetPaused(true); Advance(10); Assert.That(_model.SkillRemaining, Is.EqualTo(2).Within(.001));
            Assert.That(_system.CastSkill(), Is.False);
            _system.SetPaused(false); Advance(c.Skill.WarningSeconds + c.Skill.ImpactDelay + .04f);
            Assert.That(_model.SkillPending, Is.False); Assert.That(_model.Killed, Is.GreaterThanOrEqualTo(before));
            Advance(2.05f); Assert.That(_system.CastSkill(), Is.True);
        }

        [Test] public void BackgroundPauseDoesNotAdvanceOrAccumulateSpawns()
        {
            var c = Settings(); _system.StartBattle(c); Advance(5);
            _system.CastSkill(); _architecture.SendCommand(new PauseBattleCommand(true));
            var elapsed = _model.Elapsed; var count = _model.Spawned; var cooldown = _model.SkillRemaining;
            var positions = _model.Enemies.Select(e => e.Position).ToArray();
            _system.Tick(3600); Advance(5);
            Assert.That(_model.Elapsed, Is.EqualTo(elapsed)); Assert.That(_model.Spawned, Is.EqualTo(count));
            Assert.That(_model.SkillRemaining, Is.EqualTo(cooldown));
            Assert.That(_model.Enemies.Select(e => e.Position), Is.EqualTo(positions));
            _architecture.SendCommand(new PauseBattleCommand(false)); _system.Tick(.02f);
            Assert.That(_model.Elapsed - elapsed, Is.EqualTo(.02f).Within(.0001));
            Assert.That(_model.Spawned - count, Is.LessThanOrEqualTo(1));
            _system.Tick(3600); Assert.That(_model.Elapsed - elapsed, Is.LessThan(.28f));
        }

        [Test] public void SkillWarningPrecedesReleaseAndHitsAndPendingCastIsCancelledByRestart()
        {
            var c = Settings(); c.Turret.Range = .1f; c.Skill.Radius = 100;
            c.Skill.WarningSeconds = .6f; c.Skill.Damage = 10000;
            var phases = new System.Collections.Generic.List<BattleEffect>();
            _architecture.RegisterEvent<BattleVisualEvent>(e =>
            { if (e.Kind == BattleEffect.SkillWarning || e.Kind == BattleEffect.Skill || e.Kind == BattleEffect.SkillHit) phases.Add(e.Kind); });
            _system.StartBattle(c); Advance(2); Assert.That(_system.CastSkill(), Is.True);
            Assert.That(phases, Is.EqualTo(new[] { BattleEffect.SkillWarning }));
            Advance(.3f); Assert.That(_model.Killed, Is.Zero);
            float pending = _model.SkillWarningRemaining; _system.SetPaused(true); Advance(20);
            Assert.That(_model.SkillWarningRemaining, Is.EqualTo(pending));
            _system.SetPaused(false); Advance(.5f);
            Assert.That(phases[1], Is.EqualTo(BattleEffect.Skill));
            Assert.That(phases[2], Is.EqualTo(BattleEffect.SkillHit)); Assert.That(_model.Killed, Is.GreaterThan(0));
            _system.StartBattle(c); Advance(2); _system.CastSkill(); phases.Clear(); _system.StartBattle(c); Advance(1);
            Assert.That(phases, Is.Empty); Assert.That(_model.SkillPending, Is.False);
        }

        [Test] public void RestartClearsAllRoundStateAndConfigIsSnapshot()
        {
            var c = Settings(); _system.StartBattle(c); Advance(20); _system.CastSkill();
            c.BaseHealth = 321; c.RoundSeconds = 25; c.Skill.Cooldown = 3;
            Assert.That(_model.Config.BaseHealth, Is.EqualTo(1000));
            _system.StartBattle(c);
            Assert.That(_model.Health.Value, Is.EqualTo(321)); Assert.That(_model.Remaining, Is.EqualTo(25));
            Assert.That(_model.Score.Value, Is.Zero); Assert.That(_model.SkillRemaining, Is.Zero);
            Assert.That(_model.Enemies.Count + _model.Projectiles.Count, Is.Zero);
            Assert.That(_model.Spawned + _model.Killed + _model.SkillCasts, Is.Zero);
            Assert.That(_model.Status, Is.EqualTo(BattleStatus.Running));
            _architecture.SendCommand(new StopBattleCommand()); Advance(2);
            Assert.That(_model.Elapsed, Is.Zero); Assert.That(_model.Status, Is.EqualTo(BattleStatus.Idle));
        }

        [Test] public void ConfigValidationAndCapacityLimitsPreventRunawaySpawning()
        {
            var c = Settings(); c.RoundSeconds = float.NaN; c.Phases = null; c.Tank.Speed = -1;
            var copy = c.Snapshot(); Assert.That(copy.RoundSeconds, Is.GreaterThan(0));
            Assert.That(copy.Phases.Length, Is.EqualTo(1)); Assert.That(copy.Tank.Speed, Is.GreaterThan(0));
            c = Settings(); c.MaxEnemies = 3; c.MaxProjectiles = 8; c.Turret.Range = .1f; c.BaseHealth = 1000000;
            c.Phases = new[] { new SpawnPhase { Interval = .05f, Batch = 8, TankChance = 1 } };
            c.Tank.AttackInterval = .05f; c.Tank.AttackRange = 20; c.Tank.ProjectileSpeed = .1f;
            _system.StartBattle(c); Advance(30);
            Assert.That(_model.Enemies.Count, Is.EqualTo(3)); Assert.That(_model.Projectiles.Count, Is.LessThanOrEqualTo(8));
            Assert.That(_model.Spawned, Is.EqualTo(3));
        }

        // 成长成为正式规则后，用真实强化与技能验证通关路线；不再要求零强化自动过关。
        [TestCase(203)] [TestCase(42)] [TestCase(101)]
        public void ThreeConsecutiveRoundsCanWinWithOffensiveUpgradesAndSkills(int seed)
        {
            var c = Settings(); c.Growth.Enabled=true;
            for (int round = 0; round < 3; round++)
            {
                var result=PressureTests.Simulate(c,seed,true,true);
                TestContext.WriteLine($"seed {seed}, round {round + 1}: {result.Result}, HP {result.Health}, kills {result.Kills}, skills {result.SkillCasts}");
                Assert.That(result.Result,Is.EqualTo("Won"));Assert.That(result.Seconds,Is.EqualTo(90).Within(.001));
                Assert.That(result.Level,Is.GreaterThan(1));Assert.That(result.SkillCasts,Is.GreaterThan(0));
            }
        }
    }
}
