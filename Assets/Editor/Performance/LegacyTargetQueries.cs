using System.Collections.Generic;
using HotUpdate.Battle;
using UnityEngine;

namespace CardboardBattle.Performance
{
    /// <summary>
    /// 优化前的两段真实查询实现，仅在 Editor 对比工具中编译，不进入游戏或热更包。
    /// EnemyList/BulletList 改为同一实际 List 的引用，以保持原版枚举方式，无接口枚举分配差异。
    /// 来源快照：Temp/PerformanceBaseline/BattleSystemBeforeIndexing.cs。
    /// </summary>
    internal sealed class LegacyTargetQueries
    {
        private readonly BattleModel _model;
        private readonly List<EnemyState> _enemies;
        private readonly List<ProjectileState> _bullets;

        internal LegacyTargetQueries(IBattleModel model)
        {
            _model = (BattleModel)model;
            _enemies = (List<EnemyState>)model.Enemies;
            _bullets = (List<ProjectileState>)model.Projectiles;
        }

        /// <summary>原版按射程、距离和在途伤害选择目标，保留相同判断顺序。</summary>
        internal EnemyState SelectTarget(HashSet<int> excluded = null)
        {
            EnemyState best = null; float nearest = float.MaxValue;
            foreach (var enemy in _enemies)
            {
                if (excluded != null && excluded.Contains(enemy.Id)) continue;
                float distance = (enemy.Position - BattleSystem.TurretPosition).sqrMagnitude;
                if (distance > _model.Config.Turret.Range * _model.Config.Turret.Range || distance >= nearest) continue;
                int incoming = 0;
                foreach (var bullet in _bullets)
                    if (!bullet.Hostile && bullet.TargetId == enemy.Id) incoming += bullet.Damage;
                if (incoming >= enemy.Health) continue;
                best = enemy; nearest = distance;
            }
            return best;
        }

        /// <summary>原版弹丸逐个查询目标时线性查找所有敌人。</summary>
        internal EnemyState FindEnemy(int id)
        {
            foreach (var enemy in _enemies) if (enemy.Id == id) return enemy;
            return null;
        }

    }
}
