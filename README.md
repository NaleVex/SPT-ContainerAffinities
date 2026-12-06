# Container Affinities

Client BepInEx mod for **SPT 4.1.6** that lets you assign handbook-tree affinity rules to stash cases and route items into matching cases with **modifier+RightClick** (Ctrl by default).

| | |
|--|--|
| **Author** | FunApple |
| **Plugin name** | `FunApple-ContainerAffinities` |
| **GUID** | `com.funapple.containeraffinities` |
| **Version** | `1.1.0` |
| **Type** | Client only |
| **Dependencies** | SPT (`com.SPT.core` / BepInEx) |
| **License** | [MIT](LICENSE) |
| **Source** | https://github.com/NaleVex/SPT-ContainerAffinities |

## Features

- Per-case affinity lists using the flea/handbook category tree
- Node states: None / All / Specific / Active by parent
- Tree limited to what the case’s vanilla filters allow (hidden built-in insert categories excluded)
- **modifier+RightClick** an item (character, loose stash, nested containers, or mail rewards) → first matching case (top→bottom, left→right; nested ruled cases included)
- Optional character/rewards fallback: vanilla Ctrl+LeftClick fast-move into stash when no case matches
- Stash loose with no match (and fallback off): nothing
- Badge on affinity cases: icon + allow-set template count
- Taking an affinity case onto your character asks confirmation and clears rules
- Rules stored in external JSON (uninstall-safe; nothing written onto item data)

## Installation

1. Download the latest release `.zip` from [GitHub Releases](https://github.com/NaleVex/SPT-ContainerAffinities/releases) or The Forge.
2. Extract it into your SPT root folder (the folder that contains `BepInEx` and `EscapeFromTarkov.exe`).
3. Confirm this path exists after extract:

   `BepInEx/plugins/ContainerAffinities/ContainerAffinities.dll`

4. Launch the game. Open F12 → **FunApple-ContainerAffinities** to configure.

## Usage

1. Right-click a stash case → **Affinities**.
2. Toggle handbook groups/items (icons cycle states), then **Save**.
3. Hold your chosen modifier + **RightClick** loot on your character, in stash, or on the mail rewards screen to auto-route into the first matching case.

Rules file: `BepInEx/config/com.funapple.containeraffinities.rules.json`

### F12 settings

| Setting | Default | Purpose |
|--------|---------|---------|
| Enabled | true | Master on/off |
| ShowBadge | true | Case badge with allow-set count |
| RouteModifier | Ctrl | Modifier held with RightClick to route (Ctrl / Alt / Shift). Plain RightClick always keeps the context menu |
| FallbackFastMoveToStash | true | Character or mail rewards: if no case matches, use vanilla Ctrl+LeftClick fast-move into stash |

## Uninstall

Delete `BepInEx/plugins/ContainerAffinities/` and optionally:

- `BepInEx/config/com.funapple.containeraffinities.cfg`
- `BepInEx/config/com.funapple.containeraffinities.rules.json`

## Build (developers)

Requires a local SPT install next to this repo (or set `SptDir` when building). The `.csproj` defaults to two folders up from this project → SPT root.

```powershell
dotnet build -c Release
```

Release packaging:

```powershell
powershell -ExecutionPolicy Bypass -File .\package-release.ps1
```

Output deploys locally to `BepInEx/plugins/ContainerAffinities/` and writes a Forge-ready zip under `dist/`.

## Project layout

| Path | Role |
|------|------|
| `Plugin.cs` | BepInEx entry (`FunApple-ContainerAffinities` / `1.1.0`) |
| `Config/` | F12 settings + route modifier enum |
| `Data/` | External JSON rule store |
| `Services/` | Handbook tree, matching, routing, inventory helpers |
| `UI/` | Affinity editor, badge, icons |
| `Patches/` | Click routing, context menu, badge, equip guard, prune |
| `Assets/` | Badge + context-menu icons |

## Changelog

### 1.1.0

**Routing**

- **Stacking.** Routing now tries to stack onto an existing matching stack (ammo, money, etc.) before using a free slot, so a case with no free slots can still accept items that stack onto what it already holds.
- **Partial stacks.** If the target stack fills up before your whole stack is moved, the part that fits is moved and the leftover is routed again as a new batch. The leftover goes to the next stack, the next matching case, or a free slot, in that order.

**Editor**

- **Bulk toggle while searching.** When the search box is not empty, the footer button changes from "Collapse all" to **All on (N)** or **All off (N)**. It switches every individual item still shown by the search at once, for example all 5.56 ammo. N is the number of items shown. It reads "All off" only when every shown item is already on. Groups are not affected. With no search text it is still "Collapse all".
- **Clearer item states.** Turning off one item whose group is set to "All" now turns the group's other items from blue (on because of the group) to green (on by themselves). This keeps them on instead of silently changing them.
- **Yellow group marker.** A group with at least one individually selected item now shows yellow, so you can tell something inside it is selected even when the group itself is not "All".
- **Collapsed start.** A case with no rules opens with every group collapsed.
- **Hidden categories removed.** Hidden built-in groups (such as the raw-id insert categories) are no longer listed.

**Fixes**

- **Affinities lost when switching profiles.** Rules are now stored per profile. Rules from earlier versions are migrated to your profile automatically. Cleanup of rules for containers that no longer exist now only touches the active profile, so it can't delete another profile's rules.
- **Badge.** The badge is fixed at the top-left of the case with a fixed size and a thin outline. Counts above 999 show as "999+". It now updates as soon as rules or settings change, instead of only after the stash redraws.
### 1.0.1

- Context menu entry shortened to **Affinities**

### 1.0.0

- First public release for SPT 4.1.6
- Case affinity editor + external JSON rules
- Modifier+RightClick routing (Ctrl / Alt / Shift) into matching cases
- Nested container routing, mail rewards support, optional stash fast-move fallback
- Case badge, context-menu icon, equip-guard clear prompt
