#if UNITY_EDITOR || DEVELOPMENT_BUILD
using HotUpdate.Battle;
namespace HotUpdate.Performance
{
    internal static class DevicePerformanceState
    {
        public static ulong StateDigest(IBattleModel model)
        {
            unchecked
            {
                ulong hash = 1469598103934665603UL;
                hash = (hash ^ (uint)model.Health.Value) * 1099511628211UL;
                hash = (hash ^ (uint)model.Score.Value) * 1099511628211UL;
                hash = (hash ^ (uint)model.Elapsed.GetHashCode()) * 1099511628211UL;
                hash = (hash ^ (uint)model.Status) * 1099511628211UL;
                hash = (hash ^ (uint)model.Spawned) * 1099511628211UL;
                hash = (hash ^ (uint)model.Killed) * 1099511628211UL;
                hash = (hash ^ (uint)model.SkillRemaining.GetHashCode()) * 1099511628211UL;
                hash = (hash ^ (uint)model.TurretDirection.GetHashCode()) * 1099511628211UL;
                foreach (var enemy in model.Enemies)
                {
                    hash = (hash ^ (uint)enemy.Id) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.Position.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.Health) * 1099511628211UL;
                    hash = (hash ^ (uint)enemy.AttackTimer.GetHashCode()) * 1099511628211UL;
                }
                foreach (var bullet in model.Projectiles)
                {
                    hash = (hash ^ (uint)bullet.Id) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Position.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.TargetId) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Damage) * 1099511628211UL;
                    hash = (hash ^ (uint)bullet.Hostile.GetHashCode()) * 1099511628211UL;
                }
                return hash;
            }
        }

    }
}
#endif
