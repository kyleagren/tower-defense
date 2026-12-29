# Spells

## Ice Wall

A destructible blockade that physically blocks a lane — enemies that reach it attack it directly rather than routing around, and it blocks the player too. It also expires after a duration cap if never broken, so it can't wall off a lane forever unattended. Either way, the casting Ritual goes on cooldown before recasting; a wall reappearing later is a fresh `IceWall`, not the original reforming.

Implemented as a real `Spell` (`IceWallSpell`) so it goes through the existing placement/economy/rune pipeline, with `WallCastEffect` as a third `CastEffect` alongside Projectile and InstantHit. Placement is three stages — wall start, wall end, then a linked tower within `Range` of the wall's line. Destroying the tower frees the wall, since the wall is parented under the tower's spawn point. Each prospective segment position is validated against the `Obstacles` layer, and the whole preview flips red if any segment is invalid. The wall auto-segments between its two points (minimum 2) so a token-sized wall can't fully block a lane.

- **Shared with Earth Wall:** both are a `Wall` — segments along the line, the shared health pool, nearest-point targeting, breaking, the segment layout helpers and the `Expired`/`Destroyed` signals — and both place through `WallPlacementFlow`. `IceWall` adds the duration and its look; the spell picks which wall a cast raises (`WallCastData.CreateWall`), for the host's cast and every machine's copy alike. Every wall's segments rise out of the ground over 0.3s, a beat apart, and vary along the wall from numbers seeded by where each stands (`Wall.SeededAt`), so every machine shows the same wall; each kind adds its own touches in `AddSegmentVisualDetails` (looks only).
- **Looks like ice crystals:** each segment is a hexagonal crystal with a diamond tip, ±12% in height, twisted and leaning 2–6°, flanked by two smaller crystals leaning out from its foot, on a pale frost disc. Slightly see-through, with rim light, clearcoat and a faint cold glow. It shatters into ice shards when it breaks or melts.
- **Cost: the base covers the shortest wall, then each extra segment adds its own cost** — 15 for two segments, 25 for three, and so on, all scaled by the usual cost multipliers (`Wall.ChargedSegmentCount`). A wall can't be shorter than two segments, so the shortest one costs exactly the spell's listed base.
- **All of this lives with the spell, not in the generic placement code.** `IceWallSpell.CreatePlacementFlow` returns a `WallPlacementFlow`, which owns the endpoint stages, per-segment validation, the zone the tower must sit in, and the footprint marker. `RitualPlacer` knows nothing about walls. The picked endpoints become `WallPlacementData`, which the tower keeps and which folds into every resolve of its context — the endpoints onto `WallCastData`, the charged segments into its cost — so the cast, the trigger and the cost paid all read the same wall.

- **Health is one shared pool**, not per-segment: the wall owns segment health × count, any segment's damage drains it, and every segment breaks together.
- **`Expired` and `Destroyed` are two separate signals**, kept distinct so a future "explode on destruction" rune can react to one and not the other.
- **Casting is gated by a `CastTrigger` hook** rather than the usual nearest-enemy check. `WallProximityCastTrigger` waits for an enemy within range of _any point along the wall's line_ (read from `context.Wall`), so a long wall spanning lanes still triggers. The `CastTrigger` base is generic, so a future "if an enemy steps here" rune can add its own trigger; this particular one is wall-specific.
- **Cooldown doesn't start until the wall is gone** — a general mechanism, not wall-specific. `CastEffect` has an `IsOngoing` flag, and an ongoing effect calls `Ritual.ConcludeOngoingEffect()` once whatever it left behind is gone; `SpellInstance` has `BeginOngoingEffect()`/`EndOngoingEffect(cooldown)` folded into `CanCast`. `Ritual` only talks to the abstract surface and has no knowledge of walls.
- **Enemies commit to a wall** within a detection radius, path to whichever point on the wall's line is nearest their own position (not a shared center, so converging enemies don't all aim at one spot), and attack the nearest segment once in range.
- **Do not try rebaking the navmesh around an active wall.** It was tried and fully reverted: any valid detour means pathfinding walks everyone around the wall, defeating its entire purpose, and recomputing shortest paths as walls appear and vanish has no concept of "already committed to this route," so paths oscillate. Walls are pure physical blockers.
- **Known rough edge:** enemies packed densely at a wall's face visibly jitter, from many overlapping `CharacterBody3D`s plus `NavigationAgent3D` avoidance fighting over the same overlaps. Disabling enemy-vs-enemy collision was rejected — it would let enemies overlap freely and make AoE hit far more targets than intended. The likely fix is decoupling simulation position (used for AoE and targeting) from rendered position, smoothed toward it so a hard physics correction doesn't pop.

A rune that makes the wall explode on break is planned.

## Earth Wall

A lasting wall for maze-building: placed like Ice Wall, it stands until broken through and never expires. Enemies route around it, and attack it only when it's the only way to the objective. How it steers enemies — a travel cost under its footprint — and when it comes back after a breach are in [enemies.md](enemies.md), Lane steering and Earth Wall.

- **Looks like stone, not ice:** each segment is a five- or six-sided column, slightly tapered, ±8% in height, twisted and leaning 2–4°, ±5% in brightness, darker at the foot than the top (`earth_wall.gdshader`), with two or three rubble chunks at its foot, drawn 30% wider than its width so neighbours overlap. A breached shell also sinks 25cm and darkens. Segments are 2m wide against Ice Wall's 1.5m. The placement preview shows the same columns (all one height); its footprint outline is in its own colour, as every wall's is.
- **No gaps** (`WallCastData.Contiguous`): one more segment than Ice Wall's spacing would give, so neighbours are never further apart than a width, however far the wall is stretched. That segment is free — drawn and solid, but not priced or given health (`Wall.PricedSegmentCount`). Ice Wall keeps its own spacing and pricing.
- **Players walk through it**; enemies and their shots don't. See [enemies.md](enemies.md).
- **Not tough: 50 per segment.** An enemy hitting it is either a stray (unlucky) or walled in completely, and then it should fall quickly.
- **Broken through, it stays as a translucent shell** — not solid, costly or a target — and its Ritual counts as shrouded, until the wall rises again.
- **Raised at most once per wave** (`EarthWallCastTrigger`, off `Ritual.WaveOfLastCast` and `LevelContext.WaveServed`): the moment its Ritual stands, in Build after a breach, or mid-wave if it never rose for this one — a Ritual left broken through Build and repaired late still raises it. A breached wall has risen for its wave already, so it stays down until Build. A new wall clears any shell. Cooldown 0, so nothing else holds it.
- **No Physical Ritual look yet** — it uses the default appearance until `rituals/appearances/` has a Physical one.

## Ice Storm

Cold's first damage spell, and the one that makes Chill reachable. The Ritual calls hail down on its current target: damage lands across an area over a short window rather than in one instant, and a patch of `ChilledGround` is left behind that slows anything crossing it long after the hail stops.

- **Two independent things, spawned side by side.** `BombardmentCastEffect` drops a `Bombardment` and a `GroundEffect` at the same point; neither knows the other exists. That's what lets a rune leave chilled ground off something that isn't a bombardment at all, and lets a bombardment exist without leaving anything.
- **Damage is per second, not per cast.** Ticks land on each `TickInterval` mark that falls inside the storm's duration (0.2, 0.4, 0.6 for a 0.75s storm — a partial interval at the end earns nothing), each dealing damage-per-second × interval. So a longer duration means more total damage, the way PoE treats duration on damage over time, while the tick cadence — authored on the bombardment's scene beside the visual it drives — changes the rhythm, never the damage per second.
- **The storm slows nothing.** Being caught in it is worse than crossing the leftover ground because of the damage, not a bigger slow.
- **`ChillRune` stacks with the ground rather than competing.** `ChillAilment` and `ChilledGroundAilment` are separate types, so they take separate slots and multiply: 30% and 25% resolve to a 47.5% slow inside a rune-socketed storm, decaying to 25% once only the frozen ground remains.
- **Targeting is the spell default** (`ClosestToGoal`), which aims at the enemy furthest along the path — the front edge of a pack, and so the fewest enemies. Swarm, the "most enemies nearby" targeting rune, is the natural pairing for any bombardment, and Anchor pins it to a chokepoint.
- **Visual:** pale hail streaks falling down three nested open cylinders over the area (`falling_streaks.gdshader`, shared with Rain), and frost veins over the chilled ground (`frost.gdshader`, laid out in world space so a bigger patch shows more veins rather than stretched ones).

## Water Cannon

Water's first spell. The Ritual fires a short beam of water at its target, a cylinder running out to its range: three ticks 0.3s apart, starting the instant it fires, each damaging every enemy in the beam and pushing it slightly back along it. Every tick is an ordinary Water hit, so it lands Water Status down the whole line.

- **Fire-and-forget, like a bombardment.** The beam lasts 0.6s, well inside the cast time, and the cooldown starts at once — not an ongoing cast like Ice Wall.
- **The aim locks when it fires** and doesn't track. Range sets the length, Area the width (Expand fits), and the beam stops at the first terrain along it.
- **Hits are a shape query per tick, not an `Area3D`** (`Beam`, through `BeamCastEffect`), so the first tick lands the moment the beam appears instead of a physics step later.
- **The push is small enough not to count as crowd control**, so it has no per-enemy cooldown. Several cannons on one lane could stack into a soft stall; worth watching.
- **Visual:** noise streaming along the beam reads as water rushing outward, with white foam at its peaks and brighter edges (`water_beam.gdshader`).

## Gust

Wind's first spell: a small twister that travels along the ground through every enemy in its path, hitting each once and swirling any Status it finds ([reactions.md](reactions.md)).

- **A ground sweep, not a projectile** (`GroundSweep`, through `SweepCastEffect`). It starts at the Ritual's base, heads flat toward the target and follows the terrain up and down; a wall, or a drop deeper than one step, ends it. Not being a projectile keeps Salvo, Nova, Return, Pierce and Chain off it. Other ground-wind spells are meant to reuse it.
- **It lives for a duration, not a distance**, so reach is speed × duration: Velocity (which takes Projectile _or_ the `Traveling` tag) and duration gear both push it further. Expand widens it.
- **Infusion** (`WindInfusion`, declared by the `Infusion` component and shared with Wind Blade, Tornado and Tempest). The first enemy it touches carrying a Status hands it that element, locked for the rest of the sweep. Every hit after is 60% Wind, 40% that element (`BaseInfusionShare`) — Wind still leads, so it keeps swirling, and on an enemy with no Status the element's share paints it, so an infused Gust leaves its element down the line. Those hits can't set off reactions: reactions belong to runes, and a Gust carries none that fit.
- **Visual:** a short stack of broken, brush-like rings spinning off-center around a faint core, leaning forward as it goes (`WindRings`, shared with Tornado). Infused, a deeper, glowing version of the element's color climbs it from the ground up.
- **Damage numbers split for infused Wind only** — a hit that's Wind plus exactly one other element shows one number per color. Every other mix stays one number; the number cap means many small mixed hits would bury the screen.
- **Every machine runs the same movement against the same terrain**, so a copy follows the host's path from its starting point alone; only an infusion is sent on.

## Thunderbolt

A heavy single Lightning strike on a cooldown — enough to one-shot a Grunt. An instant hit whose arc comes down from high above the target (`InstantHitCastData.SkyStrikeHeight`) rather than out of the Ritual; the direction is purely visual. No `Chaining` tag, so Chain and Fork don't fit.

## Lightning Rail

A `Beam` with one instant tick and no push: a thin bar of lightning hitting everything along it once. Carries `Line`, like Water Cannon.

- **Visual:** one big jagged arc struck once down the length of the rail, about a kink a metre, held for 0.25s (`BeamArcs`, `lightning_rail_arc_visual.tscn`). Thicker and brighter than Thunderbolt's and less jittery, so it reads as a rail rather than Lightning Bolt's thin arc. A shader drawing crackling bolts on the beam's cylinder was tried and didn't match the rest of the game's lightning, which strikes once rather than crackling.

## Hydro Blade

Two Water hits on one target a short gap apart, drawn as an X.

- **Its own delivery** (`SlashCastEffect`). Later hits wait on a physics-step timer that pauses with the game, and are dropped if the target is gone by then.
- **Each slash is drawn in front of the body**, pushed out by its capsule radius, from its upper end down, tapered to a point at both ends (`slash.gdshader`). Every slash holds until the last has drawn, so the whole X clears at once.

## Ice Spear

A long projectile that pierces two enemies on its own, stacking with Pierce — the first non-round projectile ([architecture.md](architecture.md), Projectile shapes).

## Fire Burst

A tight 4×4 grid of small fire pellets at very short range, built to dump every pellet into one big target up close.

- **The grid is `ProjectileCastData.Rows`:** each projectile direction fires a column of pellets. Salvo therefore adds columns, and Nova makes a ring of them.
- **Pellets vanish at 3× the range from where they launched** (`ExpiryRangeMultiplier`) — room for a Chain jump, but no stray hits far down the lane.

## Tesla Coil

Arcs lightning from the Ritual to several enemies at once, in a few quick pulses, then a long cooldown.

- **Its own delivery** (`PulseCastEffect`). Targets are re-picked every pulse through `EnemyTargeting.FindTargets` — `FindTarget` run N times, excluding each pick from the next — so a kill hands its share to the next in line. A destroyed Ritual's remaining pulses do nothing.
- **It targets at random by default.** A targeting rune overrides that, and its damage bonus lands on every arc's target, since each was picked by the priority.
- **The arcs bow upward** (`ArcVisual.ArcHeight`), thinner than Lightning Bolt's.

## Lightning Strike

Strikes every enemy carrying Lightning Status within a radius of its target, all at once, each with its own bolt from the sky; enemies without the Status are left alone. It pays off beside anything that marks a crowd with Lightning — Tesla Coil, Lightning Rail, a chaining Lightning Bolt.

- **Its own delivery** (`StatusStrikeCastEffect`), aiming by default at enemies carrying Lightning first, through the same status-first priority the status targeting runes use.
- **It only fires when there's something to strike.** `StatusInRangeCastTrigger` holds the cast until an enemy in range and in sight carries the Status — inside its spot, for an Anchor Ritual. Each strike re-sets Lightning Status, which changes nothing.
- A thinner sky-arc than Thunderbolt's, so Thunderbolt keeps feeling the biggest.

## Meteor

Marks the ground where its target stands at cast time, drops a meteor onto it over a short delay, and lands one big Fire blast on whatever is inside the circle **when it lands**. Hard to land on purpose: Rituals that slow, freeze or wall the pack are what make it pay, and it's fine with hitting the third enemy in line instead.

- **Its own delivery** (`ImpactCastEffect`, placing a `DelayedImpact`). Each machine runs its own countdown, falling rock and landing from one message, which carries the casting Ritual's position so every screen sees the same approach; only the host deals the damage. The blast throws corpses outward and up.
- **The fall.** The rock comes in 35° off vertical, over the Ritual that cast it and heading away from it, so it reads as thrown from there. It starts slow and slams down (eased in), tumbles the way it travels, and carries an orange light that brightens as it nears, so the ground lights up before anyone looks up. Embers and smoke trail behind it in the world and finish on their own after it lands. The meteor is three-quarters the blast's radius and comes to rest on the spot as it lands.
- **The marker** (`meteor_marker.gdshader`) shows the blast's full edge from the start — where — and a fill growing out to meet it, brightest at its front — when — fading in over the first part of the fall.
- **The landing** (`MeteorLanding`): the dissolving explosion, a ring of fire racing out across the ground past the blast's edge with a scorch left behind that fades over 6s (Immolate's `ground_fire.gdshader`), embers and glowing rock debris thrown up, a flash lighting the area, and camera shake for anyone within 35m (`CameraShake`, below).
- **The rock** is a churning lava sphere (`meteor.gdshader`, two scrolling noise reads mapped from dark crust through orange to cracks bright enough to bloom, with a hot rim and a lumpy surface).
- **Camera shake** (`CameraShake`, a child of each Sentinel's camera) moves the view through the camera's offsets rather than moving the camera, so aim — rayed from the camera's position — never shakes. Impacts add trauma that falls off with distance and decays on its own; the shake goes as trauma squared, so small hits stay subtle. Anything heavy (Shield Slam, Immolate, a Brute's stomp) can call `CameraShake.FromImpact`. Off with the Options toggle.

## Rain

Zero damage: an area that sets Water Status on every enemy inside it, the moment one steps in and every second after. It sets the Status directly (`Enemy.SetStatus`, the counterpart to `RemoveStatus`) rather than landing a hit, so nothing reacts to it.

- **Always up by timing alone.** The field lasts exactly its cast time plus cooldown, so each new one lands as the last ends, re-centered on the current target — it follows the pack. Overlapping rain is harmless.
- **Its own delivery** (`FieldCastEffect`): a spell whose whole effect is the ground it leaves. Ice Storm's chilled ground goes through the same spawn helper.
- **Visual:** a faint puddle and a sparse, slow drizzle (`falling_streaks.gdshader` with rain settings).

## Black Ice

A slick dark patch where each enemy on it that isn't already down rolls a chance, on the patch's own one-second tick, to slip and be **knocked down** (`KnockedDownAilment`) — no moving, turning or attacking for a couple of seconds, its model tipped over. No roll on stepping on: the first comes on the patch's next tick.

- **No per-enemy cooldown** — the deliberate exception to hard-CC rule in [reactions.md](reactions.md) — so one enemy might go down repeatedly and another cross untouched. That variance is its identity next to Freeze and Electrocute.
- **Timed and targeted like Rain**, lasting its cast time plus cooldown so it's always up, re-landing on the pack. Anchor pins it to a chokepoint. A broken Ritual stops casting new patches; one already down runs out its time.
- **Visual:** the frost shader in dark, glossy colors.

## Wind Blade

A wide crescent of wind that cuts through three enemies before stopping, infusing like Gust (each blade on its own, so Salvo's blades can pick up different elements) and swirling like any Wind hit.

- **A crosswise projectile** ([architecture.md](architecture.md), Projectile shapes), so Pierce, Salvo, Chain and Return apply, Expand widens it, and Bearing fits.
- **Visual:** a solid crescent built in code (`CrescentBlade`: a lens-shaped cross-section swept across the span, bowed forward in the middle, pinched to points at the tips, built once per shape and shared), translucent green with a brighter rim (`wind_blade.gdshader`). Infusion tints it.

## Wind Blast

A short, wide gust out from the Ritual toward its target — 3.5m long, 4m wide — that hits everything in it once for a little Wind and shoves it straight away along the blast. Placed beside a lane and aimed across it (Bearing fits), it can tip an enemy off a nearby edge, but it slides them rather than throwing them.

- **A one-tick `Beam`**, like Lightning Rail: instant, stopping at the first terrain, with Expand widening it and Extend lengthening it.
- **The push** is flat, 2000 kg·m/s divided by mass like any knockback — about 4m on a Grunt, a little over 1m on a Brute. Meant to beat Shield Slam once a player builds a Ritual around it, without needing one early. Several on one lane could chain into a stall; worth watching.
- **It doesn't infuse**, unlike the other Wind spells, but every hit is Wind, so it swirls.
- **Visual:** a translucent wind-green block the size of the blast, fading out over 0.25s (`wind_blast.gdshader`, fed the blast's age through `Beam.FadeMesh`). Streaks rushing along it were tried and read worse than the plain block.

## Tornado

A tall twister that travels along the ground, picks enemies up and carries them to the end of its path. A `GroundSweep` like Gust (`Tornado`), so Velocity, Expand and duration gear all fit.

- **Travels from the Ritual toward its target**, so a badly placed one carries enemies closer to the objective. Placing it well is the skill, and Bearing fixes its direction.
- **Damages everything inside it on contact and every 0.5s after**, carried or not. Each tick is an ordinary small Wind hit, so it swirls. A held pack carrying a Status swirls on every tick, which multiplies the damage — the payoff for pairing it with another element, and the first thing to watch when tuning.
- **Infuses like Gust**, taking on the first Status it finds and marking everything it hits after with it. Infused ticks swirl for less, since less of each is Wind, so against a pack that already carries a Status this buys a reliable spread rather than more damage.
- **Draws enemies in to its center**, from out to twice its radius, so Expand widens it too. The pull is weak at its edge and outruns the tornado near the middle. Enemies keep walking against it, so a Grunt can only escape the outermost part, and heavier enemies are dragged less. It stops pulling while full, and leaves alone anyone who can't be lifted again yet.
- **Lifts only those that reach the center column**, up to 5. They spiral up and circle inside it, can't move, attack or be shoved, and can still be hit. Anyone past the cap only takes the damage, until a place frees up.
- **Too heavy to lift above 200kg**, so Brutes only take the damage and a slight drag.
- **Lets go where it ends**, nudging each enemy toward the nearest ground it can walk on; it re-paths once it lands.
- **Passes through Ice and Earth Walls, but its passengers don't:** one that snags on a wall falls out, so it can't carry a pack through a maze.
- **Can't be lifted again for 6s after** (`LiftedAilment`; [reactions.md](reactions.md), Crowd-control limits).
- **Visual:** a 4m funnel of Gust's broken rings, wide at the base, swaying and trailing behind as it travels. Dust spirals in from the pull's edge, showing its reach. Carried enemies tip over and spin.

## Tempest

A great storm summoned on its target that never moves: it lifts everyone inside, holds them circling for 10s, then drops them. Very long cooldown (35s). Its value is holding a whole pack still for other Rituals: long enough to be worth the wait, without being the default best crowd control.

- **A `Bombardment`** (`Tempest`), like Ice Storm, so Expand, Anchor and duration gear fit. It casts at whatever its target is, one Grunt included; placing it well is the player's job.
- **No limit on how many it holds**, and anyone who walks in while it lasts is picked up too. They circle spread out over distance and height, leaving the eye clear, and other Rituals can still hit them.
- **It simply lets go at the end.** The fall does no damage and no stun.
- **Enemies above 200kg stay on the ground**, slowed by 50% while inside (`WindsweptDebuff`).
- **Damage is 5 Wind a second**, infusing like Gust. Kept low because swirl grows with the size of the pack, and this pack has no cap.
- **Shares Tornado's 6s before an enemy can be lifted again**, so the two can't take turns. Both carry enemies through `EnemyCarrier`.
- **Visual:** a wide funnel of Tornado's broken rings, slightly darker and slower, open in the middle, under a turning ring of storm cloud (`storm_cloud.gdshader`). Streaks on the ground mark its edge and dust spirals in from it. The cloud gathers first and the wind drops out of it; it loosens and fades just before the drop. An infusion lights the cloud from inside and pours down the rings. No lightning in the cloud, since that would read as an infusion.

## Tsunami

A wide wave that rolls out from the Ritual straight toward its target, hitting each enemy it reaches once and carrying the light ones away with it. A `GroundSweep` (`Tsunami`), so Velocity and duration gear push it further and Expand widens it.

- **It doesn't follow the lane**, so where the Ritual stands decides whether enemies end up further back or closer to the objective. Bearing fixes its direction.
- **Light enemies ride the front** until the wave ends (`SweptAilment`), with no limit on how many. They can't move, attack or be shoved, and can still be hit.
- **Brutes, and anything else above 200kg, are washed over:** they take the damage and a 50% slow for 2s (`WashedOverDebuff`).
- **It lets go with its momentum.** Riders slide about a meter, which can take them over a ledge, then re-path.
- **Terrain breaks it piece by piece.** The wave is strips half a meter wide, each following the ground and crashing on its own at a wall or a drop, dropping only its own riders.
- **Passes through Ice and Earth Walls, but its riders don't**, like Tornado's passengers.
- **Can't be swept again for 6s after**, separately from being lifted, so a Tsunami can deliver a pack into a Tempest. The wave still damages an enemy it can't sweep.
- **Visual:** a 2m wave with a curling crest, foam and spray, one plane per strip bent by `tsunami.gdshader`, each strip's edges meeting its neighbours'. A crashed strip splashes and falls flat, leaving a wet sheen that fades. Riders tip back and bob.

## Flamethrower

A stream of fire poured down a line for 4s, hitting everything in it four times a second with no push. It rewards keeping enemies in the fire, so it pays off beside slows, walls, freezes and long straight lanes. Short reach: 6m.

- **It turns slowly to follow its target**, 45° a second, so a pack is swept along but a quick enemy close by can outrun it. It keeps a target until that enemy dies or can't be reached, then takes the Ritual's current one. Bearing fixes its direction instead.
- **Its own delivery** (`FlameCastEffect`, placing a `Flame`), sharing `Beam`'s shape and its stop at the first terrain through `BeamShape`. Extend lengthens it, Expand widens it, and duration gear keeps it burning longer.
- **An ongoing cast**, like Ice Wall: the cooldown starts when the fire stops. The cast time passes while it burns, so cast speed does nothing for it. A broken Ritual's flame goes out.
- **With nothing in range**, a manually activated one still fires, along its last aim.
- **Every tick is an ordinary Fire hit**, so enemies in it almost always carry Fire: strong beside another element, but it overwrites other Statuses just as fast. Worth watching with on-hit runes, which get up to 16 chances a cast.
- **Every machine runs its own flame** under its copy of the Ritual; the host sends only the aim, ten times a second.
- **Visual:** two nested shells of streaming fire (`flamethrower.gdshader`), narrow at the Ritual and widening to the damage's width, with embers, smoke at the far end and an orange glow on the ground. It surges out as it starts, and goes out from the Ritual end first.

## Frozen Orb

A ball of ice that races out from the Ritual, slows to a crawl once it reaches enemies, and pulses with cold every half second until it shatters for double damage. It delivers its damage to wherever the enemies are, so it's best against thick packs. A `GroundSweep` (`FrozenOrb`), so Velocity, Expand, duration gear and Bearing fit.

- **Straight toward its target, never homing.** Nothing is hit on the way out; the first pulse comes as it slows.
- **It slows for whichever comes first:** an enemy within 60% of its pulse radius, terrain in its way, or having traveled the spell's range. The last keeps a miss from carrying it down the map without pulsing.
- **Terrain holds it rather than ending it.** Against a wall or at the edge of a deep drop it stays put, pulsing until its time runs out. It passes through Ice and Earth Walls.
- **5s in all, travel included**, so a closer pack takes more pulses. No pulse lands within a quarter second of the shatter.
- **It doesn't slow enemies by itself**; that's Chill's job.
- **The host decides when it slows** and sends where. Every machine moves it and times its pulses from there.
- **Visual:** a spiked ball of cracked ice (`ice_orb.gdshader`) trailing mist and frost, spinning up just before it shatters. Thin icy lines swirl around it (`WindRings`), wound tight while it races out, opening to the pulse radius with streaks along its edge as it slows, and drawing back in just before the shatter. Each pulse is a ring of frost drawn onto the surfaces around it (`frost_pulse.gdshader`), so it follows slopes, shows the exact radius and dusts the enemies it passes over.

## Force Field

A dome over every Ritual within 5m, its own included. Attacks on them still land, but each one costs a charge: the attacker takes 40 Lightning, and every enemy in the dome is pushed out from its center. The only spell that reacts to a Ritual being hit. Niche by design: one Force Field against Shroud on four Rituals.

- **8 charges**, then the dome bursts and its 15s cooldown starts. It goes up as soon as its Ritual stands, and a field still up refills each Build phase. A pack attacking together can empty it in one volley; worth watching.
- **One charge per attack**, however many Rituals a Brute's swing hits or fields overlap; the field nearest the struck Ritual answers.
- **A Sapper sets it off by starting to channel**, since it never deals a hit. The shove cuts the channel, so against Sappers the field does protect while it lasts.
- **It falls if its own Ritual breaks**, after answering the blow that broke it.
- **The push** is 2000 kg·m/s, like Wind Blast's: about 4m on a Grunt, 1m on a Brute. Each enemy strays up to 10° to either side, so a pack fans out instead of landing in a heap. The attacker is pushed even from outside the dome. Attacks within 0.4s of each other push the crowd only once.
- **An ongoing cast** (`ForceFieldCastEffect`, raising a `ForceField`). Each retaliation is its own Resonance pulse, since one cast can stand for a whole wave.
- **Expand and area gear widen it.** `Spell.CentersOnRitual` keeps Extend, Far Resonance and Anchor off, since it has no reach and no spot to pick. Range only sets how far a Resonant one listens.
- **Placing it shows the dome, not a range circle**, as does holding Alt on it, so what's inside is what's covered.
- **Every machine runs its own field** under its copy of the Ritual; the host sends each retaliation.
- **Visual:** a faint purple dome (`force_field.gdshader`), brighter at its silhouette and where it meets the ground or a body. One spark per charge circles the Ritual; a retaliation fires one at the attacker as an arc, flashes the dome and rolls a ripple from its crown to the ground. The dome dims as charges go and breaks up when it bursts.

## Spells that never hit

Rain and Black Ice deal no damage, so `Spell.DealsHits` is false on both and every on-hit rune — Chill and all the reactions — refuses them; they'd otherwise sit socketed and silent.
