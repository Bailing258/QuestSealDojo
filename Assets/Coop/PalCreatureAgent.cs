using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    /// <summary>
    /// 单个活体帕鲁生态与交互 AI：
    /// 具备巡逻、绿洲觅食/戏水、受惊四散、领地威慑、同伴受击支援、元素反击与受伤受击反馈！
    /// </summary>
    public sealed class PalCreatureAgent : MonoBehaviour
    {
        public string speciesName = "暴电熊";
        public int level = 35;
        public int affinity = 4; // 1=地 2=水 3=风 4=火
        public int maxHp = 180;
        public int currentHp = 180;
        public PalRole role = PalRole.ColossalBoss;
        public float baseScale = 4.6f;
        public float patrolRadius = 5.5f;
        public float moveSpeed = 1.6f;
        public float hitRadius = 1.4f;
        public Vector3 homePosition;
        public Font uiFont;

        PalHealthBar healthBar;
        MeshRenderer[] renderers;
        MaterialPropertyBlock flashBlock;
        Vector3 wanderTarget;
        float stateTimer, hopPhase, recoilTimer, respawnTimer, attackCooldown;
        float hitFlashTimer, hitStopTimer, staggerTilt;
        Vector3 knockbackVel, staggerAxis = Vector3.right;
        Color hitFlashColor = Color.white;
        // 4 Live Elemental Status Effects: 0=None, 1=Burn, 2=Chill, 3=Shock, 4=Stagger
        int activeStatus;
        float statusTimer, statusTickTimer, timeStopTimer;
        Transform statusAuraRing;
        MeshRenderer statusAuraMr;
        MaterialPropertyBlock statusMpb;
        bool aggro, fleeing;
        Vector3 fleeDir;
        bool dead;

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int Tint2Id = Shader.PropertyToID("_Tint2");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int StyleId = Shader.PropertyToID("_Style");

        public bool IsAlive => !dead && currentHp > 0;
        public Vector3 CenterWorld => transform.position + Vector3.up * (baseScale * 0.52f);

        public void Configure(string nameStr, int lv, int elem, int hpVal, PalRole palRole, float scaleVal, float patrol, float speed, Font font)
        {
            speciesName = nameStr;
            level = lv;
            affinity = Mathf.Clamp(elem, 1, 4);
            maxHp = hpVal;
            currentHp = hpVal;
            role = palRole;
            baseScale = scaleVal;
            patrolRadius = patrol;
            moveSpeed = speed;
            hitRadius = Mathf.Clamp(scaleVal * 0.38f, 0.55f, 2.4f);
            homePosition = transform.position;
            uiFont = font;
            transform.localScale = Vector3.one * baseScale;
            AttachBar();
        }

        public void AttachBar()
        {
            bool boss = role == PalRole.ColossalBoss || role == PalRole.ArchGuardian;
            float headOffset = boss ? 1.16f : 1.32f;
            healthBar = PalHealthBar.Attach(transform, speciesName, level, affinity, maxHp, boss, headOffset, uiFont);
            healthBar.SetHp(currentHp, maxHp);
        }

        void OnEnable() => PalEcosystem.Register(this);
        void OnDisable() => PalEcosystem.Unregister(this);

        void Start()
        {
            homePosition = transform.position;
            renderers = GetComponentsInChildren<MeshRenderer>(true);
            flashBlock = new MaterialPropertyBlock();
            hopPhase = Random.value * 6.28f;
            PickNewWanderTarget();
            if (!healthBar) AttachBar();
        }

        void PickNewWanderTarget()
        {
            Vector2 rnd = Random.insideUnitCircle * patrolRadius;
            wanderTarget = homePosition + new Vector3(rnd.x, 0f, rnd.y);
            stateTimer = Random.Range(2.4f, 5.8f);
        }

        public void ApplyTimeStop(float duration)
        {
            timeStopTimer = Mathf.Max(timeStopTimer, duration);
        }

        public void PullToward(Vector3 center, float pullSpeed, float dt)
        {
            if (dead) return;
            Vector3 to = Vector3.ProjectOnPlane(center - transform.position, Vector3.up);
            float dist = to.magnitude;
            if (dist < 1.25f) return;
            float bossResist = (role == PalRole.ColossalBoss || role == PalRole.ArchGuardian) ? 0.52f : 1.15f;
            Vector3 step = (to / dist) * (pullSpeed * bossResist * dt);
            Vector3 next = transform.position + step;
            if (Physics.Raycast(next + Vector3.up * 4f, Vector3.down, out var hit, 10f, 1 << SealEffects.FieldLayer))
                next.y = hit.point.y;
            transform.position = next;
        }

        public void AlertPack(Vector3 threatPos, bool scatter)
        {
            if (dead) return;
            if (scatter && (role == PalRole.OasisGrazer || role == PalRole.LagoonSwimmer))
            {
                fleeing = true;
                fleeDir = Vector3.ProjectOnPlane(transform.position - threatPos, Vector3.up);
                if (fleeDir.sqrMagnitude < 0.01f) fleeDir = Random.onUnitSphere;
                fleeDir.y = 0f; fleeDir.Normalize();
                stateTimer = 3.2f;
            }
            else if (role != PalRole.OasisGrazer && role != PalRole.LagoonSwimmer)
            {
                aggro = true;
                stateTimer = 8.5f;
            }
        }

        void ApplyElementalStatus(int spellKind, Vector3 hitPoint)
        {
            int newStatus = 0;
            string label = "";
            Color col = Color.white;
            if (spellKind == 4 || spellKind == 8 || spellKind == 9 || spellKind == 11) { newStatus = 1; label = "灼烧！"; col = new Color(1f, 0.36f, 0.08f); }
            else if (spellKind == 2 || spellKind == 10) { newStatus = 2; label = "冰缓！"; col = new Color(0.28f, 0.90f, 1f); }
            else if (spellKind == 5) { newStatus = 3; label = "感电！"; col = new Color(0.66f, 0.86f, 1f); }
            else { newStatus = 4; label = "破甲硬直！"; col = new Color(1f, 0.82f, 0.28f); }

            activeStatus = newStatus;
            statusTimer = 4.2f;
            statusTickTimer = 0.85f;
            DamagePopup.Spawn(hitPoint + Vector3.up * 0.95f, label, col, uiFont, false);

            if (!statusAuraRing)
            {
                var sgo = new GameObject("StatusAuraRing");
                sgo.transform.SetParent(transform, false);
                sgo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                sgo.transform.localScale = Vector3.one * 0.72f;
                sgo.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
                statusAuraMr = sgo.AddComponent<MeshRenderer>();
                statusAuraMr.sharedMaterial = SpellForms.Material(null);
                SpellForms.SetupRenderer(statusAuraMr);
                statusMpb = new MaterialPropertyBlock();
                statusAuraRing = sgo.transform;
            }
            statusAuraRing.gameObject.SetActive(true);
            statusMpb.SetColor(TintId, col);
            statusMpb.SetColor(Tint2Id, Color.white);
            statusMpb.SetFloat(StyleId, newStatus == 3 ? 3f : 2f);
            statusMpb.SetFloat(AlphaId, 0.85f);
            statusAuraMr.SetPropertyBlock(statusMpb);
        }

        public void TakeSpellHit(SpellMix spell, Vector3 hitPoint, Vector3 spellDir, SealEffects fx, float dmgMult = 1f, int impactElement = 0,int field=0)
        {
            if (dead) return;
            int reaction = Affinities.Reaction(spell.kind, affinity);
            float vulnMult = activeStatus == 4 ? 1.25f : 1.0f;
            int dmg = Mathf.RoundToInt(Affinities.Damage(spell.power, reaction) * 6f * Mathf.Max(0.5f, dmgMult) * vulnMult);
            currentHp = Mathf.Max(0, currentHp - dmg);
            recoilTimer = 0.30f;
            hitFlashTimer = 0.22f;
            hitFlashColor = reaction > 0 ? new Color(1f, 0.92f, 0.42f) : Color.Lerp(spell.Tint, Color.white, 0.55f);
            if (reaction > 0 || dmgMult >= 1.5f) hitStopTimer = 0.045f; // Crisp hit-stop impact punch!

            // Physical directional knockback & backward stagger tilt!
            Vector3 push = Vector3.ProjectOnPlane(spellDir, Vector3.up);
            if (push.sqrMagnitude < 0.001f) push = -transform.forward;
            push.Normalize();
            float kbForce = (role == PalRole.ColossalBoss ? 2.4f : 5.8f) * (reaction > 0 ? 1.45f : 1.0f);
            knockbackVel = push * kbForce;
            staggerAxis = Vector3.Cross(Vector3.up, push).normalized;
            staggerTilt = role == PalRole.ColossalBoss ? 14f : 24f;

            // Spawn visceral elemental hit impact shockwave & shards right on the monster!
            SpellImpactEffects.Spawn(hitPoint, spellDir, impactElement > 0 ? impactElement : spell.kind, spell.power, reaction > 0 || spell.power >= 3,field);
            ApplyElementalStatus(spell.kind, hitPoint);

            if (healthBar) healthBar.SetHp(currentHp, maxHp);

            string popText = reaction > 0 ? $"-{dmg} 克制暴击！" : (reaction < 0 ? $"-{dmg} 抵抗" : $"-{dmg}");
            Color popCol = reaction > 0 ? new Color(1f, 0.84f, 0.22f) : (reaction < 0 ? new Color(0.72f, 0.78f, 0.92f) : Color.white);
            DamagePopup.Spawn(hitPoint + Vector3.up * 0.45f, popText, popCol, uiFont, reaction > 0 || role == PalRole.ColossalBoss);

            // Ecological reaction: notify nearby flock/packmates & territory Boss!
            PalEcosystem.NotifyNearby(transform.position, Camera.main ? Camera.main.transform.position : hitPoint - spellDir * 4f,
                role == PalRole.OasisGrazer || role == PalRole.LagoonSwimmer);

            if (role == PalRole.OasisGrazer || role == PalRole.LagoonSwimmer)
                AlertPack(hitPoint - spellDir * 3f, true);
            else
                aggro = true;

            if (currentHp <= 0)
            {
                dead = true;
                activeStatus = 0; statusTimer = 0f;
                if (statusAuraRing) statusAuraRing.gameObject.SetActive(false);
                bool isBoss = role == PalRole.ColossalBoss || role == PalRole.ArchGuardian;
                respawnTimer = isBoss ? 22f : 14f;
                // Dramatic elemental defeat explosion!
                SpellImpactEffects.Spawn(CenterWorld, Vector3.up, affinity, 3, true);
                if (fx)
                {
                    var c = SpellVfxCatalog.ElementColor(affinity);
                    for (int i = 0; i < 24; i++)
                        fx.WandParticle(CenterWorld, Random.onUnitSphere * 2.8f, c, 0.18f, 0.65f, false, 0f);
                }
                if (GrimoireProgression.Active != null)
                {
                    var unlocked = GrimoireProgression.Active.OnPalDefeated(speciesName, isBoss);
                    if (unlocked.Count > 0)
                    {
                        string names = string.Join("、", unlocked.ConvertAll(u => u.name));
                        DamagePopup.Spawn(CenterWorld + Vector3.up * 1.1f, $"✦ 魔典解锁：{names}", new Color(1f, 0.90f, 0.34f), uiFont, true);
                    }
                }
                SetVisible(false);
            }
        }

        public void SetCaptureHidden(bool hidden)
        {
            dead = hidden;
            SetVisible(!hidden);
        }

        public void OnCaptured()
        {
            dead = true;
            activeStatus = 0;
            statusTimer = 0f;
            if (statusAuraRing) statusAuraRing.gameObject.SetActive(false);
            bool isBoss = role == PalRole.ColossalBoss || role == PalRole.ArchGuardian;
            respawnTimer = isBoss ? 25f : 16f;
            SetVisible(false);
            if (GrimoireProgression.Active != null)
            {
                var unlocked = GrimoireProgression.Active.OnPalDefeated(speciesName, isBoss);
                if (unlocked.Count > 0)
                {
                    string names = string.Join("、", unlocked.ConvertAll(u => u.name));
                    DamagePopup.Spawn(CenterWorld + Vector3.up * 1.1f, $"✦ 收服解锁魔典：{names}", new Color(1f, 0.90f, 0.34f), uiFont, true);
                }
            }
        }

        void SetVisible(bool show)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = show;
            foreach (var c in GetComponentsInChildren<Canvas>(true)) c.enabled = show;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dead)
            {
                respawnTimer -= dt;
                if (respawnTimer <= 0f)
                {
                    dead = false;
                    aggro = false; fleeing = false;
                    currentHp = maxHp;
                    transform.position = homePosition;
                    SetVisible(true);
                    if (healthBar) healthBar.SetHp(currentHp, maxHp);
                }
                return;
            }

            // Hit-stop micro-freeze for crisp heavy-hit impact weight!
            if (hitStopTimer > 0f)
            {
                hitStopTimer -= dt;
                return;
            }
            if (timeStopTimer > 0f)
            {
                timeStopTimer -= dt;
                dt *= 0.08f; // Chrono-Stasis Time-Stop crawls monster movement to 8%!
            }

            // Material emissive white-elemental body hit-flash!
            if (hitFlashTimer > 0f && renderers != null && flashBlock != null)
            {
                hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);
                float flash = Mathf.Clamp01(hitFlashTimer / 0.22f);
                Color em = hitFlashColor * (flash * 2.6f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (!r || r.GetComponentInParent<PalHealthBar>() || r.name == "StatusAuraRing") continue;
                    r.GetPropertyBlock(flashBlock);
                    flashBlock.SetColor(EmissionColorId, em);
                    if (flash <= 0.001f) flashBlock.Clear();
                    r.SetPropertyBlock(flashBlock);
                }
            }

            // Apply physical knockback velocity & smooth decay
            if (knockbackVel.sqrMagnitude > 0.01f)
            {
                Vector3 kbPos = transform.position + knockbackVel * dt;
                if (Physics.Raycast(kbPos + Vector3.up * 4f, Vector3.down, out var kbHit, 10f, 1 << SealEffects.FieldLayer))
                    kbPos.y = kbHit.point.y;
                transform.position = kbPos;
                knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, 1f - Mathf.Exp(-7.5f * dt));
            }
            if (staggerTilt > 0.1f)
            {
                staggerTilt = Mathf.MoveTowards(staggerTilt, 0f, 55f * dt);
            }

            // Live Elemental Status Effect Tick (Burn DoT / Chill Slow / Shock Jitter / Stagger Halo!)
            float statusSpeedMult = 1f;
            if (activeStatus > 0)
            {
                statusTimer -= dt;
                if (statusAuraRing) statusAuraRing.Rotate(Vector3.up, (activeStatus == 3 ? 280f : 110f) * dt, Space.Self);
                if (activeStatus == 2) statusSpeedMult = 0.45f; // Chilled 55% slow!
                if (activeStatus == 1 || activeStatus == 3)
                {
                    statusTickTimer -= dt;
                    if (statusTickTimer <= 0f)
                    {
                        statusTickTimer = 0.95f;
                        int dot = activeStatus == 1 ? 10 : 7;
                        currentHp = Mathf.Max(1, currentHp - dot);
                        if (healthBar) healthBar.SetHp(currentHp, maxHp);
                        recoilTimer = Mathf.Max(recoilTimer, 0.12f);
                        DamagePopup.Spawn(CenterWorld + Vector3.up * 0.4f, activeStatus == 1 ? $"-{dot} 灼烧" : $"-{dot} 感电",
                            activeStatus == 1 ? new Color(1f, 0.42f, 0.12f) : new Color(0.6f, 0.9f, 1f), uiFont, false);
                    }
                }
                if (statusTimer <= 0f)
                {
                    activeStatus = 0;
                    if (statusAuraRing) statusAuraRing.gameObject.SetActive(false);
                }
            }

            // Hit squash-recoil & bright flash
            if (recoilTimer > 0f)
            {
                recoilTimer -= dt;
                float s = 1f + Mathf.Sin(recoilTimer * 28f) * 0.11f;
                transform.localScale = new Vector3(baseScale * s, baseScale * (2f - s), baseScale * s);
            }
            else
            {
                float breath = 1f + Mathf.Sin(Time.time * (role == PalRole.ColossalBoss ? 1.8f : 3.2f) + hopPhase) * 0.022f;
                transform.localScale = new Vector3(baseScale, baseScale * breath, baseScale);
            }

            Transform playerEye = Camera.main ? Camera.main.transform : null;
            Vector3 playerPos = playerEye ? playerEye.position : Vector3.zero;
            float distToPlayer = playerEye ? Vector3.ProjectOnPlane(playerPos - transform.position, Vector3.up).magnitude : 999f;

            // Player proximity ecological sensing
            if (playerEye && distToPlayer < (role == PalRole.ColossalBoss ? 10.5f : 5.2f))
            {
                if (role == PalRole.ColossalBoss || role == PalRole.PackScout || role == PalRole.ArchGuardian)
                    aggro = true;
            }
            else if (distToPlayer > 22f)
            {
                aggro = false;
            }

            Vector3 moveGoal = wanderTarget;
            float speed = moveSpeed;
            bool moving = false;

            if (fleeing)
            {
                stateTimer -= dt;
                moveGoal = transform.position + fleeDir * 4f;
                speed = moveSpeed * 1.9f;
                moving = true;
                if (stateTimer <= 0f) { fleeing = false; PickNewWanderTarget(); }
            }
            else if (aggro && playerEye)
            {
                float stopDist = role == PalRole.ColossalBoss ? 5.6f : 2.6f;
                if (distToPlayer > stopDist && Vector3.ProjectOnPlane(transform.position - homePosition, Vector3.up).magnitude < patrolRadius + 7f)
                {
                    moveGoal = new Vector3(playerPos.x, transform.position.y, playerPos.z);
                    speed = moveSpeed * 1.35f;
                    moving = true;
                }
                else
                {
                    // Face player menacingly & emit periodic elemental taunt sparks!
                    Vector3 face = Vector3.ProjectOnPlane(playerPos - transform.position, Vector3.up);
                    if (face.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized), 5f * dt);
                    attackCooldown -= dt;
                    if (attackCooldown <= 0f)
                    {
                        attackCooldown = role == PalRole.ColossalBoss ? 3.4f : 2.6f;
                        recoilTimer = 0.18f; // Roar/lunge bounce!
                        if ((role == PalRole.ColossalBoss || role == PalRole.ArchGuardian) && playerEye)
                        {
                            var fxObj = Object.FindFirstObjectByType<SealEffects>();
                            PalBossProjectile.Spawn(this, CenterWorld + transform.forward * 1.25f, playerEye.position, affinity, fxObj, uiFont);
                            ArcaneAudioHaptics.PlayCast(CenterWorld, affinity, 2);
                        }
                    }
                }
            }
            else
            {
                // Peaceful autonomous oasis ecology (grazing, drinking, patrolling)
                stateTimer -= dt;
                Vector3 toGoal = Vector3.ProjectOnPlane(wanderTarget - transform.position, Vector3.up);
                if (toGoal.magnitude > 0.45f)
                {
                    moving = true;
                }
                else
                {
                    // Gentle curious glance if player is nearby
                    if (playerEye && distToPlayer < 6.5f && (role == PalRole.OasisGrazer || role == PalRole.LagoonSwimmer))
                    {
                        Vector3 look = Vector3.ProjectOnPlane(playerPos - transform.position, Vector3.up);
                        if (look.sqrMagnitude > 0.01f)
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), 3f * dt);
                    }
                    if (stateTimer <= 0f) PickNewWanderTarget();
                }
            }

            if (moving)
            {
                Vector3 stepDir = Vector3.ProjectOnPlane(moveGoal - transform.position, Vector3.up);
                if (stepDir.sqrMagnitude > 0.001f)
                {
                    stepDir.Normalize();
                    Vector3 nextPos = transform.position + stepDir * (speed * statusSpeedMult * dt);
                    // Stay softly grounded via downward raycast onto terrain
                    if (Physics.Raycast(nextPos + Vector3.up * 4f, Vector3.down, out var hit, 10f, 1 << SealEffects.FieldLayer))
                        nextPos.y = hit.point.y;
                    else
                        nextPos.y = homePosition.y;
                    // Playful hop stride for small mobs, heavy lumbering sway for colossal bosses!
                    hopPhase += dt * (role == PalRole.ColossalBoss ? 4.5f : 10.5f) * statusSpeedMult;
                    float hop = Mathf.Abs(Mathf.Sin(hopPhase)) * (role == PalRole.ColossalBoss ? 0.08f : 0.14f);
                    transform.position = new Vector3(nextPos.x, nextPos.y + hop, nextPos.z);
                    Quaternion targetRot = Quaternion.LookRotation(stepDir);
                    if (staggerTilt > 0.1f) targetRot = Quaternion.AngleAxis(staggerTilt, staggerAxis) * targetRot;
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 5.5f * dt);
                }
            }
        }
    }
}
