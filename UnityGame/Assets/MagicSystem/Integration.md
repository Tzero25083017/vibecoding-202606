# Fire staff module — 2026-12-04

Official project: `D:\game\My project 2`. No E-drive project files were edited.

## Scope

Fire N/R/SR/SSR only. Six element identifiers are reserved; the other five elements do not yet have assets. Art is a provisional, deterministically authored pixel set, pending user approval. The seventh reference informed the composition; no original character sprite, map or UI was replaced. The current active character has a sword baked into its sprite. A separate staff cannot erase that sword; a future character-art decision is needed for a completely weapon-free base sprite.

## Files and scene bindings

`Scripts/MagicVisualProfile.cs`: element/rarity IDs, value-based visual settings, equipment adapter data.
`Scripts/MagicEquipmentBridge.cs`: subscribes to the existing equipment event, swaps only the staff and charge profile, creates StaffAnchor/MagicSpawnPoint. Creates one sorting group only if absent, to keep charge behind the character without putting it behind the map.
`Scripts/PixelMagicEffect.cs`: bounded, animated pixel canvas for charge/flight/impact; finite palette, Point filtering, no gradient or glow shader. Frees its texture and sprite on destruction.
`Scripts/PixelCameraImpulse.cs`: small SR/SSR world-camera impulse, restored when disabled/cancelled. Overlay UI is unaffected.
`Scripts/FireStaffCatalog.cs`: equipment factory for integration; no reward, roll, cost or probability code.
`Editor/FireMagicSetup.cs`: idempotent asset import/build command at Tools/Magic/Build Fire Assets. Existing profile tuning is retained.
`Editor/FireMagicVerification.cs`: explicit editor verification entry point, never runs in a build or ordinary Play Mode. Temporarily grants test equipment and restores the original inventory PlayerPrefs string on normal completion or caught failure. Do not interrupt a verification run externally.

`Data/Fire_N.asset` through `Fire_SSR.asset`: four profiles; `Prefabs/PixelMagicEffect.prefab`: shared effect shell; `Sprites/Staffs`: four 32x48 staff sprites with the same grip; `Sprites/Fire`: four 32x32 cores, four eight-frame impact atlases (256x128), one 8x8 spark.

SampleScene retains its existing objects and references. Three existing PlayerAttack objects receive one MagicEquipmentBridge each, the existing GachaSystem reference and four profile references. Each caster defaults to Fire_N. No UI, button, Boss or Gacha flow is added/replaced.

## Inspector

Bridge Staff Offset defaults to (0.65, -0.4, 0) in character-local units. Adjust this on the character to align its existing hand, without changing the sprite. The runtime StaffAnchor remains the shared grip. Per-profile Crystal Offset defaults to (0.25, 1, 0), relative to that grip; MagicSpawnPoint uses it for charge and projectile spawn. Charge renders behind the unchanged character to protect the face.

All four tiers use logicalPixelsPerUnit=24, 12 animation frames/second and impactLifetime=0.25 seconds. Source imports use PPU100, Point, no mipmaps and uncompressed textures. Staff and canvas scales map source pixels to the common world grid.

| Parameter | N | R | SR | SSR |
|---|---:|---:|---:|---:|
| Canvas size | 48 | 64 | 80 | 96 |
| Pixel particles | 8 | 16 | 32 | 64 |
| Energy rings | 0 | 1 | 2 | 3 |
| Trail layers | 1 | 1 | 2 | 3 |
| Shockwave layers | 0 | 1 | 2 | 3 |

Optional Flight Sound / Impact Sound on profiles override only those clips. Null preserves the existing Staff_Flight / Staff_Explosion clips and the current SE master volume, mute, independent source volumes and pause handling. Damage, projectile speed and equipment stats are not determined by visual profiles.

## Equipment API for other teams

```csharp
var item = WordRpg.Magic.FireStaffCatalog.Create(
    WordRpg.Magic.MagicRarity.SR, atk, def, maxHp);
int index = gachaSystem.AddEquipment(item);
if (index >= 0) gachaSystem.Equip(index);
```

The caller owns reward eligibility, rarity probability, price and stat balance. Nothing in this module adds items to the production pool or inventory automatically. `TryGetEquipment(index, out item)` returns a copy. The existing Inventory/Equipped/FinalATK/EquipmentChanged interfaces remain unchanged.

Stable identifiers are `staff.fire.n/r/sr/ssr`, `Staff/Fire/N/R/SR/SSR` (one rarity suffix) and `Magic/Fire/N/R/SR/SSR` (one suffix). The equipment's existing rarity field selects the profile; the `Magic/<Element>/<Rarity>` effect ID selects its element. Legacy effect IDs fall back to Fire while preserving their original IDs and stats. Unsupported elements return false from ApplyEquipment rather than creating fake assets.

Alternative external adapter: `bridge.ApplyEquipment(MagicEquipmentData)`. This changes visual selection only; actual damage continues through the existing GachaSystem/WordJudge path. `PlayerAttack.ConfigureMagic(profile)` selects the next cast profile. `CastAt(target, onHit, onCanceled)` retains the existing contract, with onHit called only at actual contact. Call CancelCombat when ending a battle, as the current controllers already do.

## Shared script changes

PlayerAttack: optional profile/spawn fields, profile snapshot per cast, pixel charge/flight/impact factory branches; existing fallback effects, homing speed, contact callback, audio ownership and cancellation retained.
WordJudge: captures FinalATK at cast time and passes it to the existing contact damage routine, preventing mid-flight equipment changes from changing an already launched attack. Input, Boss, map and learning rules are untouched.
GachaSystem: adds IsInitialized, defensive-copy TryGetEquipment and AddEquipment. Existing save format/key, catalog, odds, cost and normal roll code are unchanged.

## Save compatibility

No save fields or version/key change. Uses existing equipment id/rarity/appearanceId/attackEffectId fields. No automatic inventory migration, deletion, reward or duplicate manager. Existing unknown IDs remain readable. Other teams can merge the small public-method additions independently.

## Manual art acceptance

Equip a Fire item supplied by your team's normal equipment grant path (the production pool is intentionally unchanged), enter SampleScene, type and delete a prefix, finish a word, watch the moving target and contact, then pause/resume, retry and return to menu. Repeat for each rarity and existing selectable character. Check hand placement, face visibility, sound loudness, rapid consecutive casts and all supported screen resolutions. The supplied PNGs are Camera.Render captures from the actual D-drive SampleScene in Unity Play Mode, not separate mock-up scenes. Human listening, interactive keyboard/clipboard testing and all device/aspect-ratio combinations still need manual acceptance.
