using System;
using System.Collections.Generic;
using System.Linq;
using HotUpdate.Battle;
using NUnit.Framework;
using QFramework;
using UnityEngine;

namespace CardboardBattle.Tests
{
    public class PressureTests
    {
        private IArchitecture _a;
        private IBattleSystem _battle;
        private IBattleModel _m;
        [SetUp] public void SetUp(){_a=TestBattleArchitecture.Interface;_battle=_a.GetSystem<IBattleSystem>();_m=_a.GetModel<IBattleModel>();}
        [TearDown] public void TearDown(){_a.Deinit();}
        private void Tick(float seconds){for(int i=0;i<Mathf.CeilToInt(seconds/.02f);i++)_battle.Tick(.02f);}
        [Test] public void PhaseStatsAreSnapshottedPerSpawnAndRestartResetsPressure()
        {
            var c=new BattleSettings{RandomSeed=42,BaseHealth=100000};c.Growth.Enabled=false;c.Turret.Range=.1f;
            c.Phases=new[]{new SpawnPhase{Interval=.5f},new SpawnPhase{StartSecond=1,Interval=.5f,HealthMultiplier=2,DamageMultiplier=3,SpeedMultiplier=1.5f}};
            int waves=0;_a.RegisterEvent<BattleWaveChangedEvent>(_=>waves++);
            _battle.StartBattle(c);Tick(.4f);var early=_m.Enemies[0];
            c.Phases[1].HealthMultiplier=8;Tick(1.1f);var late=_m.Enemies.Last();
            Assert.That(early.MaxHealth,Is.EqualTo(45));Assert.That(late.MaxHealth,Is.EqualTo(90));
            Assert.That(late.Health,Is.EqualTo(90));Assert.That(late.AttackDamage,Is.EqualTo(54));
            Assert.That(late.MoveSpeed,Is.EqualTo(1.875f).Within(.001));Assert.That(late.Definition.Health,Is.EqualTo(45));
            var position=late.Position;_battle.SetPaused(true);Tick(30);
            Assert.That(late.Position,Is.EqualTo(position));Assert.That(waves,Is.EqualTo(1));
            _battle.StartBattle(c);Tick(.4f);Assert.That(_m.Enemies[0].MaxHealth,Is.EqualTo(45));Assert.That(waves,Is.EqualTo(1));
        }
        [TestCase(false)] [TestCase(true)] public void ScaledDamageReachesBaseThroughBothAttackRoutes(bool tank)
        {
            var c=new BattleSettings{BaseHealth=1000,SpawnY=3};c.Growth.Enabled=false;c.Turret.Range=.1f;
            c.Plane.AttackRange=c.Tank.AttackRange=20;c.Tank.ProjectileSpeed=100;
            c.Phases=new[]{new SpawnPhase{Interval=100,TankChance=tank?1:0,HealthMultiplier=2,DamageMultiplier=2}};
            _battle.StartBattle(c);Tick(.8f);
            Assert.That(_m.Health.Value,Is.EqualTo(1000-(tank?48:36)));
        }
        [Test] public void PhaseMultipliersValidateAndNeutralValuesKeepBaseStats()
        {
            var c=new BattleSettings();c.Phases=new[]{new SpawnPhase{HealthMultiplier=float.NaN,DamageMultiplier=float.PositiveInfinity,SpeedMultiplier=-1}};
            var safe=c.Snapshot();Assert.That(safe.Phases[0].HealthMultiplier,Is.EqualTo(1));Assert.That(safe.Phases[0].DamageMultiplier,Is.EqualTo(1));
            Assert.That(safe.Phases[0].SpeedMultiplier,Is.EqualTo(.1f));
        }

        [Serializable] public class Sample
        {
            public int Seed;public bool UseSkill;public string Choices,Result;
            public float Seconds,HealthRatio;public int Health,MaxHealth,Level,Kills,SkillCasts,PeakEnemies;
            public float[] UpgradeSeconds;public int[] HealthAtSeconds;public string[] Upgrades;
        }
        public static Sample Simulate(BattleSettings source,int seed,bool skills,bool offensive)
        {
            var a=TestBattleArchitecture.Interface;var battle=a.GetSystem<IBattleSystem>();var m=a.GetModel<IBattleModel>();var p=a.GetModel<IRunProgressModel>();
            var c=source.Snapshot();c.RandomSeed=seed;battle.StartBattle(c);
            var times=new List<float>();var picks=new List<string>();var health=new List<int>();int peak=0,stamp=0;
            for(int step=0;step<10000;step++)
            {
                if(m.Status==BattleStatus.ChoosingUpgrade)
                {
                    int index=0;
                    if(offensive)
                    {
                        float best=float.MinValue;
                        for(int i=0;i<p.Choices.Count;i++)
                        {
                            var u=p.Choices[i];float score=u.Kind==UpgradeKind.Multishot?100:u.Kind==UpgradeKind.Damage?80:u.Kind==UpgradeKind.FireRate?70:
                                u.Kind==UpgradeKind.Splash?65:u.Kind==UpgradeKind.SkillDamage?50:u.Kind==UpgradeKind.SkillCooldown?45:u.Kind==UpgradeKind.SkillRadius?40:20;
                            if(m.Health.Value<m.MaxHealth*.45f&&(u.Kind==UpgradeKind.Repair||u.Kind==UpgradeKind.Reinforce))score=95;
                            if(score>best){best=score;index=i;}
                        }
                    }
                    else index=times.Count%3;
                    times.Add(m.Elapsed);picks.Add(p.Choices[index].Name);battle.ChooseUpgrade(index,p.OfferToken);continue;
                }
                if(m.Status!=BattleStatus.Running)break;
                if(skills&&m.SkillRemaining<=0&&m.Enemies.Count>=4)battle.CastSkill();
                battle.Tick(.02f);peak=Math.Max(peak,m.Enemies.Count);
                if(m.Elapsed+0.001f>=stamp*15){health.Add(m.Health.Value);stamp++;}
            }
            var result=new Sample{Seed=seed,UseSkill=skills,Choices=offensive?"offensive":"rotating",Result=m.Status.ToString(),Seconds=m.Elapsed,
                Health=m.Health.Value,MaxHealth=m.MaxHealth,HealthRatio=m.Health.Value/(float)m.MaxHealth,Level=p.Level.Value,Kills=m.Killed,SkillCasts=m.SkillCasts,
                PeakEnemies=peak,UpgradeSeconds=times.ToArray(),HealthAtSeconds=health.ToArray(),Upgrades=picks.ToArray()};
            battle.StopBattle();return result;
        }
        [Serializable] private class Report { public Sample[] Samples,Baseline; }
        [Test] public void CompareSkillUseAndUpgradeChoicesAcrossFixedSeeds()
        {
            var source=UnityEditor.AssetDatabase.LoadAssetAtPath<BattleConfig>("Assets/HotUpdate/Configs/BattleConfig.asset").Settings;
            var samples=new List<Sample>();
            foreach(int seed in new[]{1,17,42,101,203,404})
                foreach(bool skills in new[]{false,true})
                    foreach(bool offense in new[]{false,true})samples.Add(Simulate(source,seed,skills,offense));
            var previous=source.Snapshot();previous.Growth.ExperienceCurve=new[]{40,60,90,120,160,210,270,340,420,510,610};
            previous.Phases=new[]{new SpawnPhase{Interval=1.25f},new SpawnPhase{StartSecond=20,Interval=.85f,TankChance=.2f},
                new SpawnPhase{StartSecond=50,Interval=.65f,TankChance=.25f},new SpawnPhase{StartSecond=75,Interval=.48f,TankChance=.3f}};
            var baseline=new List<Sample>();
            foreach(int seed in new[]{1,17,42,101,203,404})foreach(bool skills in new[]{false,true})
                foreach(bool offense in new[]{false,true})baseline.Add(Simulate(previous,seed,skills,offense));
            string json=JsonUtility.ToJson(new Report{Samples=samples.ToArray(),Baseline=baseline.ToArray()},true);
            System.IO.File.WriteAllText("Assets/Art/Documentation/BalanceSimulation.json",json);
            foreach(var s in samples)TestContext.WriteLine($"seed {s.Seed}, skill={s.UseSkill}, {s.Choices}: {s.Result} HP {s.Health}/{s.MaxHealth}, level {s.Level}, upgrades {string.Join(",",s.UpgradeSeconds.Select(t=>t.ToString("F1")))}, peak {s.PeakEnemies}");
            Assert.That(samples.All(s=>s.UpgradeSeconds.Length>0&&s.UpgradeSeconds[0]>=12),Is.True,"首级升级仍太快或经验无效");
            Assert.That(samples.All(s=>s.UpgradeSeconds.Length<=7),Is.True,"90秒内升级过于频繁");
            Assert.That(samples.Any(s=>s.UseSkill&&s.Choices=="offensive"&&s.Result=="Won"),Is.True,"合理使用技能及强化仍无法过关");
            Assert.That(samples.Count(s=>!s.UseSkill&&s.Result=="Won"),Is.LessThan(baseline.Count(s=>!s.UseSkill&&s.Result=="Won")),"不使用技能仍然全部碾压");
        }
    }
}
