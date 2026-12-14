# Pawtos: A Cat's Aegean Adventure — Game Design Document

**Author:** Christian Beasley (CBeasleyDev) · **Course:** Final Game Project · **Engine:** Unity 2022.3 LTS
**Framework:** Jesse Schell's Elemental Tetrad (Mechanics, Story, Aesthetics, Technology)

---

## 1. Concept and pitch

**Elevator pitch:** You're a ginger cat on a sun-bleached Greek island. Your kitten vanished when the fishermen chased you off their boat, and now you have to sneak, pounce, climb and meow your way across the island to bring it home.

- **Genre:** 3D third-person exploration / cozy adventure (light platforming, no combat in the core game)
- **Target player:** Players aged 10+ who like relaxed exploration and collecting, and anyone who has watched a cat knock a cup off a table. Sessions of 20–40 minutes.
- **Similar games:** *Stray* meets *A Short Hike*: a cat's-eye view of a lived-in place, wrapped in the small-island, no-pressure exploration of *A Short Hike*. A dash of *Little Kitty, Big City* for the mischief.

## 2. Framework analysis: the Elemental Tetrad

I chose the Tetrad over MDA because technology is a big part of this project: the whole island, the cat, its textures and its sounds are generated in code at runtime. The Tetrad gives that element its own place in the design.

### Mechanics
- **Cat moveset:** trot/gallop, sneak, tap-hop or hold-to-charge leap, pounce lunge, automatic ledge climb, tree climbing, paw swat, meow, and (bad) swimming.
- **Objective chain:** the story advances one stage at a time; an objective line and minimap marker always point to the next goal.
- **Collectibles:** evil eye (mati) coins hidden on rooftops, trees, paths and beaches. Optional, but counted.
- **Social:** talk (E) to fishermen and island cats for clues and hints.
- **No fail state:** you can't die or lose. Water pushes you back to shore and Shift+R resets you to spawn.

### Story
A cat and its kitten sneak onto a fishing caïque looking for breakfast. The fishermen chase them overboard and, in the chaos, the kitten disappears. The cat confronts the fishermen, follows their tip to the windmill, finds the kitten's blue collar with a silver bell, then follows pawprints to the far shore, where someone rowed the kitten out to the lighthouse islet. The cat stows away on the caïque, climbs the lighthouse and reunites with the kitten. The story is told through short dialog boxes and the environment (pawprints, the dropped collar) rather than cutscenes.

### Aesthetics
The target feeling is **discovery and gentle fantasy**: "being a cat on holiday." Whitewashed houses with blue domes, olive and cypress trees, turquoise water and warm afternoon light. Mischief (swatting cups, scattering gulls) is the comedy; the reunion is the emotional payoff.

### Technology
Unity 2022.3 LTS with the built-in render pipeline. Everything is procedural: `IslandBuilder` sculpts the terrain and places the village; `Proc` builds meshes, textures, materials and synthesized sounds; `CatModel` builds the cat and its rig. No imported assets means a tiny repo and fast iteration, but it means art polish must be done in code.

### How they support each other
The mechanics *are* the story: a cat's abilities (climbing, sneaking, meowing) are exactly the verbs needed to follow the trail, and the stowaway stage uses the meow to scatter gulls and distract the fishermen. The aesthetic of a calm island justifies the no-fail-state design. Procedural technology lets one developer build a whole village and island in a semester, and it shapes the art style toward clean low-poly forms.

## 3. Core gameplay loop

Moment to moment, the player **reads the objective → explores toward it → uses a cat ability to get past an obstacle → finds a clue or coin → the story advances**. Coins and climbable rooftops pull the player off the main path, which feeds more exploration.

```mermaid
flowchart LR
    A[Read objective / talk to NPC] --> B[Explore the island]
    B --> C[Use cat ability: climb, leap, sneak, meow]
    C --> D{Found something?}
    D -- Evil eye coin --> E[Coin counter +1]
    D -- Story clue --> F[Next story stage]
    E --> B
    F --> A
```

What keeps them playing: the next clue is always visible on the minimap, coins reward curiosity, and every rooftop and tree is reachable.

## 4. Controls (keyboard and mouse, Windows/macOS)

| Input | Action |
|---|---|
| W A S D / Mouse | Move / look |
| Shift | Sprint (gallop) |
| Ctrl or C | Sneak |
| Space | Jump: tap to hop, hold to crouch and charge a big leap; leap off a tree; climb out of water at a ledge |
| Right mouse | Pounce (long lunge) |
| Left mouse | Paw swat (knocks pots and cups off ledges) |
| Jump at a ledge | Auto-climb |
| Jump at a tree trunk, then W/S, A/D | Climb up/down, circle the trunk |
| Q | Meow (scatters seagulls, annoys fishermen) |
| E | Interact / talk |
| V | Toggle first / third person |
| M | Full island map |
| Mouse wheel | Camera zoom |
| H | Show/hide controls panel |
| Esc | Free the cursor / pause menu |
| Shift + R | Return to spawn if stuck |

*Should-have:* gamepad support (left stick move, right stick camera, A jump, X swat, B sneak, Y meow, RB pounce).

## 5. Look and feel

- **Art style:** 3D low-poly, flat-shaded procedural meshes; chunky readable shapes rather than realism.
- **Palette:**

| Role | Color | Hex |
|---|---|---|
| Whitewash walls | Chalk white | `#F4F1EA` |
| Domes, shutters, evil eye | Aegean blue | `#1E5AA8` |
| Shallow sea | Turquoise | `#3FC1C9` |
| Cat fur | Ginger | `#E07A2F` |
| Path and rock | Sand / ochre | `#D9B77E` |
| Olive trees | Sage green | `#7A8B4A` |
| Accent (bougainvillea) | Magenta | `#C0307A` |

- **Camera:** third-person orbit camera behind the cat (mouse wheel zoom) with a first-person cat's-eye option at head height.
- **UI / HUD:** coin counter top-left, circular minimap top-right with objective pinned to the edge, objective line top-center, dialog box bottom-center, controls panel toggled with H. Full-screen island map on M.
- **Audio:** synthesized waves and wind ambience, a light bouzouki-style music loop (Should-have), and cat SFX: meow, paw steps, splash, the kitten's bell.
- **Mood board / references:** Santorini and Mykonos villages (whitewash and blue domes), *Stray* (cat camera), *A Short Hike* (low-poly island). Screenshots of the current build live in `Docs/` (see the "Mood board and screenshots" issue).

## 6. Game world and content

**PawtosIsland** (main scene) contains: beaches and meadows, a dirt path up the hill, a whitewashed village with blue domes, a church, the harbor pier with the fishermen's caïque, a taverna, the old windmill, a hilltop chapel, and climbable olive, pine and plane trees. The **lighthouse islet** offshore is the final area.

- **Player:** the ginger cat (colors editable in the Inspector).
- **Kitten:** small grey-and-white kitten with a blue collar and silver bell.
- **NPCs:** two fishermen (give the first clue; can be distracted), island cats in the village (hints), seagulls (scatter when you meow).
- **Items:** evil eye coins; the blue collar (story clue).
- **Obstacles, not enemies:** water, high ledges, and the fishermen guarding the caïque. *Nice-to-have:* the Gull King, a giant seagull boss on the lighthouse.

**Story stages:**
1. Confront the fishermen at the harbor (E).
2. Climb to the windmill and find the blue collar.
3. Follow pawprints to the far shore and learn the kitten was rowed out to the lighthouse.
4. Stow away on the caïque: meow to scatter the gulls, then sneak aboard while the fishermen are distracted.
5. Climb the lighthouse and reunite with the kitten.

## 7. Win/lose conditions and progression

- **Start:** title menu → story intro (click/Space to advance, Enter to skip) → spawn on the beach.
- **Win:** reach the kitten at the top of the lighthouse and press E. The end screen shows coins found out of the total and time played, with Play Again and Quit.
- **Lose:** none, by design. Falling in the water or getting stuck only costs time.
- **Progression:** difficulty rises through traversal. Early stages are on flat paths; the windmill needs ledge climbing; the stowaway stage needs sneaking and timing; the lighthouse needs charged leaps and precise climbing. Rewards are story beats plus coins, with a congratulations message for finding every coin.

## 8. Technical scope

- **Engine:** Unity 2022.3.62f2 (2022.3 LTS), built-in render pipeline, C#.
- **Target platform:** Windows standalone (primary), macOS (secondary); keyboard and mouse.
- **Code:** `Assets/Pawtos/Scripts` — `Core/PawtosGame.cs` (bootstrap, story, audio), `Core/Proc.cs` (procedural meshes/textures/sounds), `Cat/CatController.cs`, `Cat/CatModel.cs`, `Cat/CatCamera.cs`, `World/IslandBuilder.cs`, `World/EvilEyeCoin.cs`, `World/WorldActors.cs`, `UI/PawtosHUD.cs`.
- **Build note:** materials use `Shader.Find`, so Standard, Skybox/Procedural and Nature/Terrain/Standard must be in Always Included Shaders.
- **Packages and tools:** Unity Input System (for gamepad, Should-have), TextMeshPro (menus), Git + GitHub Projects for planning, Visual Studio / VS Code.
- **Third-party assets:** none at present; all art and audio are generated in code. Any music or SFX added later will be CC0 or CC-BY and credited here and in the in-game credits.
