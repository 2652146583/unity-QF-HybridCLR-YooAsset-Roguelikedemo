using System.Collections.Generic;
using System.Reflection;
using HotUpdate.Battle;
using NUnit.Framework;
using QFramework;
using UnityEngine;

namespace CardboardBattle.Tests
{
    /// <summary>验证真实 System 写入时的 QF 通知语义，以及对象池跨局回收的状态隔离。</summary>
    public sealed class BindableAndPoolTests
    {
        private IArchitecture _architecture;
        private IBattleSystem _battle;
        private IBattleModel _model;
        private IRunProgressModel _progress;

        [SetUp]
        public void SetUp()
        {
            _architecture = TestBattleArchitecture.Interface;
            _battle = _architecture.GetSystem<IBattleSystem>();
            _model = _architecture.GetModel<IBattleModel>();
            _progress = _architecture.GetModel<IRunProgressModel>();
        }

        [TearDown]
        public void TearDown() => _architecture.Deinit();

        private void Advance(int steps)
        {
            for (int i = 0; i < steps; i++) _battle.Tick(.02f);
        }

        private static BattleSettings Settings()
        {
            var settings = new BattleSettings { RandomSeed = 42, BaseHealth = 100000 };
            settings.Growth.Enabled = false;
            return settings;
        }

        [Test]
        public void HealthNotifiesChangedValueOnlyAndUnregisterStopsNotifications()
        {
            var values = new List<int>();
            var subscription = _model.Health.RegisterWithInitValue(values.Add);
            var settings = Settings();
            settings.Turret.Range = .1f;
            settings.Plane.AttackRange = 20;
            _battle.StartBattle(settings);
            Assert.That(values, Is.EqualTo(new[] { 0, 100000 }));
            Advance(10);
            Assert.That(values.Count, Is.EqualTo(2), "生命没有变化时不能每帧发出通知");
            Advance(30);
            Assert.That(values[values.Count - 1], Is.LessThan(100000));
            int count = values.Count;
            subscription.UnRegister();
            _battle.StartBattle(settings);
            Advance(60);
            Assert.That(values.Count, Is.EqualTo(count));
        }

        [Test]
        public void CountdownPublishesWholeSecondsAndFreezesDuringPause()
        {
            var values = new List<int>();
            var subscription = _model.RemainingSeconds.RegisterWithInitValue(values.Add);
            var settings = Settings(); settings.RoundSeconds = 5;
            _battle.StartBattle(settings);
            Advance(25);
            Assert.That(values, Is.EqualTo(new[] { 0, 5 }));
            Advance(30);
            Assert.That(values, Is.EqualTo(new[] { 0, 5, 4 }));
            _battle.SetPaused(true);
            Advance(300);
            Assert.That(values.Count, Is.EqualTo(3));
            subscription.UnRegister();
        }

        [Test]
        public void GrowthPropertiesNotifyThresholdChoiceAndRestart()
        {
            var levels = new List<int>(); var experience = new List<int>(); var required = new List<int>();
            var l = _progress.Level.RegisterWithInitValue(levels.Add);
            var e = _progress.Experience.RegisterWithInitValue(experience.Add);
            var r = _progress.RequiredExperience.RegisterWithInitValue(required.Add);
            var settings = Settings(); settings.Growth.Enabled = true;
            settings.Growth.ExperienceCurve = new[] { 10, 50 };
            _battle.StartBattle(settings);
            _architecture.GetSystem<IRunProgressSystem>().AddExperience(17);
            Advance(1);
            Assert.That(_model.Status, Is.EqualTo(BattleStatus.ChoosingUpgrade));
            Assert.That(levels, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(experience, Is.EqualTo(new[] { 0, 17, 7 }));
            Assert.That(required, Is.EqualTo(new[] { 100, 10, 50 }));
            _battle.StartBattle(settings);
            Assert.That(levels[levels.Count - 1], Is.EqualTo(1));
            Assert.That(experience[experience.Count - 1], Is.Zero);
            Assert.That(_progress.ChoicePending, Is.False);
            l.UnRegister(); e.UnRegister(); r.UnRegister();
        }

        [Test]
        public void QfPoolsResetReferencesAndReuseTheirCapacityAcrossThreeRounds()
        {
            var system = (BattleSystem)_battle;
            var enemies = (SimpleObjectPool<EnemyState>)typeof(BattleSystem)
                .GetField("_enemyPool", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(system);
            var bullets = (SimpleObjectPool<ProjectileState>)typeof(BattleSystem)
                .GetField("_bulletPool", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(system);
            Assert.That(enemies.CurCount, Is.EqualTo(100));
            Assert.That(bullets.CurCount, Is.EqualTo(256));
            var settings = Settings(); settings.Turret.Range = .1f;
            settings.Phases = new[] { new SpawnPhase { Interval = .05f, Batch = 8, TankChance = 1 } };
            settings.MaxEnemies = 100; settings.MaxProjectiles = 256;
            settings.Tank.AttackRange = 20; settings.Tank.AttackInterval = .05f;
            settings.Tank.ProjectileSpeed = .1f;
            var firstRoundEnemies = new HashSet<EnemyState>();
            var firstRoundBullets = new HashSet<ProjectileState>();
            for (int round = 0; round < 3; round++)
            {
                _battle.StartBattle(settings); Advance(150);
                Assert.That(_model.Enemies.Count, Is.EqualTo(100));
                Assert.That(_model.Projectiles.Count, Is.EqualTo(256));
                foreach (var enemy in _model.Enemies)
                {
                    if (round == 0) firstRoundEnemies.Add(enemy);
                    else Assert.That(firstRoundEnemies.Contains(enemy), Is.True, "重开不应新建逻辑敌人");
                }
                foreach (var bullet in _model.Projectiles)
                {
                    if (round == 0) firstRoundBullets.Add(bullet);
                    else Assert.That(firstRoundBullets.Contains(bullet), Is.True, "重开不应新建逻辑弹丸");
                }
                _battle.StopBattle(); _battle.StopBattle();
                Assert.That(enemies.CurCount, Is.EqualTo(100), "重复停止不能二次回收");
                Assert.That(bullets.CurCount, Is.EqualTo(256));
                foreach (var enemy in firstRoundEnemies)
                {
                    Assert.That(enemy.Id, Is.Zero); Assert.That(enemy.Health, Is.Zero);
                    Assert.That(enemy.Position, Is.EqualTo(Vector2.zero)); Assert.That(enemy.Definition, Is.Null);
                }
                foreach (var bullet in firstRoundBullets)
                {
                    Assert.That(bullet.Id, Is.Zero); Assert.That(bullet.Hostile, Is.False);
                    Assert.That(bullet.Direction, Is.EqualTo(Vector2.zero));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TargetIndexesMatchLiveObjectsAfterHitsExpirySkillAndRestart(bool slowProjectiles)
        {
            var settings = Settings();
            settings.RoundSeconds = 35; settings.Turret.Range = 30;
            settings.Phases = new[] { new SpawnPhase { Interval = .1f, Batch = 2, TankChance = .35f } };
            if (slowProjectiles)
            {
                settings.Turret.ProjectileSpeed = .1f; settings.Turret.FireInterval = .05f;
                settings.Plane.Health = settings.Tank.Health = 100000;
            }
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var enemies = (Dictionary<int, EnemyState>)typeof(BattleSystem).GetField("_enemiesById", flags).GetValue(_battle);
            var incoming = (Dictionary<int, int>)typeof(BattleSystem).GetField("_incomingDamage", flags).GetValue(_battle);
            var targetField = typeof(ProjectileState).GetField("TargetId", flags);
            var damageField = typeof(ProjectileState).GetField("Damage", flags);
            for (int round = 0; round < 2; round++)
            {
                _battle.StartBattle(settings);
                for (int step = 0; step < 1750; step++)
                {
                    if (step % 300 == 0) _battle.CastSkill();
                    _battle.Tick(.02f);
                    if (step % 25 != 0) continue;
                    Assert.That(enemies.Count, Is.EqualTo(_model.Enemies.Count));
                    foreach (var enemy in _model.Enemies) Assert.That(enemies[enemy.Id], Is.SameAs(enemy));
                    var expected = new Dictionary<int, int>();
                    foreach (var bullet in _model.Projectiles)
                    {
                        if (bullet.Hostile) continue;
                        int target = (int)targetField.GetValue(bullet), damage = (int)damageField.GetValue(bullet);
                        expected.TryGetValue(target, out int amount); expected[target] = amount + damage;
                    }
                    Assert.That(incoming, Is.EquivalentTo(expected), "命中、失去目标或超时后应撤销在途伤害");
                }
                _battle.StopBattle();
                Assert.That(enemies.Count, Is.Zero); Assert.That(incoming.Count, Is.Zero);
            }
        }
    }
}
