# Pawtos: A Cat's Aegean Adventure

You're a cat on a little Greek island in the Aegean. You and your kitten sneak onto a fishing boat looking for breakfast, but the fishermen chase you overboard, and in the chaos your kitten disappears. Explore the island, collect evil eye coins, and follow the trail. Boss fights come later.

**Contents:** [Play](#play) · [How to play: rules](#how-to-play-rules) · [Controls](#controls) · [The first island I made: Aegean Cove](#the-first-island-i-made-aegean-cove) · [What's in the game](#whats-in-the-game) · [Code layout](#code-layout-assetspawtosscripts)

## Play

1. Open this folder in Unity **2022.3.62f2** (or another 2022.3 LTS version).
2. Open **`Assets/Pawtos/Scenes/PawtosIsland.unity`**.
3. Press **Play**. Click or press Space to go through the story intro (Enter skips it).

Everything is generated when you press Play: terrain, village, trees, the cat, the coins and the UI. You don't need to import any assets.

## How to play: rules

These are the rules for the main game, the `PawtosIsland` scene.

- **Goal:** find your missing kitten. The story moves forward one step at a time, and the objective at the top of the screen always tells you where to go next:
  1. **Confront the fishermen** at the harbor. Walk up and press **E**. They tell you the kitten ran up the hill.
  2. **Follow the dirt path to the old windmill** and find your kitten's **blue collar with the silver bell**.
  3. **Explore.** Pawprints lead to the far shore, where someone carried the kitten off by boat. Boss fights to get it back are planned for later.
- **Evil eye coins:** walk into a coin to collect it. They're optional, but they keep bad luck away, and the game congratulates you when you've found every coin on the island.
- **Water:** you won't drown, but cats hate it. Paddle back to shore and press Space at a ledge to climb out.
- **Island cats** around the village give hints when you talk to them (**E**).
- **No game over:** you can't lose. If you get stuck, **Shift+R** puts you back at the spawn point.

## Controls

| Action | Input |
|---|---|
| Move / look | WASD / Mouse |
| Sprint / sneak | Shift / Ctrl or C |
| Jump | Space (tap = hop, **hold = crouch and charge a big leap**) |
| Pounce (long lunge) | Right mouse |
| Paw swat (knocks pots and cups off ledges) | Left mouse |
| Climb a ledge | Jump at it. The cat pulls itself up automatically |
| Climb a tree | Jump at the trunk: W/S climb, A/D circle, Space leaps off; climb to the top to reach the branches |
| Meow | Q (scatters the seagulls, annoys the fishermen) |
| Interact / talk | E |
| First / third person | V |
| Island map | M |
| Zoom | Mouse wheel |
| Show or hide the controls panel | H |
| Free the mouse cursor | Esc (click to recapture it) |
| Back to the spawn point (if stuck) | Shift+R |

## The first island I made: Aegean Cove

Before `PawtosIsland`, I built a smaller prototype in **`Assets/Scenes/SampleScene.unity`**, run by **`Assets/Scripts/CatIslandAdventure.cs`**, with art from `Assets/Scripts/PawtosArtPass.cs`. **Aegean Cove** was the first island I made. It's where that prototype starts: a round island with whitewashed houses, a stone dock, a fisherman and a blue-sailed skiff. The same prototype later added two more islands, **Cypress Ridge** and **The Golden Strait**, plus a bazaar with an old city skyline across the strait.

To play it, open `SampleScene.unity` and press Play.

### Rules of the prototype

- **Story:** a squall swept your ginger cat's kitten across the strait. Follow the trail island by island.
- **Clues have to be found in order, one per island:**
  1. **Aegean Cove:** the *silver fish scale*
  2. **Cypress Ridge:** the *blue kitten ribbon*
  3. **The Golden Strait:** the *brass ferry token*

  Clues are glowing orange orbs. Stand next to one and press **E** to pick it up. If you try a clue that's out of order, the game tells you to follow the island trail.
- **The fisherman** on Aegean Cove (press **E** next to him) tells you to take the skiff and follow the old ferry route.
- **Sailing:** walk up to the skiff and press **F** to board. **W/S** sails and **A/D** steers. Press **F** near a shore to land on the closest island.
- **Keepsakes:** each island has 10 (sea glass, moon shells, island feathers and fish treats, 30 in all). Walk over them to collect them. They're optional and only count toward your keepsake total.
- **Falling in the sea** sends you back to the last safe shore. There's no game over.
- **Winning:** after all 3 clues, your kitten appears by the bazaar harbor. Go to it and press **E** to reunite, then press **R** to play again.
- **Controls:** WASD move, mouse look, Space jump, V first or third person, E interact, F board or leave the skiff. A chart in the top-right shows you, the skiff, the clues you haven't found yet and the keepsakes.

## What's in the game

- **Island:** a sculpted terrain with beaches, meadows, rocks and dirt paths. There's a whitewashed village with blue domes, a church, a harbor pier with the fishermen's caïque, a taverna, a windmill on the hill and a hilltop chapel. You can climb the olive, pine and plane trees.
- **Cat moveset:** trot and gallop gait, sneak, charged leap, pounce, auto ledge-climb, tree climbing, swatting, meowing, swimming (badly), and settling into an idle "loaf" pose.
- **Evil eye coins:** spinning *mati* coins on rooftops, in trees, along the paths and on the beaches. The counter is in the top-left.
- **Minimap:** a circular overhead map (top-right) showing the cat, nearby coins, and the next objective (pinned to the edge when it's off the map). Press M for the full island map.
- **First-person view:** a cat's-eye view at head height. Your body still casts a shadow.
- **Story start:** confront the fishermen, follow the clue to the windmill, and find your kitten's collar. Island cats around the village give hints.

## Code layout (`Assets/Pawtos/Scripts`)

- `Core/PawtosGame.cs`: bootstrap, story stages, events, audio
- `Core/Proc.cs`: procedural meshes, textures, materials and synthesized sounds
- `Cat/CatController.cs`: the moveset (CharacterController based)
- `Cat/CatModel.cs`: the procedural cat model and its animation rig
- `Cat/CatCamera.cs`: orbit and first-person camera
- `World/IslandBuilder.cs`: builds the island; spots for coins, NPCs and the clue
- `World/EvilEyeCoin.cs`, `World/WorldActors.cs`: coins, fishermen, island cats, seagulls, props
- `UI/PawtosHUD.cs`: coin counter, minimap, island map, dialog, intro

## Customising and building

To change your cat's colors, select the **Pawtos Game** object in the scene and edit the colors in the Inspector.

> Building a standalone player: the materials are created at runtime with `Shader.Find`, so add **Standard**, **Skybox/Procedural** and **Nature/Terrain/Standard** under *Project Settings → Graphics → Always Included Shaders*.
