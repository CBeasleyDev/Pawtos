# Pawtos — A Cat's Aegean Adventure (prototype)
# Pawtos: A Cat's Aegean Adventure

You're a cat on a little Greek island in the Aegean. You and your kitten sneak onto a fishing boat looking for breakfast, but the fishermen chase you overboard, and in the chaos your kitten disappears. Explore the island, collect evil eye coins, and follow the trail. Boss fights come later.

**Contents:** [Play](#play) · [How to play: rules](#how-to-play-rules) · [Controls](#controls) · [The first island I made: Aegean Cove](#the-first-island-i-made-aegean-cove) · [What's in the game](#whats-in-the-game) · [Code layout](#code-layout-assetspawtosscripts)

## Play

1. Open this folder in Unity **2022.3.62f2** (or another 2022.3 LTS version).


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
| --- | --- |
| Free the mouse cursor | Esc (click to recapture it) |
| Back to the spawn point (if stuck) | Shift+R |

## What's in the prototype
## The first island I made: Aegean Cove

Before `PawtosIsland`, I built a smaller prototype in **`Assets/Scenes/SampleScene.unity`**, run by **`Assets/Scripts/CatIslandAdventure.cs`**, with art from `Assets/Scripts/PawtosArtPass.cs`. **Aegean Cove** was the first island I made. It's where that prototype starts: a round island with whitewashed houses, a stone dock, a fisherman and a blue-sailed skiff. The same prototype later added two more islands, **Cypress Ridge** and **The Golden Strait**, plus a bazaar with an old city skyline across the strait.

To play it, open `SampleScene.unity` and press Play.
