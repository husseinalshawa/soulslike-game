# خطة تنفيذ المرحلة 7 — سرداب الأجراس وصدى الجوقة

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** محتوى ما بعد الخاتمة: سرداب الأجراس تحت الكنيسة، بوس «صدى الجوقة»
المبارز السريع بطورين، وجائزته السلاح السادس «نصل المرتّل».

**Architecture:** `EchoBrain` منطق صافٍ جديد على عقد BossBrain نفسه (لا تعديل
عليه) بغلاف `EchoAvatar` على نمط BossAvatar؛ السرداب صناديق تحت الأرض في
`WorldBuilder.BuildCrypt` (لا مساس بـ WorldHeightmap)؛ النصل من `GearLibrary`؛
البوس يدخل `CombatSim` وحواجسه قبل اللاعب.

**Tech Stack:** Unity 6 (بناء برمجي) + LocalTests (dotnet 8 + NUnit + UnityShim).

**Spec:** `docs/superpowers/specs/2026-12-19-phase7-bell-crypt-design.md`

## Global Constraints

- `./scripts/run-tests.sh` أخضر بعد كل مهمة (187 قائماً + الجديد)؛ الشيم لا
  يشغل Update/OnEnable وGameObject.Find يعيد null.
- أرقام المواصفة حرفياً: البوس 1400hp/90poise/4000 روح/سرعة 6؛ Slash
  (0.45، نافذتا (0,0.15)+(0.35,0.5)، استراحة 0.9، مدى 2.5، 28/20)؛ Thrust
  (0.6، (0,0.2)، 1.1، مدى 6، 45/35)؛ Wave طور2 (0.8، (0,0.2)، 1.3، نصف قطر 5،
  30/25، تُفرض كل ثالثة)؛ الطور 2 عند ≤50%: ترنح هدية 1.0ث ثم إعلان/استراحة
  ×0.8 (النوافذ مطلقة).
- النصل: خفيفة 28/12/13 بـ(0.22,0.15,0.35,0.42) كومبو 4؛ ثقيلة 55/30/24
  بـ(0.5,0.2,0.6,0.8)؛ مدى 2.0 عرض 0.12؛ مهارة Blade Toll: fp 20، دائرية 4،
  ضرر 60/40، (0.4,0.2,0.5,0.9)، hitCount 1.
- مواضع السرداب (CryptFloorY = MarshFloorY − 10): ختم (120,·,94) برسالة
  "The seal holds fast."؛ راحة site 4 عند (120, +1.1, 116)؛ حارسان
  (116,·,120) و(124,·,122)؛ بوابة z=121.5؛ بوس (120, +1.8, 140)؛ قاعة 26×34
  متمركزة (120,·,134) بأربعة أجراس ساقطة برونز (0.45,0.35,0.2).
- راية النصر "THE CHOIR RESTS"؛ علم `EchoDefeated`؛ سيلا مرحلة سادسة بسطريها
  من المواصفة §5 حرفياً.
- الاقتصاد الجديد المثبت: 11850 روحاً ⇒ مستوى 27.

## Review Focus

1. **قنص الصدى النائم بالقذائف** — EchoAvatar صنف جديد لا يغطيه استثناء
   BossAvatar في ProjectileAvatar: يجب تجاهله وهو خامل. (اختباره في المهمة 4.)
2. **تحول الطور مرة واحدة بالضبط** حتى مع ضربات متتالية تحت 50%، ويغلق أي
   نافذة ضرر مفتوحة قبل ترنح الهدية. (المهمة 1.)
3. **الموت أثناء المعركة يعيد كل شيء**: الصحة والطور (PhaseTwo=false) وعداد
   الموجة والبوابة. (المهمتان 1 و5.)
4. **تداخل الختم والمذبح** (4م بينهما): الوقوف بين الاثنين قبل الخاتمة يعطي
   رسالة المذبح الصامت لا رسالة الختم والعكس لا يختلط — أولوية المذبح أولاً
   ثم الختم. (المهمة 5.)
5. **الإحياء بعد موت في القاعة** يعيدك لراحة السرداب (site 4) خارج البوابة
   المعاد فتحها — لا احتجاز خلف ضباب مغلق. (المهمة 5.)

---

### Task 1: EchoBrain — عقل المبارز بطورين

**Files:**
- Create: `Assets/_Game/Scripts/Enemies/EchoBrain.cs`
- Test: `Assets/_Game/Tests/EditMode/EchoBrainTests.cs`

**Interfaces (Produces):**
- `enum EchoAttack { Slash, Thrust, Wave }`
- `enum EchoStateId { Dormant, Approach, Windup, Active, Recovery, Stagger, Dead }`
- `class EchoBrain { void Activate(); void ResetFight(); void NotifyPoiseBroken(); void NotifyDied(); void NotifyHealthRatio(float ratio); void Tick(float dt, float distanceToPlayer); EchoStateId CurrentState; EchoAttack CurrentAttack; bool PhaseTwo; event Action<EchoStateId> StateChanged; event Action<EchoAttack> AttackChosen; event Action<EchoAttack> HitboxOpen; event Action HitboxClose; event Action StaggerEnded; event Action PhaseChanged; }`
- جداول الهجمات والقواعد من Global Constraints حرفياً؛ `TimingScale => PhaseTwo ? 0.8f : 1f` يضرب windup/recovery فقط؛ اختيار الهجمة: موجة مفروضة (طور2، عداد ≥3، مسافة ≤5) ثم Slash ≤2.5 ثم Thrust ≤6 وإلا يبقى Approach؛ `NotifyHealthRatio(r)`: أول r ≤ 0.5 خارج Dormant/Dead ⇒ PhaseTwo + PhaseChanged + إغلاق النافذة المفتوحة + Stagger هدية 1.0ث (الترنح العادي 0.8).

- [ ] **Step 1: اختبارات فاشلة** — `EchoBrainTests`:
  - `Activate_ApproachesThenSlashInRange`: Activate؛ Tick بمسافة 2 → Windup/Slash؛ بعد 0.45 → Active وHitboxOpen مرة؛ النافذة الثانية تفتح عند 0.35 من الطور الفعال وتغلق عند 0.5 → فتحتان/غلقتان ثم Recovery وبعد 0.9 → Approach.
  - `Thrust_ChosenAtRange`: مسافة 4 → Thrust.
  - `PhaseTwo_OnceWithGiftStagger`: أثناء Windup افتح... استدعِ NotifyHealthRatio(0.49) → PhaseChanged مرة، PhaseTwo، CurrentState==Stagger؛ Tick(0.9) ما زال Stagger (هدية 1.0)؛ Tick(0.2) → Approach؛ NotifyHealthRatio(0.3) ثانية → لا حدث ثانٍ (Review Focus 2).
  - `PhaseTwo_ScalesWindupAndForcesWaveEveryThird`: في الطور 2 بمسافة 2: هجمتان عاديتان ثم الثالثة Wave (مسافة ≤5)؛ وwindup الـ Slash صار 0.36 (Tick 0.35 ما زال Windup ثم 0.02 → Active).
  - `ResetFight_ClearsPhaseAndCounters` (Review Focus 3): طور 2 بعداد موجة متقدم → ResetFight → Dormant وPhaseTwo==false؛ Activate ثانية → الهجمات الثلاث الأولى بلا موجة وwindup كامل.
  - `PoiseBreak_ClosesWindowAndRecovers`: كسر أثناء Active يغلق النافذة ويدخل Stagger 0.8 ثم Approach.
- [ ] **Step 2: شغّل — فشل ترجمة.** `./scripts/run-tests.sh`
- [ ] **Step 3: نفّذ EchoBrain** (بنية BossBrain كمرجع أسلوبي؛ AttackDef داخلية بجداول الثوابت).
- [ ] **Step 4: شغّل — أخضر.**
- [ ] **Step 5: Commit** — `feat: echo brain — fast two-phase duelist`

### Task 2: نصل المرتّل في GearLibrary

**Files:**
- Modify: `Assets/_Game/Scripts/Data/GearLibrary.cs`
- Test: إضافة لـ`Assets/_Game/Tests/EditMode/GearLibraryTests.cs`

**Interfaces (Produces):** `GearLibrary.CantorsBlade()` باسم "Cantor's Blade"
ومهارة "Blade Toll" — كل الأرقام من Global Constraints.

- [ ] **Step 1: اختبار فاشل** — `CantorsBlade_FastKatana_BladeToll`: يثبت كل أرقام النصل (الاسمين، 28/12/13، timeline الخفيفة، كومبو 4، مدى 2.0، عرض 0.12، 55 الثقيلة، fp 20، radius 4، ضرر المهارة 60، hitCount 1، dash 0).
- [ ] **Step 2: شغّل — فشل.**
- [ ] **Step 3: نفّذ المصنع.**
- [ ] **Step 4: شغّل — أخضر.**
- [ ] **Step 5: Commit** — `feat: cantor's blade in gear library`

### Task 3: بناء السرداب

**Files:**
- Modify: `Assets/_Game/Scripts/World/WorldBuilder.cs`
- Test: إضافة لـ`Assets/_Game/Tests/EditMode/ChapelWorldTests.cs`

**Interfaces (Produces):**
- `WorldBuilder.CryptFloorY => WorldHeightmap.MarshFloorY - 10f`
- `struct CryptBuildResult { Vector3 BossSpawn; Vector3 GracePosition; Vector3 SealPosition; GameObject Seal; Vector3 GateCenter; Vector3[] GuardPositions; }`
- `CryptBuildResult BuildCrypt(Transform parent, WorldTheme theme)` — السلم
  والقاعة والأجراس الأربعة والختم بمواضع Global Constraints؛ كتلة الختم
  `"CryptSeal"` تسد فم السلم عند (120, أرضية الكنيسة±، 94) ولها collider صلب؛
  `GuardPositions` و`GracePosition` و`BossSpawn` بالقيم المثبتة؛ فتحة جنوبية
  في جدار القاعة عند z≈121 بعرض ~4 للبوابة.

- [ ] **Step 1: اختبارات فاشلة**:
  - `Crypt_GeometryPinned`: BuildCrypt يعيد BossSpawn=(120, CryptFloorY+1.8, 140)، GracePosition=(120, CryptFloorY+1.1, 116)، SealPosition.z==94، GateCenter.z==121.5، حارسان بالمواضع المثبتة، وSeal غير null وفعال.
  - `Crypt_FourFallenBells`: أربعة أبناء تحت الأب اسمها يبدأ بـ"FallenBell".
- [ ] **Step 2: شغّل — فشل.**
- [ ] **Step 3: نفّذ** (نمط BuildChapel/BuildCave: ChapelBox/CreateBox؛ الدرج 10 صناديق متدرجة).
- [ ] **Step 4: شغّل — أخضر.**
- [ ] **Step 5: Commit** — `feat: bell crypt structure under the chapel`

### Task 4: EchoAvatar + المحاكي والحواجس

**Files:**
- Create: `Assets/_Game/Scripts/Enemies/EchoAvatar.cs`
- Modify: `Assets/_Game/Scripts/Combat/ProjectileAvatar.cs` (تجاهل الصدى الخامل)
- Modify: `Assets/_Game/Tests/EditMode/Sim/CombatSim.cs` (`PlayerVsEcho`)
- Test: `Assets/_Game/Tests/EditMode/EchoAvatarTests.cs` + إضافات `Sim/BalanceGuardrailTests.cs`

**Interfaces:**
- Consumes: EchoBrain (مهمة 1)، CantorsBlade (مهمة 2)، أنماط BossAvatar (Hurtbox/weaponHitbox/poise window ×1.5 لعشر ثوانٍ/ITargetable/LockOn).
- Produces:
  - `class EchoAvatar : MonoBehaviour, ITargetable { CharacterStats stats; Hitbox weaponHitbox; Transform player; Damageable playerDamageable; EchoBrain Brain; Damageable Damageable; bool DefeatedForever; bool FightActive; event Action Defeated; event Action WaveLanded; void BeginFight(); void ResetFight(); }`
    — حزم الضرر: Slash (28,20)، Thrust (45,35)، Wave (35→30,25) نصف قطرية ≤5
    عبر ApplyDamage (نمط Slam حرفياً، تطلق WaveLanded عند إصابة فعلية)؛
    Damaged → `Brain.NotifyHealthRatio(Current/Max)`؛ اندفاعة Thrust: أثناء
    Active لهجمة Thrust يتحرك نحو اللاعب بسرعة 18 م/ث (SimpleMove)؛ سرعة
    الاقتراب من stats.runSpeed (6).
  - `CombatSim.PlayerVsEcho(WeaponData weapon, ArmorData armor) -> DuelResult` —
    نفس سياسة Arena: مهلة التفادي من windup الهجمة الحالية × مقياس الطور −
    DodgeLead؛ ميزانية العقاب من استراحة الهجمة الحالية × المقياس؛ تطبيق
    NotifyHealthRatio بعد كل إصابة لاعب؛ Slash يضرب مرتين (نافذتان).
  - ProjectileAvatar.CollectCandidates يتخطى `EchoAvatar` عندما `!FightActive`.

- [ ] **Step 1: اختبارات فاشلة**:
  - `EchoAvatar_WiresBrainAndPaysSouls` (في EchoAvatarTests عبر بناء يدوي بنمط اختبارات BossAvatar القائمة أو bootstrap المهمة 5؟ — ابنه يدوياً هنا: GameObject معطل + حقول ثم تفعيل): BeginFight→Approach؛ قتل 1400 → Defeated وDead.
  - `Echo_PhaseTwo_FromRealDamage`: أنزل صحته ≤700 بضربة → PhaseTwo.
  - `Projectile_IgnoresDormantEcho` (Review Focus 1): سجّل EchoAvatar خاملاً في LockOn يدوياً → خارج CollectCandidates؛ بعد BeginFight يدخل.
  - حواجس في BalanceGuardrailTests:
    - `Guardrail6_EchoTTK_Longsword_60to300s`: `PlayerVsEcho(Longsword, Cloth)` PlayerWon و60-300ث.
    - أضف CantorsBlade إلى `AllWeapons()` (حاجزا الانتشار و3-25ث يشملانه تلقائياً).
    - في `Guardrail4`: `HitsToDie(28, Cloth) == 4`.
- [ ] **Step 2: شغّل — فشل.**
- [ ] **Step 3: نفّذ** الغلاف والمحاكي والتخطي. حارس يفشل على الأرقام ⇒ عدّل بأقل تدخل + حدّث المثبتات + سطر للتقرير (المهمة 6) مع حكم في السجل.
- [ ] **Step 4: شغّل — أخضر (مع تحديث مثبتات أي تعديل).**
- [ ] **Step 5: Commit** — `feat: echo avatar, sim duel and guardrails`

### Task 5: الربط الكامل — البناء والحلقة والقصة

**Files:**
- Modify: `Assets/_Game/Scripts/Core/GameBootstrap.cs` (حقل `echoStats` بfallback 1400/90/4000/سرعة 6 + `BuildCrypt` wiring: البوابة، الحارسان → AllEnemies=13، راحة site 4، فتح الختم على AshPlaced، ولادة قطعة النصل عند Defeated، ربط الرايات/الأرواح/العلم/الاهتزاز/أرقام الضرر/hit-stop كالحارس، `Echo` خاصية عامة)
- Modify: `Assets/_Game/Scripts/Core/GameLoop.cs` (فرع رسالة الختم بعد المذبح: ≤2.5 من SealPosition و!AshPlaced → toast "The seal holds fast."؛ `echo` حقل + Respawn يعيد معركته كالحارس)
- Modify: `Assets/_Game/Scripts/Story/StoryState.cs` (`EchoDefeated`)، `StoryLibrary.cs` (سيلا مرحلة سادسة بسطري المواصفة §5)
- Modify: `Assets/_Game/Tests/EditMode/QuestlineTests.cs` (مثبت مراحل سيلا 4→5... هو 4 حالياً → **5**)، `FinalReviewP6Tests.cs` (اقتصاد 11850/مستوى 27)، `Phase5LifecycleTests.cs` (الأعداء 11→13، المواقع 4→5) وكل عدّاد مثبت يلمسه التغيير
- Test: `Assets/_Game/Tests/EditMode/Phase7LifecycleTests.cs`

**Interfaces:**
- Consumes: كل ما سبق؛ FogGate القائمة (barrier/OnPlayerEntered/Seal/Reopen)؛ GearPickup.
- Produces: `GameBootstrap.Echo` (`EchoAvatar`)، `GameBootstrap.CryptSeal` (`GameObject`)، `GameLoop.echo` + `GameLoop.cryptSealPosition` (`Vector3?`).

- [ ] **Step 1: اختبارات فاشلة** — `Phase7LifecycleTests`:
  - `Crypt_SealedBeforeEnding_OpensAfter`: قبل AshPlaced: الختم فعال، والتفاعل عنده (BeginGame ثم نقل اللاعب لـSealPosition وHandleInteract) لا يفتح شيئاً؛ ارفع AshPlaced → الختم غير فعال.
  - `SealAndAltar_PriorityNoMixup` (Review Focus 4): عند المذبح بلا رماد → "صامت" لا رسالة الختم؛ وعند الختم (z=94+) قبل الخاتمة تصل رسالة الختم (تحقق عبر Toast مُنشأ يدوياً كاختبار الرماد في P6).
  - `Phase7_WorldBuilt`: 5 مواقع راحة، 13 عدواً، Echo خامل بصحة 1400.
  - `EchoVictory_PaysSouls_Flag_SpawnsBlade`: BeginFight ثم قتل → +4000، `EchoDefeated` مرفوع، راية (null-safe)، قطعة سلاح جديدة ضمن pickups الديناميكية والتقاطها يجهز "Cantor's Blade".
  - `DeathDuringEchoFight_FullReset` (Review Focus 3+5): أنزل صحته لـ600 (طور 2) ثم مت → Respawn: صحته 1400، Dormant، بوابته مفتوحة؛ وبعد الراحة في site 4 (RestAtGrace(4)) موقع الإحياء هو السرداب.
  - `Sila_SixthStage_AfterEchoDefeated`: علم EchoDefeated → مرحلتها النشطة السادسة وسطرها يحوي "truly finished".
  - تحديث مثبتات الاقتصاد: المجموع 11850 والمستوى 27 (8×100 + 5×عدّ المرتلين من البناء + 800 + 500 + 2000 + 3000 + 4000 عبر `echoStats.soulsReward`).
- [ ] **Step 2: شغّل — فشل.**
- [ ] **Step 3: نفّذ الربط وحدث المثبتات القديمة (أعداء/مواقع/مراحل سيلا).**
- [ ] **Step 4: شغّل — أخضر.**
- [ ] **Step 5: Commit** — `feat: bell crypt, echo fight and cantor's blade wired into the world`

### Task 6: التوثيق والأصول والتحقق النهائي

**Files:**
- Modify: `README.md` (المرحلة 7)، `docs/playtest-checklist.md` (قسم المرحلة 7: الختم، نزال الصدى وطوراه، النصل)، `docs/balance/2026-10-27-balance-report.md` (ملحق الصدى: TTK الأسلحة الستة ضده + تحديث الاقتصاد 11850/مستوى 27)
- Modify: `Assets/_Game/Scripts/Editor/SoulsGameEditorMenu.cs` (`EchoStats.asset` بالقيم + `Weapon_CantorsBlade.asset` من GearLibrary + إسنادهما في مشهد الساحة عبر حقل bootstrap `echoStats` وأصل النصل كـfallback للولادة؟ القطعة تولد من GearLibrary عند غياب أصل — أضف حقل `cantorsBladeData` بfallback على نمط عتاد المرحلة 4)
- Test: الحزمة كاملة + تفريغ `BalanceReport_Dump` بعد إضافة الصدى إليه

- [ ] **Step 1:** أضف الصدى والنصل لمُفرِغ التقرير وشغّله بالفلتر واقرأ الأرقام.
- [ ] **Step 2:** حدّث الوثائق الثلاث بالأرقام الحقيقية.
- [ ] **Step 3:** `./scripts/run-tests.sh` — الحزمة كاملة خضراء.
- [ ] **Step 4: Commit** — `docs: phase 7 checklist, readme, balance appendix; editor assets`
