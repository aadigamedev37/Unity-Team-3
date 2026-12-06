StealMan AAA Mobile HUD Sprite Pack
===================================

1. Unzip this folder into your Unity project at:
   Assets/UI/StealMan_HUD/

2. In Unity Inspector, select all PNG files in Assets/UI/StealMan_HUD/ and set:
   - Texture Type: Sprite (2D and UI)
   - Alpha Is Transparency: Checked
   - Compression: High Quality (ASTC on Android/iOS)
   - Click Apply.

3. For hud_health_fill.png and hud_focus_fill.png:
   - Set UI Image Type = Filled, Fill Method = Horizontal (Left).

4. For hud_directive_panel.png and hud_ammo_panel.png:
   - Optionally open Sprite Editor and set 9-slice borders (L:28 R:28 T:28 B:28) for crisp scaling.

5. For hud_hitmarker.png:
   - Tint white for body hits, crimson (#EF4444) for headshots/kills.

6. For hud_damage_arc.png:
   - Place centered on Canvas and rotate RectTransform.localEulerAngles.z toward the attacker's world angle.
