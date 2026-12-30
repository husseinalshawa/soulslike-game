# المرحلة 8 — خطة التنفيذ

**المواصفة:** `docs/superpowers/specs/2026-12-30-phase8-long-journey-design.md`
**التنفيذ:** مباشر، TDD لكل مهمة، ثم مراجعة واحدة جديدة للفرع كله.
**القيود:** لا اعتماد على JsonUtility (غير موجود في الشيمين)؛ أرقام ثابتة الثقافة؛
كل نص ظاهر في اللعبة إنجليزي وفي القوائم المحيطة عربي؛ `StoryState` لا يُنزل علماً.

| # | المهمة | الملفات | يُثبتها |
|---|---|---|---|
| 1 | القوارير: `FlaskPool(max)` ‏`TryUse/Refill/Grow`، حالة `Drink` في `PlayerBrain` (`RequestDrink`, `FlaskDrunk`, `FlaskRejected`)، الحركة والهيئة والإدخال | Combat/FlaskPool, Player/*, Feel/* | `FlaskTests` |
| 2 | الشظيتان والعداد والامتلاء | World/FlaskShard, UI/FlaskCounter, HudBuilder, GameLoop, Bootstrap | `FlaskTests` |
| 3 | السفر: `GraceSystem.IsDiscovered/LastRest/NameOf`، `GameLoop.TravelTo/ProcessTravel`، قائمة السفر | Progression/GraceSystem, UI/LevelUpMenu, GameLoop | `TravelTests` |
| 4 | الحفظ: `SaveData` (`Write/TryRead`)، `SaveSystem` (`Capture/Restore/Flush`)، `ISaveStore`, `FileSaveStore`، شاشة العنوان | Core/Save*, Bootstrap, Boss/Echo `RestoreDefeated`, FogGate `Disarm` | `SaveTests` |
| 5 | المتصفح: تصدير الحفظ، `save.js` (جهاز + حساب)، القائمة، زر العلاج، الأصوات | WebPlayer/* | سيناريوهات متصفح، قاعدة مقلّدة |
| 6 | الموازنة والأرقام والتقرير | Sim/*, Bootstrap, Editor menu | `BalanceGuardrailTests` |
| 7 | توثيق، مراجعة مستقلة، انحدار كامل، دمج ورفع وتحديث الصفحة | docs, README | الكل |

**ما يُخشى منه (لكلٍّ اختبار):** حفظ تالف؛ إغلاق أثناء الموت؛ متابعة بعد هزيمة
الصدى قبل التقاط النصل؛ جواب سحابي متأخر يحمل حفظاً أقدم أو لعبة أخرى؛ السفر
راكباً.
