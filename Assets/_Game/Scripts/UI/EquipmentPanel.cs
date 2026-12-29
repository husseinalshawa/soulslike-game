using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // العتاد المجهز أسفل اليسار: السلاح في المعيّن الكبير، والتعويذة والدرع حوله،
    // ومهارة السلاح بتكلفتها. يخفت ما لا يكفي له التركيز ويزرقّ السلاح المعزَّز.
    public class EquipmentPanel : MonoBehaviour
    {
        public PlayerAvatar player;
        public Image weaponIcon, weaponGlow, spellIcon, armorIcon, flaskIcon;
        public Text weaponName, skillName, spellName, flaskCount;

        private int charges = -1;
        private WeaponData weapon;
        private SpellData spell;
        private ArmorData armor;

        private void Update()
        {
            if (player == null || player.Weapons == null) return;
            var w = player.Weapons.Current; var s = player.Spells.Current; var a = player.Armors.Current;
            if (w != weapon)
            {
                weapon = w;
                weaponIcon.sprite = UiArt.Icon(w != null ? w.weaponName : null);
                weaponIcon.enabled = weaponIcon.sprite != null;
                weaponName.text = w != null ? w.weaponName : "";
                skillName.text = w != null && !string.IsNullOrEmpty(w.skill.skillName) ? $"{w.skill.skillName}  {w.skill.fpCost:0}" : "";
            }
            if (s != spell)
            {
                spell = s;
                spellIcon.sprite = s != null && s.isBuff ? UiArt.Edge : UiArt.Bolt;
                spellIcon.enabled = s != null;
                spellName.text = s != null ? s.spellName : "";
            }
            if (a != armor)
            {
                armor = a;
                armorIcon.enabled = a != null;
                if (a != null) armorIcon.color = Color.Lerp(a.tint, UiArt.Bone, 0.45f);
            }
            var flask = player.Brain.Flask;
            if (flask.Charges != charges)
            {
                charges = flask.Charges;
                flaskCount.text = charges.ToString();
                flaskCount.color = charges > 0 ? UiArt.Bone : UiArt.Dim;
                flaskIcon.color = charges > 0 ? new Color(1f, 0.42f, 0.3f) : new Color(0.4f, 0.38f, 0.38f, 0.6f);
            }
            float fp = player.Focus != null ? player.Focus.Current : 0f;
            skillName.color = weapon != null && fp < weapon.skill.fpCost ? UiArt.Dim * new Color(0.6f, 0.6f, 0.65f, 1f) : UiArt.Dim;
            spellIcon.color = spell != null && fp < spell.fpCost ? new Color(0.4f, 0.45f, 0.55f, 0.6f) : new Color(0.72f, 0.86f, 1f);
            var g = weaponGlow.color;
            g.a = Mathf.MoveTowards(g.a, player.Buff.IsActive ? 0.55f + 0.15f * Mathf.Sin(Time.time * 5f) : 0f, Time.deltaTime * 3f);
            weaponGlow.color = g;
        }
    }
}
