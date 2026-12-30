# Phase 9-1 Ash Forest Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans (inline).

**Goal:** غابة الرماد وفارسها وترقية الأسلحة، محفوظة ومتاحة في نسخة المتصفح.
**Architecture:** عقول خالصة (KnightBrain, WeaponUpgrades, AshForest layout) + أغلفة رقيقة؛ الربط في `GameBootstrap.Forest.cs` (partial).
**Tech Stack:** Unity 6 C#، NUnit على الشيم، .NET WASM + three.js.
**Spec:** docs/superpowers/specs/2026-12-30-phase9a-ash-forest-design.md

## Global Constraints
- الأرقام كلها من جداول المواصفة. HUD اللعب لا يتغير. Commits: `Story: EPIC-P9`.
- API جديدة تحتاج شيمين: LocalTests/UnityShim وWebPlayer/Engine.

## Review Focus
1. حفظ v1 قديم يُتابع ثم يُكتب v2 دون فقد. 2. راحة/سفر/موت وسط المعركة تعيد الحصان والبوابة.
3. قتل الفارس بضربة واحدة وهو راكب. 4. سهم يُطلق ثم يموت اللاعب أو الرامي. 5. ترقية ثم تبديل السلاح أثناء هجوم.

### Task 1: WeaponUpgrades + ضرر + حفظ v2
- Create `Progression/WeaponUpgrades.cs`: `MaxLevel=3`, `Stones`, `LevelOf(string)`, `StoneCost(int next)`, `SoulCost(int next)`, `Multiplier(string)`, `bool TryUpgrade(string, SoulsWallet)`, `AddStones(int)`, `Restore(int, IEnumerable<(string,int)>)`.
- Modify PlayerAvatar (`Upgrades`, أضرار)، SaveData/SaveSystem/RestoreJourney، LevelUpMenu + HudBuilder.
- Tests `UpgradeTests.cs`: الكلفة، السقف، الرفض بلا أحجار/أرواح، القوة لا تُضاعف، دورة الحفظ، v1 يُقرأ، v3 مرفوض، قيم تالفة تُقصّ.

### Task 2: AshForest + BellTower + التضاريس
- Create `World/AshForest.cs`, `World/BellTower.cs`; modify WorldHeightmap, WorldScatter, WorldBuilder.
- Tests `AshForestTests.cs`: حتمية، الطريق والفروع خالية من الأشجار بعرض 2م، الساحة مستوية، السياج مغلق إلا البوابة، النثر القديم خارج المنطقتين مطابق.

### Task 3: الرامي
- EnemyAvatar.ranged + `Combat/ArrowAvatar.cs` + `Combat/Sight.cs`. Tests: يرمي عند النافذة، السهم يصيب مرة، لا يصيب المحصّن، لا رصد عبر عائق.

### Task 4: KnightBrain + KnightAvatar + المحاكي
- Tests `KnightBrainTests.cs`, `KnightAvatarTests.cs`, حاجزان 10 و11.

### Task 5: الربط
- `GameBootstrap.Forest.cs`، GameLoop (knight, forestGate, towerDoor, InBossFight, Reset)، StoryFlag.KnightDefeated، الضباب. Tests `Phase9LifecycleTests.cs`.

### Task 6: المتصفح + المحرر + التوثيق + التحقق + المراجعة + الدمج + التحديث
