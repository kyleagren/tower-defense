# Items & Progression

**Equipment: 11 slots.** Weapon, 5 Armor (`Helmet`/`Chest`/`Legplates`/`Boots`/`Gloves`), and 5 Accessory (`Belt`, `Amulet`, `LeftRing`/`RightRing`, `Relic`). Accessories are where Ritual-affecting mods live. `Ring` is one class, not two — a dropped ring doesn't know which hand it's for, so the two slots hold the same type.

`Item` is abstract with a real subclass per slot rather than a flat class with an `EquipmentSlot` field. Unlike `SpellCastContext`'s composition case, equipment slots aren't independently-combinable traits: an item is permanently and exclusively one slot, and the set is closed and stable, so this is a genuine is-a hierarchy. `Weapon` is itself abstract with one type per Sentinel beneath it: `Gun` (Soldier), `SwordAndShield` (Tank) and `Staff` (Elementalist), picked by `LootGenerator.CreateWeapon`. `DefaultItemIcons` is keyed by `System.Type` rather than `EquipmentSlot` because those share a slot value but need different thumbnails.

**One body per player, for the whole match.** A player's body is their Sentinel in every phase — the one the owner's `PlayerProfile.SelectedCharacter` names. It appears at the seat's `PlayerSpawnPoint` (every level and the hub has one per seat), and `SentinelSpawner` replaces it only when the player picks a different Sentinel at the hub, standing the new one where the old one stood. Going into Build the Sentinel revives if dead and refills Health and Shield, so the HUD shows what the next wave starts with, and any ability still running ends ([architecture.md](architecture.md), Ability); as Combat starts, every ability's cooldown resets, so each wave opens with every ability ready.

- **What outlives a body lives on `PlayerLevelState`** (`LevelContext.StateOf(PlayerId)`), made with the level and freed with it: the Tank's heat, Harvest's gauge, and the death count that escalates respawn time and cost. The hub has one too, so a hub character swap keeps heat.
- **Stats work without a body.** A Sentinel's base values live on a `SentinelDefinition` resource (`assets/sentinels/`, looked up by `CharacterId` through `SentinelCatalog`) — base health, and on `TankDefinition` what heat does to stats. `SentinelStats` combines definition, gear and level state, and the Sentinel reads its own stats through it too. That's what lets the character sheet show a Sentinel that isn't in the level, and the heat gauge stay up (it reads the level state directly).
- `LevelContext.Sentinels` and `ActiveCharacters` are keyed by `PlayerId`. `Sentinel.Local` and `LevelContext.LocalActiveCharacter` are view-side conveniences for this machine's camera and HUD; gameplay code takes a `PlayerId` instead.

**Every player has a `PlayerProfile`** (`PlayerProfiles.Get(PlayerId)`), holding their persistent data — loadouts, tokens, Sentinel pick — and the stat sheets derived from it. The local player's is backed by the save file; another player's is the copy of their save they bring to the match, Dungeon Defenders-style, so the host never needs a second data format. **Gameplay resolves gear through the owning player's profile, never through `SaveManager`**: a Sentinel's stats, a Ritual's equipment bonuses, ability cooldowns and token deployment all go through the owner's `PlayerId`. UI for your own inventory reads the local save directly, since that genuinely is the local player's data. The Sentinel pick (`SelectedCharacter`) writes through to `PlayerSaveData.LastPlayedCharacter`, so it persists across sessions and defaults to whoever you played last.

**Every write to a player's data goes through their profile, and so do the rules for it.** Pickup auto-equip, first-empty-slot placement, the rune-tome cascade, gold spending, tokens and favorite naming are `PlayerProfile` methods, not UI code; UI reads save data freely but never writes it. `CommitChange` is the single save-and-notify path — it persists and fires `InventoryChanged`, which drops every stat sheet and Ritual cache. Gold changes and the crafting slot save immediately, since those are worth protecting from a crash the moment they happen; routine shuffling is debounced. In co-op this is the one place that has to become host-validated.

## Mods

**A shared definition plus a small per-item roll.** `Affix` is the hand-authored definition — name, description template, `AffixType` (Prefix/Suffix/Unique), the `StatId` it affects, allowed slots, character restriction, and a 5-tier value table. **Tier 1 is weakest, 5 strongest — deliberately the reverse of PoE's convention**, so adding a stronger tier later is just a new highest number instead of renumbering everything. These live hardcoded in `AffixTable` keyed by `StatId`, since there are only a few dozen and nothing but hand-edits touches them. `RolledAffix` is the small `Resource` an item actually carries: just the `StatId`, rolled tier and rolled value, looking everything else up through `Affix`. 42 affixes are authored across the Ritual, Sentinel, ability and Weapon pools — 16 of them the per-slot ability mods, built in a loop rather than written out.

`AffixType.Unique` and `Rarity.Unique` are orthogonal — the first describes whether one mod is fixed and non-craftable, the second describes the item as a whole. `Affix.AllowedSlots` restricts where a mod can roll or be crafted, kept on the affix because the crafting table needs to answer "which mods are valid for this item" live. `Affix.RestrictedCharacter` is the character half of the same question, for character-signature weapon mods — Soldier's Attunement ([characters.md](characters.md), Soldier's Overcharge) is the first. Note this is _not_ what produces a "Tank Only" line on a dropped weapon; that's `Item.EquippableCharacter`, a whole-item scope, and both are needed.

**Loot generation.** `LootGenerator` rolls 3–6 affixes (at least 1 prefix, at least 1 suffix, neither exceeding 3) from a flat weighted pool of every eligible (affix, tier) pair at once — mirroring how PoE actually rolls, one weighted draw across every tier of every mod together rather than picking a mod then its tier. Once an affix is drawn, all its tiers leave the pool, along with anything in the same `AffixGroup`: an item gets at most one element-specific Ritual damage mod, while generic Ritual damage sits outside that group and can appear alongside it. Crafting's "add a mod" follows the same exclusion. `Rarity` gates which tiers are reachable (`Common` = T1 only through `Legendary` = all five), each step keeping weaker tiers available; `AffixTierRange.Weight` controls likelihood within that. `Rarity.Unique` is never generated — uniques are meant to be hand-authored with their own signature mod.

Damage resolves as `Base * (1 + IncreasedPercent) * MoreMultiplier`, PoE-shaped, so equipment mods have a clean bucket to plug into.

**Extra damage as an element (built)** adds a share of a hit's base damage as another element before the crit multiplier, so a crit multiplies the added portion too. The Tank's heat is the first source and more are expected, so it's a hook in shared damage building (`Sentinel.AddExtraElementalDamage`, called from `RollAttackDamage`), not Tank code.

**Design rule:** avoid flat "+X% damage" as the _only_ kind of mod. Items should let players break the rules — a unique that collapses a spell's projectiles into one with damage summed — not just tweak numbers.

**Unique idea (not built): Rituals hit much harder while your Sentinel has no weapon equipped** — a build for players who'd rather lean into the tower-defense side than the action side. It only works as a trade-off if going weaponless genuinely costs something, which is why new profiles start with a plain weapon per Sentinel ([hub_and_tools.md](hub_and_tools.md)) rather than bare-handed: the weaponless state stays a deliberate choice, not where a new player begins.

## How mods reach gameplay

`StatId` is the shared vocabulary mods and consumers both speak. `PlayerProfile.GetSheet(CharacterId)` resolves and caches, per player and character, the summed bonus per `StatId` from equipped items, invalidated on equip/unequip. **The sheet holds bonuses only** — base values stay on whatever field already owned them, and each consumer combines its own base with the sheet's bonus, deciding for itself whether that stat is additive or multiplicative.

Ritual-side stats take an ownership-aware path, since they layer alongside per-instance Rune contributions rather than replacing a field read. `Ritual.OwnerId` is a `PlayerId` — deliberately not a `CharacterId`, so two co-op players who pick the same Sentinel still resolve independently. It's set to whoever placed the Ritual, and resolves against that player's currently selected Sentinel's sheet. Placement previews and costs resolve against the same sheet, so cost-reduction gear lowers what's actually paid. `SpellInstance.Resolve(CharacterSheet ownerSheet = null)` takes the sheet as data rather than reaching for it, keeping `SpellInstance` as ignorant of players and equipment as it already is of what's inside a `Rune`.

`SpellCastContext.ApplyEquipmentBonuses(sheet)` folds simple stats into the same `ScaledStat.Increased` fields Runes use.

- **Per-element Ritual damage goes into a separate `ElementalIncrease` struct with a private setter specifically so a Rune can never reach that lever** — the same reasoning PoE uses to keep item affixes and support-gem multipliers from cannibalizing each other.
- **Cooldown recovery rate _divides into_ cooldown time** exactly as cast speed divides into cast time, matching PoE's real mechanic where recovery-rate stats can't push a value to zero; mana and capacity reduction stay linear and floored at 1.
- **Ritual Area of Effect and Duration only scale a capability the spell (or a rune) already gave it** — Area feeds `AreaCastData` (Fireball, Ice Storm), Duration Ice Storm's storm and chilled ground and Ice Wall's cap — so on a spell without one they do nothing, by design.
- **Rituals re-resolve live** — `EventBus.InventoryChanged` invalidates every listening Ritual's cached context, so re-gearing mid-Build retroactively updates towers already placed.

**Current Sentinel stat surface, all live end to end:** Health, attack damage, attack speed, move speed, Armor/Shield, Crit Chance/Damage, Health Regen (flat and percent), and the ability stats below. `AttackDamage` and `AttackSpeed` live on `Sentinel` itself, not per-subclass.

## Ability mods

Four kinds, mirroring what Rituals get: **Cooldown Recovery, Area of Effect, Duration and Damage.** Each comes as a **generic** mod (every ability, up to 20% — 32% for damage) and a **per-slot** mod (one slot's abilities, up to 30% — 45% for damage), and the two add together. All armor-only. Damage and Area are prefixes, Cooldown and Duration suffixes. The generic Cooldown one is the pre-existing `SentinelCooldownRecoveryRate`.

- **Per slot, not per ability**, so one item works for every Sentinel: the 16 per-slot stats are `Ability1Area` … `Ability4Damage`, looked up through `AbilityStats` rather than by enum arithmetic. Their text carries an `{ability}` token filled in with the selected Sentinel's ability in that slot (`Affix.ResolveTemplate`), so the same item reads "+15% Singularity Duration" on a Soldier and names Tank's slot on a Tank. A mod for one Sentinel, like Attunement, always names that Sentinel's. Names and descriptions exist only on a Sentinel's ability nodes, so `SentinelCatalog` reads them from its scene the first time they're needed, whether or not one is in the level. The Character Sheet uses the same resolved text. A paired slot's two abilities both get its mods.
- **Per-slot mods are weighted at 500 per tier** instead of 1000, so each kind summed across its four slots turns up about twice as often as one ordinary armor mod rather than flooding the pool.
- **What each ability does with them is its own call**, and not every stat helps every ability — deliberately, so a Sentinel indifferent to one stat has room for another. Soldier:

  | Ability          | Area of Effect         | Duration       | Damage                                                                                                                                                                |
  | ---------------- | ---------------------- | -------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
  | Singularity      | field radius           | field lifetime | —                                                                                                                                                                     |
  | Visor            | —                      | duration       | the weak-point bonus (1.3× → 1 + 0.3 × (1 + bonus)) — scaling only the bonus part, since scaling the whole multiplier would compound far too hard with headshot crits |
  | Health Link      | spike range            | link duration  | spike damage                                                                                                                                                          |
  | Overcharge, tap  | radius                 | —              | —                                                                                                                                                                     |
  | Overcharge, hold | +1 pierce per full 33% | expiry         | shot damage                                                                                                                                                           |

  Cooldown Recovery applies to every ability. Area multiplies a radius directly, matching how the Expand rune treats area. An ability with no area of its own gets something else from it (Health Link's reach, Overdrive's pierce) rather than nothing.

- **Per-ability effectiveness levers.** Every `Ability` exports `CooldownRecoveryEffectiveness`, `AreaEffectiveness`, `DurationEffectiveness` and `DamageEffectiveness` (default 1), scaling the combined bonus before it's applied — the way to rein in one ability's scaling without touching the mods. The Visor's damage one defaults to 0.5. Values are read when an ability activates, so re-gearing mid-cast doesn't reshape a cast already running; the Visor's multiplier is the exception, read per shot.

## Armor and Shield

**Base values are item-inherent, not rolled affixes.** Each `Armor` piece gets a `BaseType` (`Hybrid`/`Armor`/`Shield`, rolled at generation) and a `RolledBaseStat[]` referencing the shared `ArmorBaseTypeTable` — deliberately not subclassed, since `BaseType` is rolled per instance like an affix rather than fixed per concrete type the way `Gun`/`SwordAndShield` are. Total scales with `Rarity`: Helmet/Gloves/Boots use 100–500 across Common→Legendary, and Chest/Legplates double that via `Armor.SlotWeight`. Hybrid splits 50/50; a pure type puts it all in one stat.

**Shield is worth a quarter as much per point as Armor** (`GameRules.ShieldValuePerArmorPoint`), baked into the stored base value at generation rather than applied at runtime — so a pure-Shield item nets a quarter of what a pure-Armor item does from the same budget, and Hybrid's Shield share drops to an eighth while Armor stays at half. Items rolled before a change to that ratio keep their old values. **Unique-rarity values are still open**, likely hand-set per unique.

**Resolution is local-per-item, a deliberate divergence from every other stat.** `Armor.ResolvedValue(stat)` is that item's own base × that item's own rolled percentage affixes, with no character-level layer. The sheet sums each piece's resolved value into `CharacterSheet.GetLocalTotal(stat)`, a pool kept separate from the `GetBonus(stat)` percentage pool. A global multiplier does exist on top — `SentinelTotalArmor`/`SentinelTotalShield`, jewelry-only affixes applying via the ordinary bonus pool: `Total = GetLocalTotal * (1 + GetBonus(totalStat))`.

**Armor is a percentage reduction; Shield is an absorb-then-regen pool. Armor leans melee, Shield leans projectile.** Every hit goes through both, Armor first — so Armor also slows how fast a hit drains Shield — and whatever Shield doesn't absorb goes to Health.

- **Armor** reduces damage by an S-curve (`Armor^p / (Armor^p + K^p)`) rather than a plain `x/(x+K)`, which grew too fast at low investment; it's tuned so trivial gear barely registers and near-max gear approaches ~90% against melee. Projectiles get half that percentage (`GameRules.ArmorProjectileEffectiveness`) — enough that Armor isn't useless against them, while leaving Shield as the main answer to the projectile damage expected to be most characters' scariest.
- **Shield** absorbs every kind of hit, but each point stops two points of projectile damage (`GameRules.ShieldProjectileEffectiveness`) and one of melee. It passively regens once `GameRules.ShieldRegenDelay` (3.5s) has passed since the last hit of any kind — real time, counted whether or not the shield is full.
- The Character Sheet shows only the melee reduction. Both reset to full on `HealToFull()`. **A gear change clamps current Health and Shield down to the new maximum but never tops them up** — equipping shouldn't double as a heal, and regen closes a raised gap — and the HUD shows the new maximum immediately.

**Overshield** is Shield granted past the maximum (today only by Harvest, [characters.md](characters.md)). It lives in the same pool, so a hit drains it first, and tops out at 2× the maximum (`GameRules.OvershieldCeilingMultiplier`). **Any gear change wipes it** — Shield clamps back to the maximum like it always has, which is both the risk of re-gearing mid-fight and what stops unequipping a Shield piece from leaving leftover Shield that reads as overshield. Regen stops at the maximum and never reaches it, and it doesn't decay; `HealToFull()` (Build phase, respawn) drops it. The shield bar fills purple from the top down, as a fraction of the maximum, so at the ceiling the whole bar is purple.

## Inventory, drops and stations

**Inventory** is a fixed 40 slots with player-chosen positions, plus all 11 equipment slots in a PoE-style human-silhouette layout. The panel occupies 40% of screen width, works during Build phase without losing mouse control, and stacks correctly with the Build Menu via `UiPanelStack`.

**Every slot has a one-press use action** (`inventory_use` — right-click, or Square): a Rune Tome is learned, anything else in the grid is equipped straight into its slot, and an equipment slot is unequipped into the grid.

**On a controller**, the inventory opens focused on the top-left grid square and the character stops moving while it's open. Cross picks up and places, Triangle quick-moves (below), and the carried item's icon rides on the focused slot. While carrying, Circle stops meaning "close": a tap puts the item back where it came from (or the first open slot, if that one's since filled), and holding it for 0.5s drops it on the ground — claimed in `_ShortcutInput`, which runs after every `_Input` and before any panel's own close. With a crafting or vendor panel open alongside, L1 and R1 jump focus straight between the two panels. **Not built:** a progress ring for the hold-to-drop.

Two interaction styles work on every slot through a small `SlotHandle` abstraction (`GetItem`/`PlaceItem`/`CanAccept`): click-to-pick-then-click-to-place, and a press-drag-release gesture layered on top without altering it. **A plain click that never drifts past a small pixel threshold falls straight through to the click path, which is what keeps this gamepad-safe** — a controller confirm press never emits the mouse motion the drag path watches for. Placing something displaces whatever was there to the earliest open slot rather than losing it; dropping outside the panel, or into a full inventory, sends the item into the world. Rings are placed explicitly, no auto-assignment.

`ItemDragController` is an autoload holding the shared held-item state and cursor icon, so panels other than Inventory can participate in the same gesture. It also supports **sell targets** (a whole panel rect where releasing counts as selling) and **quick-move targets** (`quick_move`, Ctrl+click, or Triangle on a controller, offers the item to each registered target in turn, with an inventory fallback always tried last). Both `quick_equip` and `quick_move` are named Input Map actions rather than hardcoded modifier checks, so they're genuinely remappable — including to a controller button.

**World drops.** `ItemDropManager` rolls loot the way PoE does: `Enemy.LootRolls` is a count of _independent_ `Enemy.DropChance` rolls per kill, so a kill drops anywhere from 0 to `LootRolls` items. Both are plain per-instance exports, so a bigger enemy just needs a higher number in the Inspector. Slot and rarity are randomized per drop, and a dropped `Weapon` gets a random playable Sentinel (`SentinelCatalog.Playable`) as its `EquippableCharacter` — the current one half the time. Each drop spawns a `WorldItem` — a small rarity-colored sphere, jittered so multiple drops don't stack exactly.

**Pickup is nameplate-driven, not raycast-at-a-sphere.** `ItemNameplateController` projects nearby `WorldItem`s into screen space each frame and shows a small rarity-colored nameplate above each; `ItemInteractor.FindTargetAhead()` hit-tests the crosshair against those rects instead of firing a physics ray. Aiming a thin crosshair at a small sphere was genuinely annoying. **Nameplates deliberately never push each other apart** — an earlier distance-sorted version made labels visibly reshuffle as the player approached a cluster, which was worse than the overlap.

Whichever item the crosshair rests on expands into the same rich tooltip Inventory hover uses, **pinned to a fixed screen corner rather than anchored to the item** — anchoring meant the tooltip moved while the player was still trying to hold the crosshair steady to read it. It shifts left only far enough to clear an open panel.

**Crafting table** (hub, Room A) modifies an item's mods after the fact. `CraftingActions` provides the actions plus matching gates:

- **Add / Remove Prefix or Suffix.** Adding draws from `AffixTable` capped by the item's rarity and excludes stats already present; **removal picks uniformly among occupied affixes — the player doesn't choose which one goes**.
- **Reroll Prefix/Suffix 1–3** swaps the mod on that bar for a different random one of the same type, in place. The outgoing mod doesn't block its own replacements, so a same-group sibling can come in; the exact same stat can't.
- **Reroll All** rerolls every mod's value within its own tier range, without touching which mods are present.
- **Upgrade Random Tier** moves a random mod up one tier, rolling a fresh value in the new range. Mods already at the item's rarity cap are excluded, so enough presses always converge on every mod at its best reachable tier.

The per-bar rerolls and tier upgrade make crafting close to deterministic — deliberate for now, as a debugging aid. Each action costs a flat `GameRules.CraftingActionGoldCost` (currently 1), set mostly to give Gold somewhere to go rather than as a tuned price. The panel shows Prefix/Suffix groups of 3 bars each, with empty slots still reading as reserved slots, plus a data-driven action list with live affordability gating. `PlayerSaveData.CraftingSlotItem` persists separately from `Inventory`, since an item on the table isn't in your bag, and saves immediately on every change.

**Vendor** (hub, Room A, mirroring the crafting table) buys, sells and buys back. Stock is 5 items generated fresh via `LootGenerator.GenerateRandomDrop()` each time the hub loads — or rerolled whole, refilling bought slots, for 1 gold (`GameRules.VendorRerollGoldCost`, top-right button) — plus a Buyback list that fills as items are sold. Neither persists — the hub scene fully reloads on every arrival, so this falls out for free. `Item.SaleValue` (mod count; a flat 100 for generic currency) is the one price used in every direction, no markup. Selling is triggered by dragging an item anywhere onto the panel or quick-moving it.

**Stash** (hub, Room A) holds items beyond Inventory: named tabs of 100 slots each (`StashTab`), opening on the left beside Inventory like the vendor and crafting table. Every profile starts with one free tab; each extra costs a flat 10 gold (`GameRules.StashTabGoldCost`). Tabs sit in a sideways-scrolling strip with the buy button at its end, and the current tab's name is edited in place — a blank name reverts to "Tab N". Slots use the same drag, tooltip and quick-move machinery as Inventory; with the stash open, a quick-move from Inventory lands in the current tab's first empty slot and one from the stash goes to Inventory. Tabs live in the profile, so backups and quarantine cover them (a quarantined stash item recovers into Inventory, not the stash). While any text field has focus, keyboard movement is ignored (`UiPanelStack.IsTyping`), so naming a tab doesn't walk the character.

**Not built:** stock-gating by progression, so Legendaries can't appear at the vendor or drop at level 1. Deferred together with the identical gap on enemy drops rather than solved twice.

## Tooltips

A shared `ItemTooltip` autoload replaces Godot's built-in `Control.TooltipText` everywhere — the built-in one lives in an internal popup window that closes itself on Escape, which read as flickering.

It's **event-driven, not polled**: `Register(control, getItem)` wires the control's real hover and focus signals — focus is what a controller moves — subscribes to `ItemDragController.Changed` to catch a slot's contents changing while the mouse never left, and treats the advanced-view modifier as a discrete input event. Only the panel's on-screen position tracks per frame, since that's a genuinely continuous quantity.

- **Hold `advanced_tooltip` (Alt / R3)** for the details, PoE2-style: the Prefix/Suffix headers, each mod's range, a right-aligned tier badge and the pin. The tooltip is always laid out with room for them, so holding Alt never changes its size or moves the text. Each mod is an `AffixRowView` row. Rows are single-line — wrapping created a circular width↔height loop with the auto-sizing parent. Hovering a tier badge opens a nested popup with the mod's full name and its `AffixTag[]`.
- **Hold `compare_item` (Shift / L3)** to show the equipped item(s) in the same slot alongside, up to 2 panels — 2 rather than 1 specifically for `Ring`'s dual slots, via `EquippedLoadout.GetEquipped(slot)` yielding both rings when asked for either. It's off Ctrl because Ctrl is the dodge roll, and comparing a ground item mid-level would roll the player.
- **While Alt or Shift is held, moving the mouse never closes the tooltip.** Only hovering another item replaces it; picking an item up hides it.
- **Position anchors to the control whose item is showing, not the mouse.** This is what lets the mouse catch the tooltip and move into it while a modifier holds it open, instead of the tooltip fleeing the cursor. While held open it also blocks the slots behind it and in the gap beside it. It flips right when there isn't room on the left, checked against the combined extent of the main panel plus the widest visible comparison panel. With no room on either side it takes the roomier one and covers the item rather than leaving the screen.
- For `Armor`, resolved Armor/Shield values show under the item name in a distinct blue so they read as a different kind of information.
- **Escape (or Circle) closes every open panel at once**, via `UiPanelStack.CloseAll()` — Godot stops delivering an input event once a handler marks it handled, so only the topmost panel used to see it. `BuildMenu` is the deliberate exception: it steps backward through its own wizard screens one at a time when it's the top panel, and is only swept away in full when something else is above it.

### Pinning

An item's tooltip in the Alt view, and every term's popup, has a pin in its top right corner that keeps it open without Alt.

- **Alt holds open the newest thing that isn't pinned:** the item's tooltip, or, for a term in something pinned, that term's popup. That's what lets the mouse travel to its pin.
- **Any number can be pinned.** The pin becomes an X, which closes that one; clicking outside them all, or closing the last panel, closes everything.
- **Pinning while comparing** pins the equipped items' tooltips too, each with its own pin.
- **Hovering other items still works**, and their tooltips draw over the pinned ones. An item that's already pinned doesn't open a second tooltip.

### Glossary terms

Game terms on an item are underlined, and pointing at one while the tooltip is held open or pinned explains it, as PoE 2 does with its keywords. The terms so far are every ability, Armor and Shield.

- **One description per term, used in full everywhere** (`Glossary`), so a popup and a future glossary screen can't disagree. An ability's is its own `Description`; every other term has an entry in `Glossary`. Numbers in an entry come from the game's own values, never typed in.
- **Text names a term by its id in square brackets:** `[armor]` shows the term's own name, `[armor|Armored]` shows "Armored". An id without an entry is an error.
- **A term's popup closes once the mouse is on neither the term nor the popup**, unless it's pinned or held open with Alt (Pinning, above).
- **Popups nest.** An entry can name other terms, in circles too. They're underlined from the start as a hint, but only open once the popup they're in is pinned. Pinning a term again replaces its earlier popup.
- **Not underlined where there's no mouse to point with**, on a ground item's tooltip, or on the crafting table's bars.
- **Not built:** entries for Statuses, ailments, reactions and stats; terms in the build menu's spell and rune descriptions; and a way for a controller to reach the terms, the same gap the tier badge's popup has.

### Glossary screen (not built, far off)

One place to look up every term, listing `Glossary`'s entries, where clicking a term in one goes to its own. **Open:** where it's opened from — the hub, the pause menu or both.

**Explicitly decided against:** a player damage-resistance/type system. It would require giving enemies damage types, which isn't needed unless itemization proves it is.
