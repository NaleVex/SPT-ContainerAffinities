# Container Affinities

Client BepInEx mod for **SPT 4.1.6** that lets you assign handbook-tree affinity rules to stash cases and route items into matching cases with **modifier+RightClick** (Ctrl by default).

| | |
|--|--|
| **Author** | FunApple |
| **Plugin name** | `FunApple-ContainerAffinities` |
| **GUID** | `com.funapple.containeraffinities` |
| **Version** | `1.0.1` |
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
| `Plugin.cs` | BepInEx entry (`FunApple-ContainerAffinities` / `1.0.1`) |
| `Config/` | F12 settings + route modifier enum |
| `Data/` | External JSON rule store |
| `Services/` | Handbook tree, matching, routing, inventory helpers |
| `UI/` | Affinity editor, badge, icons |
| `Patches/` | Click routing, context menu, badge, equip guard, prune |
| `Assets/` | Badge + context-menu icons |

## Changelog

### 1.0.1

- Context menu entry shortened to **Affinities**

### 1.0.0

- First public release for SPT 4.1.6
- Case affinity editor + external JSON rules
- Modifier+RightClick routing (Ctrl / Alt / Shift) into matching cases
- Nested container routing, mail rewards support, optional stash fast-move fallback
- Case badge, context-menu icon, equip-guard clear prompt
