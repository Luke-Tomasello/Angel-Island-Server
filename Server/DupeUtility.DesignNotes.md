# DeepDupe — Architectural Design Notes

*Author: Adam (with GPT and Mikey). Started 11/24/2026. Status: DESIGN DISCUSSION — no implementation yet.*

A standing design note for the duplication engine (`Server/DupeUtility.cs`, `Server/Utility.ObjectCopy.cs`).
Captures evidence gathered from the codebase plus the architectural boundaries we've agreed on, so the
next round of work (and Cody) starts from facts, not speculation.

---

## Guiding principle (Adam)

> **Generalize the common case. Delegate the exceptional case. Fail safely when neither can satisfy the contract.**

Corollaries:

- DeepDupe is a **general-purpose** facility. Its job is the common case done simply and robustly.
- An item is in a far better position than DeepDupe to understand its own unusual construction or
  ownership semantics. We already have a polymorphic mechanism for this: the item's **`Dupe()` override**,
  which `DupeUtility.ConstructCopy` honors via `HasDupeOverride`.
- DeepDupe failing to duplicate an item is **not automatically a DeepDupe deficiency** — it may be a
  deficiency in that item's `Dupe()` implementation. Boats and addons are likely better served by proper
  `Dupe()` overrides than by teaching the general engine their internals.
- **Failing explicitly and safely is acceptable. Silently producing a malformed or incomplete duplicate
  is not.** (DeepDupe is already transactional: a child that cannot be duplicated throws and rolls back
  rather than returning a clone quietly missing items — `DeepDupeWorker`.)
- We will not let the requirements of a handful of exceptional item types drive the architecture of the
  general-purpose engine.

---

## Three distinct responsibilities

We are starting to see duplication decompose into three concerns. Keeping them separate is the point.

1. **Discovery** — *what belongs to this item's duplication graph?* Today: containment only
   (`Container.Items`, walked by `DeepDupeWorker`). Does **not** see component/owned-part references held
   in fields or collections (see evidence below).
2. **Construction** — *how is a copy of a given item built?* Today: `ConstructCopy` — a type's own
   `Dupe()` override if present, else known constructor patterns, else a `Static` of the same art.
   **Construction is a separate concern from discovery:** if an item's constructor builds its own parts,
   then discovering + duplicating the *originals* too would produce **redundant objects** (double-build).
   Any discovery mechanism must reconcile with construction, not fight it. Construction is also where a
   caller may choose a **type transformation** rather than a faithful copy (MirrorFelucca flattens
   `AddonComponent` -> `Static` for Trammel town deco — see below).

   **There are already two divergent, hand-rolled discovery walks in the tree:** DeepDupe's containment
   recursion (`DeepDupeWorker`) and MirrorFelucca's `DecomposeItemGraph` (walks `addon.Components` +
   `component.Addon`, cycle-guarded). That duplicated relationship-knowledge is the strongest argument for
   a *shared* discovery mechanism — stronger than the earlier "low exposure" read suggested.
3. **Relinking** — *after the graph is copied, repoint logical references to the copies.* **DONE and
   validated** (Core r1459, Tests r99): one authoritative `Utility.ItemReferenceProperties` walk shared by
   deep-dupe relink, MirrorFelucca relink, and validation; map-aware `DupeUtility.ValidateDupe`
   distinguishing a failed relink from a legitimately shared reference. DeepDupeTests 25/25 on TC.

Relinking is the solved, shared foundation. Discovery and construction are the open questions.

---

## Evidence from the codebase (11/24/2026)

### Component / owned-part references that containment misses

| Type | Owned-part reference | Shape | In containment? | Current dupe behavior |
|---|---|---|---|---|
| `BaseAddon` | `m_Components` (`AddonComponent`s) | **collection-valued** (`ArrayList`, `MoveToWorld` + `WriteItemList`); addon is not a `Container` | No | `Dupe(int)` override at `BaseAddon.cs:407` returns bare `new BaseAddon()`; component-copy **commented out** → empty shell, wrong subclass. **But the live path — MirrorFelucca — never calls this:** it decomposes (`DecomposeItemGraph`) + flattens each component to `Static` (line 492) |
| `AddonComponent` | `Addon` back-ref (`AddonComponent.cs:287`) | individual | No | uncattributed `[CommandProperty]` → enumerator treats as **relinkable** |
| `BaseBoat` | `Hold`, `TillerMan`, `PPlank`, `SPlank` | **individual** item refs (fields, built in ctor, hand-serialized) | No | no `Dupe` override, no attribute → general path would copy the hull and **drop all four** |
| `BaseDoor` | `Link` (paired door) | individual, **associative** (not owned) | No | `BaseDoor` copies its stored state; `Link` uncattributed → associative relink-if-in-map |

**Collection-valued (BaseAddon) vs individual (BaseBoat) ownership** is a real distinction (Adam/GPT): any
eventual declarative discovery mechanism would have to handle both shapes.

### The live addon-dupe path: MirrorFelucca (Felucca → Trammel town deco)

Addons **are** duplicated in the field, at scale — every Felucca→Trammel mirror run copies town deco
(spinning wheels, water troughs, etc.). MirrorFelucca does it **without** `BaseAddon.Dupe()`:

- **Discovery:** `DecomposeItemGraph` (`MirrorFelucca.cs:217`) hand-walks `addon.Components` and each
  `component.Addon` (cycle-guarded by a `HashSet`) — a second, addon-specific discovery walk independent
  of DeepDupe's containment recursion.
- **Construction:** each `AddonComponent` becomes `new Static(ac.ItemID)` (`MirrorFelucca.cs:492`) — a
  deliberate **type transformation** (flatten to static world geometry). Appropriate for Trammel town
  deco, which needn't be redeedable or interactive.

**Design direction (Adam, 11/24/26): "we may convert to statics."** I.e. make flatten-to-static the
general duplication answer for addons, rather than teaching the engine (or fixing `BaseAddon.Dupe()`) to
faithfully reconstruct an addon + its components. Consequences to weigh:
- It makes the `BaseAddon.Dupe()` latent bug moot for the paths that matter — the robust, simple answer is
  "an addon duplicates to its flattened static tiles," which the engine/caller can already produce.
- Trade-off: a flattened copy loses deed-ability, redeed, and any interactive/functional behavior. Fine
  for deco; a conscious choice if ever applied to a *functional* addon. Worth confirming whether every
  addon we care about duplicating is deco, or whether some need true reconstruction.
- It keeps **construction** as a per-context policy (flatten) while still arguing for a **shared
  discovery** walk (so DeepDupe and MirrorFelucca stop maintaining two).

### Hardcoded type knowledge already inside DeepDupe

- `AddonComponent` → `Static` under `DupeFlags.AddonToStatic` (`DupeUtility.cs:228`). **This is a type
  transformation, not merely a duplication special case** (MirrorFelucca collapses addon components into
  static world geometry). Do **not** assume it can or should be retired.
- Door state is copied by `BaseDoor`, which stores raw art IDs and the swing offset. See [Door copies](#door-copies).

### CopyableAttribute / CopyType semantics already in use

`CopyType` (`Server/Attributes.cs`) expresses three of four conceivable classes:

- **`DoNotCopy`** — drop on copy (runtime/transient/ownership). Widely used: `Item.cs`, `Mobile.cs`,
  trigger/controller runtime links (`AnimationController`, `Broadcaster`, `MotionController`,
  `TollController`, state controllers).
- **`DoNotRelink`** — copy the value but keep it pointing at the **shared original** (intentional sharing).
  Used by Spawner templates (`Spawner.Properties.cs`, `Spawner.Templates.cs`), `ChestItemspawner`,
  `ForSaleSign`.
- **`Copy`** (default) — copy and relink-if-in-map (associative). Everything else.
- **MISSING:** any declaration meaning *"this reference is an owned part — duplicate its target into this
  graph."* Today that gap is filled by per-type `Dupe()` overrides and the hardcoded `DupeUtility`
  branches above.

(Note: `CopyType` is declared twice — `Server/Attributes.cs:51` and a duplicate in
`scripts/Engines/AIMusicSystem/Host/AimsHost.cs:509`. Minor; noted for awareness.)

---

## `BaseAddon.Dupe()` — history of the commented-out component-copy

`svn blame` attributes the commented block (`BaseAddon.cs:409-413`) to **r1 — the initial SVN import
(2024-08-12)**. It was **not** disabled during this project's tracked history; it arrived commented-out as
inherited RunUO / Angel Island legacy code. **SVN holds no rationale** — any "why" predates version control.

A detail in the dead code itself: `new_addon.Components.Add(component)` adds the **existing** component
*instances* to the new addon's list — references, not clones. As written it would **alias** the same
components into two addons, which is itself a bug. That is a plausible reason it was left disabled
(*inference, not recorded fact*).

**Consequence for any fix:** the live duplication path (MirrorFelucca) already sidesteps this override via
decompose + flatten-to-static, so the broken override causes no current field damage. Two candidate
remedies, per the guiding principle:
- **Convert-to-statics (Adam's current lean):** make flatten-to-static the general dupe answer for addons;
  the broken `Dupe()` override becomes moot. Simplest and most robust for deco; loses redeed/interactivity.
- **Correct `Dupe()` override:** construct fresh, clone each component, place + relink — only if some
  addon genuinely needs a faithful, functional clone.
Before implementing either, check the "clumsy / deed-as-a-hack" addon-dupe path Adam recalls (there may be
a caller that *does* lean on `BaseAddon.Dupe()` or a redeed hack) so we know which addons need which
outcome.

---

## Plan: a faithful `BaseAddon.Dupe()` (Adam, 11/24/26)

Adam: flatten-to-static has real negatives (a static spinning wheel won't spin; a static water trough
won't fill a pitcher). The flatten was likely a workaround for not cracking `BaseAddon.Dupe()`. It isn't
hard: addons build their own components in a `[Constructable]` ctor
(e.g. `SpinningwheelEastAddon()` -> `AddComponent(new AddonComponent(0x1019),0,0,0)`), so reconstructing
the derived type reproduces **functional** components.

**Correct `BaseAddon.Dupe()` (common case):**
1. `Activator.CreateInstance(GetType())` — build the **real derived type** (not base `BaseAddon`); its ctor
   re-runs `AddComponent`, yielding live components (spins, fills, etc.).
2. Copy addon-level properties (hue, Name, …) onto the copy.
3. Reconcile per-component customization: pair source↔new components positionally (by `Offset`) and copy
   per-component overrides (hue, changed `ItemID`, `ShareHue`).

**Current bugs it replaces:** `new BaseAddon()` (wrong/base type, no components) and the commented
instance-aliasing copy.

**Edge cases → delegate / fail safely (the principle):**
- No parameterless/`[Constructable]` ctor → `CreateInstance` fails → return null, let DeepDupe roll back
  (explicit + safe), never a shell.
- Data-driven addons (`XmlAddon`, `AddonComponentEntry[]`) → their **own `Dupe()` override** clones the
  entry set; don't teach the base engine their internals.

No reflection discovery or owned-part annotation needed for this — construction (ctor reconstruct) answers
it. Discovery consolidation remains a separate, independent question.

**Staged (Adam's outline):**
1. Fix `BaseAddon.Dupe()` per above.
2. `[DupeAddon` command (`scripts/Commands`) — manual proof: clone beside original; wheel still spins,
   trough still fills.
3. `AddonDupeTests` harness (TC-gated, stock types, to svn): right derived type, right component count,
   components not aliased (distinct objects + serials), functional behavior (`BeginSpin` toggles ItemIDs),
   no leak on delete. Run on TC via the bridge.
4. Fold in: it's in `BaseAddon.Dupe()`, so DeepDupe/MirrorFelucca pick it up polymorphically. Add an
   **opt-in** flatten-to-static `DupeFlag` for callers that want deco statics (MirrorFelucca town deco) —
   **NOT the default**; default = faithful functional clone.

## Open questions / decisions deferred

1. **Does reflection-based discovery + an "owned-part" annotation carry enough general-purpose value to
   justify introduction?** Reconsidered in light of the principle above. Correction to an earlier read:
   addon duplication is **not** low-exposure — MirrorFelucca duplicates addons at scale (town deco). But
   it does so via its own decompose + flatten-to-static policy, not `BaseAddon.Dupe()`. So the real pull
   toward a shared mechanism is **discovery** (two hand-rolled walks exist today), while **construction**
   stays a per-context choice. Adam's current lean on construction: **convert addons to statics** rather
   than reconstruct. Still open whether a *declarative* owned-part annotation beats keeping discovery
   knowledge in the handful of types/callers that need it — a few exceptional types must not drive the
   engine's architecture.
2. If discovery ever becomes declarative, it must handle **both** collection-valued and individual
   ownership, and must **reconcile with construction** (avoid double-build).
3. `AddonToStatic` remains an explicit type transformation. See [Door copies](#door-copies) for the door copy contract.
4. The `BaseAddon.Dupe()` latent bug is fixable on its own merits (as a proper override) — but only after
   the practical-exposure investigation above.

## Door copies

Doors construct the same concrete type and copy their stored art, swing, and lock state.
A door with custom construction can provide a copy constructor that takes its own type.
Ordinary doors use their parameterless or facing constructor. An open copy keeps its current
position and has its own close timer.

A house-door addon owns the door its constructor creates. Its duplicate copies the door's
state into that attachment. Deep dupe and F2T map the original attachment to its copy before
relinking references, including the Link between two doors copied together.

## What is settled

- Relinking is consolidated, map-aware, and validated (Core r1459 / Tests r99; 25/25 on TC).
- The engine stays general-purpose and transactional; it delegates to `Dupe()` and fails safely.
- No implementation changes pending in this thread. Evidence preserved; boundaries established.
