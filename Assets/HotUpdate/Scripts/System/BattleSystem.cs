using System;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace HotUpdate.Battle
{
    /// <summary>QF 战斗规则接口，统一接收开局、帧驱动、暂停和玩家操作。</summary>
    public interface IBattleSystem : ISystem
    {
        /// <summary>结束旧局并复制配置，重置成长、计时、技能与随机源后开始新局。</summary>
        /// <param name="settings">开局时复制与校验的战斗参数。</param>
        void StartBattle(BattleSettings settings);
        /// <summary>接收有效帧时间并按固定步推进；单帧最多接收四分之一秒。</summary>
        /// <param name="deltaTime">本帧有效游戏秒数，非法值或非正值被忽略。</param>
        void Tick(float deltaTime);
        /// <summary>在可释放时锁定最密集且更靠近基地的敌群，开始范围提示并进入冷却；返回是否成功。</summary>
        bool CastSkill();
        /// <summary>保存并恢复暂停前的运行/选卡状态，清空余量以避免后台补算。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        void SetPaused(bool paused);
        /// <summary>停止当前局并回收敌人与弹丸，清空技能待结算状态和固定步余量。</summary>
        void StopBattle();
        /// <summary>校验并提交候选，应用即时恢复与冷却变化；经验溢出时继续发起下一轮选卡。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="token">当前候选令牌，必须与模型一致。</param>
        bool ChooseUpgrade(int index,int token);
    }

    /// <summary>纯逻辑固定步长模拟；没有场景、UI 或异步资源依赖。</summary>
    public sealed class BattleSystem : AbstractSystem, IBattleSystem
    {
        /// <summary>炮塔在战场中的固定逻辑坐标，也是自动选敌的距离原点。</summary>
        public static readonly Vector2 TurretPosition = new Vector2(0, 1);
        /// <summary>固定模拟步长，单位为秒；每秒执行五十次规则结算。</summary>
        private const float Step = .02f;
        /// <summary>战斗系统唯一写入的单局状态。</summary>
        private BattleModel _model;
        /// <summary>经验和三选一规则系统。</summary>
        private IRunProgressSystem _growth;
        /// <summary>成长只读接口，用于共享本局强化实例。</summary>
        private IRunProgressModel _progress;
        /// <summary>手动暂停前的运行/选卡状态，继续时恢复该状态。</summary>
        private BattleStatus _resumeStatus = BattleStatus.Running;
        /// <summary>本轮已射击的敌人编号，防止多重射击重复选中同一目标。</summary>
        private readonly HashSet<int> _shotTargets = new HashSet<int>();
        /// <summary>本局刷怪专用随机源，与选卡随机源独立。</summary>
        private System.Random _random;
        /// <summary>
        /// _accumulator：尚不足一个固定步的累计秒数，暂停和重开时清零。
        /// _spawnTimer：距离下一批刷怪的剩余秒数。
        /// _turretTimer：炮塔距离下次射击的剩余秒数。
        /// </summary>
        private float _accumulator, _spawnTimer, _turretTimer;
        /// <summary>
        /// _id：本局敌人与弹丸共用的递增编号。
        /// _survivalScore：已计入总分的累计生存分，差量增加以避免重复计分。
        /// </summary>
        private int _id, _survivalScore;
        /// <summary>当前刷怪阶段的零基索引。</summary>
        private int _phaseIndex;
        /// <summary>本系统独立持有的 QF 敌人池；预热至允许的最大容量，跨局复用。</summary>
        private readonly SimpleObjectPool<EnemyState> _enemyPool = new SimpleObjectPool<EnemyState>(
            () => new EnemyState(), enemy => enemy.ResetForPool(), initCount: 100);
        /// <summary>本系统独立持有的 QF 弹丸池；重置回调清空目标与溅射，避免跨局残留。</summary>
        private readonly SimpleObjectPool<ProjectileState> _bulletPool = new SimpleObjectPool<ProjectileState>(
            () => new ProjectileState(), bullet => bullet.ResetForPool(), initCount: 256);
        /// <summary>按唯一编号索引存活敌人；弹丸逐步跟踪不再线性遍历全部敌人。</summary>
        private readonly Dictionary<int, EnemyState> _enemiesById = new Dictionary<int, EnemyState>(100);
        /// <summary>每个目标已经承诺的在途直击伤害；随友弹创建/回收增减，选敌时直接查询。</summary>
        private readonly Dictionary<int, int> _incomingDamage = new Dictionary<int, int>(256);

        /// <summary>获取战斗与成长模型，并连接独立的成长规则系统。</summary>
        protected override void OnInit()
        {
            _model=(BattleModel)this.GetModel<IBattleModel>();
            _growth=this.GetSystem<IRunProgressSystem>();_progress=this.GetModel<IRunProgressModel>();
        }
        /// <summary>架构释放时停止本局，回收逻辑对象并清空成长状态。</summary>
        protected override void OnDeinit() { StopBattle(); _enemyPool.Clear(); _bulletPool.Clear(); }

        /// <summary>结束旧局并复制配置，重置成长、计时、技能与随机源后开始新局。</summary>
        /// <param name="settings">开局时复制与校验的战斗参数。</param>
        public void StartBattle(BattleSettings settings)
        {
            // 先结束上一局并回收活动对象，再复制本局配置；Inspector 调参只影响下一局。
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            StopBattle();
            _model.Config = settings.Snapshot();
            // 零种子每局重新取值；同一个有效种子同时派生刷怪与选卡随机源。
            int seed=settings.RandomSeed==0?Environment.TickCount:settings.RandomSeed;
            _growth.StartRun(_model.Config.Growth,seed);_model.Modifiers=_progress.Modifiers;
            _model.Health.Value = _model.MaxHealth; _model.Elapsed = 0; _model.Score.Value = 0;
            _model.SkillRemaining = 0; _model.Killed = _model.Spawned = _model.SkillCasts = 0;
            _model.SkillPending = false; _model.SkillWarningRemaining = _model.SkillImpactRemaining = 0;
            _model.TurretDirection = Vector2.up;
            _accumulator = _turretTimer = 0; _spawnTimer = .35f; _id = _survivalScore = 0;
            _random = new System.Random(seed);_resumeStatus=BattleStatus.Running;_phaseIndex=0;
            _model.Status = BattleStatus.Running;
        }

        /// <summary>停止当前局并回收敌人与弹丸，清空技能待结算状态和固定步余量。</summary>
        public void StopBattle()
        {
            if (_model == null) return;
            _growth?.StopRun();if(_progress!=null)_model.Modifiers=_progress.Modifiers;
            foreach (var enemy in _model.EnemyList) _enemyPool.Recycle(enemy);
            foreach (var bullet in _model.BulletList) _bulletPool.Recycle(bullet);
            _model.EnemyList.Clear(); _model.BulletList.Clear();
            _enemiesById.Clear(); _incomingDamage.Clear();
            _model.SkillPending = false; _model.SkillWarningRemaining = _model.SkillImpactRemaining = 0;
            _model.Status = BattleStatus.Idle; _accumulator = 0;
        }

        /// <summary>保存并恢复暂停前的运行/选卡状态，清空余量以避免后台补算。</summary>
        /// <param name="paused">是否进入暂停；假表示显式请求继续。</param>
        public void SetPaused(bool paused)
        {
            if(paused&&(_model.Status==BattleStatus.Running||_model.Status==BattleStatus.ChoosingUpgrade))
            {_resumeStatus=_model.Status;_model.Status=BattleStatus.Paused;}
            else if(!paused&&_model.Status==BattleStatus.Paused)_model.Status=_resumeStatus;
            _accumulator = 0; // 不补算切后台之前的余量。
        }

        /// <summary>接收有效帧时间并按固定步推进；单帧最多接收四分之一秒。</summary>
        /// <param name="deltaTime">本帧有效游戏秒数，非法值或非正值被忽略。</param>
        public void Tick(float deltaTime)
        {
            if (_model.Status != BattleStatus.Running || float.IsNaN(deltaTime) || deltaTime <= 0) return;
            // 长帧最多推进 250ms；恢复时由玩家确认，绝不追赶后台时间。
            _accumulator += Mathf.Min(deltaTime, .25f);
            while (_accumulator + .000001f >= Step && _model.Status == BattleStatus.Running)
            { _accumulator -= Step; Simulate(Step); }
        }

        /// <summary>完成一次固定步的技能、刷怪、移动与攻击结算，按失败、胜利、升级顺序判断结果。</summary>
        /// <param name="dt">一次推进的有效游戏秒数。</param>
        private void Simulate(float dt)
        {
            // 一个固定步内完成技能、刷怪、移动、攻击和弹丸结算，最后才判胜负与升级。
            // 本局配置快照，整个固定步使用同一份规则参数。
            var c = _model.Config;
            _model.Elapsed = Mathf.Min(c.RoundSeconds, _model.Elapsed + dt);
            // 按完整存活秒数计算累计生存分，只把与已计入分数的差值加到总分。存活一秒计五分
            int survival = Mathf.FloorToInt(_model.Elapsed) * 5;
            _model.Score.Value += survival - _survivalScore; _survivalScore = survival;
            // 战斗时间是否进入了下一波刷怪阶段
            while(_phaseIndex+1<c.Phases.Length && _model.Elapsed>=c.Phases[_phaseIndex+1].StartSecond)
            {
                _phaseIndex++;
                this.SendEvent(new BattleWaveChangedEvent{PhaseIndex=_phaseIndex});
            }
            _model.SkillRemaining = Mathf.Max(0, _model.SkillRemaining - dt);
            //释放技能
            if (_model.SkillPending)
            {
                if (_model.SkillWarningRemaining > 0)
                {
                    _model.SkillWarningRemaining = Mathf.Max(0, _model.SkillWarningRemaining - dt);
                    if (_model.SkillWarningRemaining <= .00001f)
                    {
                        _model.SkillWarningRemaining = 0;
                        this.SendEvent(new BattleVisualEvent(BattleEffect.Skill, _model.SkillCenter, _model.SkillRadius, duration: _model.Config.Skill.ImpactDelay));
                        _model.SkillImpactRemaining = _model.Config.Skill.ImpactDelay;
                        if (_model.SkillImpactRemaining <= 0) ResolveSkillHits();
                    }
                }
                else
                {
                    _model.SkillImpactRemaining = Mathf.Max(0, _model.SkillImpactRemaining - dt);
                    if (_model.SkillImpactRemaining <= .00001f) ResolveSkillHits();
                }
            }
            //刷新敌人间隔
            _spawnTimer -= dt;
            if (_spawnTimer <= 0)
            {
                // 当前刷怪阶段；到达场上数量上限时也消耗这一批机会。
                var phase = c.Phases[_phaseIndex];
                for (int i = 0; i < phase.Batch && _model.EnemyList.Count < c.MaxEnemies; i++) Spawn(phase);
                _spawnTimer += phase.Interval; // 到达上限也消耗本次刷怪，不积压。
            }
            foreach (var enemy in _model.EnemyList)
            {
                // 敌人的本局基础模板，攻击范围、间隔和弹速从此读取。
                var def = enemy.Definition;
                // 移动前到攻击目标点的距离；本步攻击判断使用这一距离。
                var distance = Vector2.Distance(enemy.Position, enemy.Destination);
                if (distance > def.AttackRange)
                    enemy.Position = Vector2.MoveTowards(enemy.Position, enemy.Destination, enemy.MoveSpeed * dt);
                enemy.AttackTimer -= dt;
                if (distance <= def.AttackRange + .02f && enemy.AttackTimer <= 0)
                {
                    enemy.AttackTimer = def.AttackInterval;
                    if (def.Attack == EnemyAttack.Contact) DamageBase(enemy.AttackDamage);
                    else if (CreateBullet(true, enemy.Position, 0, enemy.AttackDamage, def.ProjectileSpeed))
                        Visual(BattleEffect.EnemyShot, enemy.Position);
                }
            }
            if (_model.Health.Value <= 0) { Finish(false); return; }
            _turretTimer = Mathf.Max(0, _turretTimer - dt);
            // 本轮主目标；没有有效目标时不消耗炮塔射击间隔。
            var target = SelectTarget();
            if (target != null)
            {
                _model.TurretDirection = (target.Position - TurretPosition).normalized;
                if (_turretTimer <= 0)
                {
                    _shotTargets.Clear();
                    //是否发射子弹
                    bool fired=false;
                    for(int shot=0;shot<=_model.Modifiers.ExtraShots;shot++)
                    {
                        // 本次射击/弹丸追踪的目标，目标消失则跳过或回收。
                        var victim=shot==0?target:SelectTarget(_shotTargets);
                        if(victim==null)break;
                        if(!CreateBullet(false,TurretPosition,victim.Id,_model.AttackDamage,c.Turret.ProjectileSpeed))break;
                        fired=true;_shotTargets.Add(victim.Id);
                    }
                    if(fired){_turretTimer=_model.FireInterval;Visual(BattleEffect.TurretShot,TurretPosition);}
                }
            }
            //处理所有在飞的子弹
            for (int i = _model.BulletList.Count - 1; i >= 0; i--)
            {
                var bullet = _model.BulletList[i];
                // 本次射击/弹丸追踪的目标，目标消失则跳过或回收。
                var victim = bullet.Hostile ? null : FindEnemy(bullet.TargetId);
                //我方子弹的目标已经死亡，或者子弹飞行时间耗尽，就回收
                if ((!bullet.Hostile && victim == null) || (bullet.Lifetime -= dt) <= 0)
                { RemoveBullet(i); continue; }
                var destination = bullet.Hostile ? Vector2.zero : victim.Position;
                bullet.Direction = (destination - bullet.Position).normalized;
                if (Vector2.Distance(bullet.Position, destination) <= bullet.Speed * dt + .16f)
                {
                    if (bullet.Hostile) DamageBase(bullet.Damage);
                    else
                    {
                        // 先保存命中位置与直击目标编号，避免目标死亡回收后丢失溅射结算依据。
                        var point=victim.Position;int directId=victim.Id;
                        DamageEnemy(victim,bullet.Damage);
                        if(bullet.SplashRatio>0)
                        {
                            Visual(BattleEffect.Splash,point,bullet.SplashRadius);
                            for(int e=_model.EnemyList.Count-1;e>=0;e--)
                            {
                                // 溅射候选；排除直击目标，防止一次炮弹对同一目标重复结算。
                                var other=_model.EnemyList[e];
                                if(other.Id!=directId&&(other.Position-point).sqrMagnitude<=bullet.SplashRadius*bullet.SplashRadius)
                                    DamageEnemy(other,Mathf.Max(1,Mathf.RoundToInt(bullet.Damage*bullet.SplashRatio)));
                            }
                        }
                    }
                    RemoveBullet(i);
                }
                else bullet.Position += bullet.Direction * (bullet.Speed * dt);
            }
            if (_model.Health.Value <= 0) Finish(false);
            else if (_model.Elapsed + .0001f >= c.RoundSeconds) Finish(true);
            else PrepareUpgrade();
        }

        /// <summary>从对象池获取敌人并在出生时锁定当前阶段的属性倍率。</summary>
        /// <param name="phase">当前生效的刷怪阶段，属性倍率在出生时锁定。</param>
        private void Spawn(SpawnPhase phase)
        {
            // 出生时锁定阶段倍率。后续波次不会让场上的敌人突然回血、加速或改变攻击伤害。
            // 使用本阶段概率决定敌人类型，不影响已有敌人。
            bool tank = _random.NextDouble() < phase.TankChance;
            // 选中类型的基础模板，出生倍率只写入敌人独立运行时属性。
            var def = tank ? _model.Config.Tank : _model.Config.Plane;
            // 优先复用空闲逻辑对象，所有会影响下一次使用的字段在出生时重置。
            var enemy = _enemyPool.Allocate();
            enemy.Id = ++_id; enemy.IsTank = tank; enemy.Definition = def;
            enemy.MaxHealth = enemy.Health = Mathf.Max(1,Mathf.CeilToInt(def.Health*phase.HealthMultiplier));
            enemy.AttackDamage = Mathf.Max(1,Mathf.CeilToInt(def.Damage*phase.DamageMultiplier));
            enemy.MoveSpeed = def.Speed*phase.SpeedMultiplier;
            enemy.Position = new Vector2(((float)_random.NextDouble() * 2 - 1) * _model.Config.HalfWidth, _model.Config.SpawnY);
            enemy.Destination = new Vector2(((float)_random.NextDouble() * 2 - 1) * .8f, 0);
            enemy.AttackTimer = .3f;
            _model.EnemyList.Add(enemy); _model.Spawned++;
            _enemiesById.Add(enemy.Id, enemy);
        }

        /// <summary>选择炮塔射程内最近的有效敌人，跳过已选目标及在途直击已足够致死的目标。</summary>
        /// <param name="excluded">本轮已经射击的敌人编号；为空表示没有额外排除项。</param>
        private EnemyState SelectTarget(HashSet<int> excluded=null)
        {
            // 优先处理靠近基地的敌人；扣除已在途的直击伤害，减少向必死目标浪费炮弹。
            // 当前最近的候选及其平方距离；比较平方距离以避免额外开方。
            EnemyState best = null; 
            float nearest = float.MaxValue;
            float nearestB=float.MaxValue;
            foreach (var enemy in _model.EnemyList)
            {
                if(excluded!=null&&excluded.Contains(enemy.Id))continue;
                // 敌人到炮塔的平方距离，射程也以平方比较。
                float distance = (enemy.Position - TurretPosition).sqrMagnitude;
                if (distance > _model.Config.Turret.Range * _model.Config.Turret.Range || distance >= nearest) continue;
                // 在途友方弹丸对此目标承诺的直击伤害；足够致死时保留火力给其他目标。
                _incomingDamage.TryGetValue(enemy.Id, out int incoming);
                if (incoming >= enemy.Health) continue;
                
                best = enemy; nearest = distance;
            }
           
            return best;
        }

        /// <summary>在容量允许时复用弹丸，并锁定发射时的伤害与溅射参数；返回是否创建成功。</summary>
        /// <param name="hostile">是否为敌方弹丸。</param>
        /// <param name="origin">弹丸发射位置，单位为逻辑坐标。</param>
        /// <param name="target">友方弹丸目标的唯一编号，敌方弹丸使用零。</param>
        /// <param name="damage">本次要结算或锁定的伤害值。</param>
        /// <param name="speed">弹丸速度，单位为逻辑单位/秒。</param>
        private bool CreateBullet(bool hostile, Vector2 origin, int target, int damage, float speed)
        {
            if (_model.BulletList.Count >= _model.Config.MaxProjectiles) return false;
            // 复用的弹丸记录；伤害与溅射参数在此刻锁定，不随后续强化改变。
            var bullet = _bulletPool.Allocate();
            bullet.Id = ++_id; bullet.Hostile = hostile; bullet.Position = origin;
            bullet.TargetId = target; bullet.Damage = damage; bullet.Speed = speed; bullet.Lifetime = 20;
            bullet.SplashRatio=hostile?0:_model.Modifiers.SplashRatio;bullet.SplashRadius=hostile?0:_model.Modifiers.SplashRadius;
            bullet.Direction = hostile ? -origin.normalized : _model.TurretDirection;
            _model.BulletList.Add(bullet);
            //是否为敌人子弹
            if (!hostile)
            {
                _incomingDamage.TryGetValue(target, out int incoming);
                _incomingDamage[target] = incoming + damage;
            }
            return true;
        }
        /// <summary>按本局唯一编号查找存活敌人；目标已消失时返回空。</summary>
        /// <param name="id">本局唯一敌人编号。</param>
        private EnemyState FindEnemy(int id)
        { return _enemiesById.TryGetValue(id, out var enemy) ? enemy : null; }
        /// <summary>按活动列表索引移除弹丸，并交回逻辑对象池。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        private void RemoveBullet(int index)
        {
            var bullet = _model.BulletList[index];
            // 先撤销承诺伤害，再清空对象；命中、目标消失及超时均走同一个回收入口。
            if (!bullet.Hostile && _incomingDamage.TryGetValue(bullet.TargetId, out int incoming))
            {
                int remaining = incoming - bullet.Damage;
                if (remaining > 0) _incomingDamage[bullet.TargetId] = remaining;
                else _incomingDamage.Remove(bullet.TargetId);
            }
            _model.BulletList.RemoveAt(index);
            _bulletPool.Recycle(bullet);
        }
        /// <summary>扣除基地生命并广播受击表现，生命最低为零。</summary>
        /// <param name="damage">本次要结算或锁定的伤害值。</param>
        private void DamageBase(int damage)
        { _model.Health.Value = Mathf.Max(0, _model.Health.Value - damage); Visual(BattleEffect.BaseHit, Vector2.zero); }
        /// <summary>结算敌人受伤；死亡时增加得分和经验，广播反馈并回收对象。</summary>
        /// <param name="enemy">要处理的敌人模板或逻辑对象。</param>
        /// <param name="damage">本次要结算或锁定的伤害值。</param>
        /// <param name="skill">是否使用技能命中反馈。</param>
        private void DamageEnemy(EnemyState enemy, int damage, bool skill = false)
        {
            enemy.Health = Mathf.Max(0, enemy.Health - damage);
            Visual(skill ? BattleEffect.SkillHit : BattleEffect.Hit, enemy.Position, .65f, enemy.IsTank);
            if (enemy.Health > 0) return;
            _model.Score.Value += enemy.Definition.Score; _model.Killed++;
            _growth.AddExperience(enemy.Definition.Experience);
            Visual(BattleEffect.Death, enemy.Position, enemy.IsTank ? 1.4f : 1, enemy.IsTank);
            if (_model.EnemyList.Remove(enemy))
            {
                _enemiesById.Remove(enemy.Id);
                _enemyPool.Recycle(enemy);
            }
        }

        /// <summary>在可释放时锁定最密集且更靠近基地的敌群，开始范围提示并进入冷却；返回是否成功。</summary>
        public bool CastSkill()
        {
            if (_model.Status != BattleStatus.Running || _model.SkillRemaining > .0001f || _model.SkillPending) return false;
            var skill = _model.Config.Skill;
            // 无敌人时的默认中心；有敌人时改为覆盖数量最多的候选位置。
            Vector2 center = new Vector2(0, _model.Config.SpawnY * .45f);
            // 记录最大覆盖数；覆盖相同时用更低的纵坐标优先保护基地。
            int bestCount = 0; float bestDanger = float.MaxValue;
            foreach (var candidate in _model.EnemyList)
            {
                // 以当前候选敌人为中心、落在技能半径内的敌人数量。
                int count = 0;
                foreach (var other in _model.EnemyList)
                    if ((candidate.Position - other.Position).sqrMagnitude <= _model.SkillRadius * _model.SkillRadius) count++;
                if (count > bestCount || (count == bestCount && candidate.Position.y < bestDanger))
                { center = candidate.Position; bestCount = count; bestDanger = candidate.Position.y; }
            }
            _model.SkillRemaining = _model.SkillCooldown; _model.SkillCasts++;
            _model.SkillCenter = center; _model.SkillPending = true; _model.SkillWarningRemaining = skill.WarningSeconds;
            this.SendEvent(new BattleVisualEvent(BattleEffect.SkillWarning, center, _model.SkillRadius, duration: skill.WarningSeconds));
            return true;
        }

        /// <summary>按锁定中心与当前技能半径结算范围伤害，并结束本次待命中状态。</summary>
        private void ResolveSkillHits()
        {
            var skill = _model.Config.Skill; var center = _model.SkillCenter;
            _model.SkillPending = false; _model.SkillImpactRemaining = 0;
            this.SendEvent(new BattleVisualEvent(BattleEffect.SkillImpact,center,_model.SkillRadius));
            for (int i = _model.EnemyList.Count - 1; i >= 0; i--)
                if ((_model.EnemyList[i].Position - center).sqrMagnitude <= _model.SkillRadius * _model.SkillRadius)
                    DamageEnemy(_model.EnemyList[i], _model.SkillDamage, true);
        }

        /// <summary>仅在固定步末尾检查升级，进入选卡状态并清空时间余量。</summary>
        private void PrepareUpgrade()
        {
            // 只在固定步末尾进入选卡，避免在删除敌人的循环中同步改变战斗状态。
            if(!_growth.NeedsChoice)return;
            _model.Status=BattleStatus.ChoosingUpgrade;_accumulator=0;
            _growth.OpenChoice(_model.Health.Value,_model.MaxHealth);
        }

        /// <summary>校验并提交候选，应用即时恢复与冷却变化；经验溢出时继续发起下一轮选卡。</summary>
        /// <param name="index">零基列表或卡位索引。</param>
        /// <param name="token">当前候选令牌，必须与模型一致。</param>
        public bool ChooseUpgrade(int index,int token)
        {
            // 先验证当前候选，再应用即时治疗/冷却效果；溢出经验足够时继续开下一轮。
            if(_model.Status!=BattleStatus.ChoosingUpgrade)return false;
            // 保存强化前的生命上限与冷却，用于补充新增生命及按比例缩短当前冷却。
            int oldMaximum=_model.MaxHealth;float oldCooldown=_model.SkillCooldown;
            if(!_growth.TryChoose(index,token,out var selected))return false;
            _model.Health.Value=Mathf.Min(_model.MaxHealth,_model.Health.Value+(_model.MaxHealth-oldMaximum));
            if(selected.Kind==UpgradeKind.Repair)
                _model.Health.Value=Mathf.Min(_model.MaxHealth,_model.Health.Value+Mathf.CeilToInt(_model.MaxHealth*selected.Amount));
            if(selected.Kind==UpgradeKind.SpareScore)_model.Score.Value+=Mathf.RoundToInt(selected.Amount);
            if(selected.Kind==UpgradeKind.SpareRepair)
            {
                if(_model.Health.Value>=_model.MaxHealth)_model.Score.Value+=_model.Config.Growth.SupplyScore;
                else _model.Health.Value=Mathf.Min(_model.MaxHealth,_model.Health.Value+Mathf.CeilToInt(_model.MaxHealth*selected.Amount));
            }
            if(selected.Kind==UpgradeKind.SpareRecharge)
            {if(_model.SkillRemaining<=0)_model.Score.Value+=_model.Config.Growth.SupplyScore;else _model.SkillRemaining=0;}
            if(_model.SkillCooldown<oldCooldown)_model.SkillRemaining*=_model.SkillCooldown/oldCooldown;
            _turretTimer=Mathf.Min(_turretTimer,_model.FireInterval);
            _model.Status=BattleStatus.Running;_accumulator=0;PrepareUpgrade();return true;
        }

        /// <summary>广播战斗表现事件，让 UI 与音频各自决定反馈方式。</summary>
        /// <param name="kind">业务类型枚举。</param>
        /// <param name="position">本次反馈的位置。</param>
        /// <param name="size">本次反馈的尺寸参数。</param>
        /// <param name="tank">是否使用坦克来源标识。</param>
        private void Visual(BattleEffect kind, Vector2 position, float size = 1, bool tank = false) =>
            this.SendEvent(new BattleVisualEvent(kind, position, size, tank));
        /// <summary>记录唯一终局状态，结束技能待结算流程并广播最终结果。</summary>
        /// <param name="won">是否获胜，由战斗规则决定。</param>
        private void Finish(bool won)
        {
            _model.Status = won ? BattleStatus.Won : BattleStatus.Lost;
            _model.SkillPending = false; _model.SkillWarningRemaining = _model.SkillImpactRemaining = 0;
            if (won) _model.Score.Value += 500 + _model.Health.Value / 2;
            this.SendEvent(new BattleEndedEvent { Won = won, Score = _model.Score.Value, Seconds = _model.Elapsed });
        }
    }
}
