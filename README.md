# CrawlAway (Boss Baby Edition)

CrawlAway is a VR horror crawl-escape game. You play as a baby who wakes up in a dark house with a monster on the loose. You have to crawl, hide and throw toys to get past it, climb the stairs, and find your parents' room upstairs before the monster catches you.

This is our COMP 590 final project. It grew out of our Assignment 6 escape-room prototype, [Escape House](https://github.com/meijoo/EscapeKitchen), and keeps its crawling movement and baby theme.

- **Team:** Zhi, Michelle, Hye-Rynn, Nithya
- **Course:** COMP 590: Virtual Reality and Game Development (UNC Chapel Hill, Fall 2026)
- **Engine:** Unity 6000.6.6f1 (URP) with the Meta XR SDK (Building Blocks)
- **Platform:** Meta Quest 3, hand tracking (no controllers)

## Links

- **Gameplay video (with narration):** https://www.youtube.com/watch?v=3ZB0zNDKg7c
- **Final report (GDD):** [Report/CrawlAway_GDD.pdf](Report/CrawlAway_GDD.pdf)
- **Final presentation slides:** https://canva.link/f04laxkr54r2gux

## Story and Goal

The baby falls asleep in its crib. When it wakes up, the house has gone dark and a monster is wandering the halls. The baby's goal is to reach Mom and Dad, who are asleep upstairs.

## How to Play

A short tutorial in the start room teaches each action before the game begins.

| Action | How |
|---|---|
| Start / continue | Pinch |
| Crawl | Make a fist on the floor and pull it toward you. Open your hand between strokes, and alternate hands. |
| Climb | Grab a climbable object (crib, chair, box, sofa) with both hands and pull down to lift yourself up |
| Grab and throw | Pinch or close your fist on a toy, then release while moving your hand |
| Light on / off | Clap your hands to toggle the baby's headlight |
| Push | Push furniture and doors with an open hand, or crawl into them |

## Gameplay

1. **Start room (nursery):** The tutorial teaches crawling, hiding, throwing and climbing. You climb into the crib and fall asleep.
2. **Monster reveal:** You wake up in the dark ("What is that???"), and the monster appears. You need to find the stairs to get to Mommy.
3. **Downstairs:** The monster patrols a fixed route and stops to look around. You can avoid it by hiding in open boxes or stun it by throwing toys.
4. **Stairs:** Once you step onto the first stair, the monster locks on and chases you, and hiding no longer works.
5. **Upstairs:** Two bedroom doors, and only one leads to your parents.

### Win and Lose Conditions

- **Win (Found Parents):** You crawl into the parents' room. The baby cries, Mom wakes up, sits up and reaches for the baby, the scary music changes to happy music, and "You found Mom and Dad!" appears.
- **Lose (Wrong Room):** You pick the wrong upstairs door. After a pause in the dark, the monster rises from behind the bed in a jumpscare and "Wrong room!" appears.
- **Lose (Caught):** The monster catches you. A jumpscare plays and the level restarts.

After either ending, clap (or wait) to play again.

### Why This Is a Game

CrawlAway has a clear goal (reach your parents), rules (the monster sees you in the open, hiding breaks its line of sight, and once you're on the stairs it won't give up), challenge (stealth, timing and physical crawling), and outcomes you can win or lose. These match the definitions of games discussed in class.

## How to Run

1. Clone the repository:
   ```bash
   git clone https://github.com/zyang310/CrawlAway.git
   ```
2. Open the project in Unity Hub with **Unity 6000.6.6f1**.
3. Open the main scene, `Assets/House.unity`.
4. Connect a Meta Quest 3 with hand tracking enabled. Press Play (via Link) or build to the headset.

**Editor shortcuts for testing:** `C` claps and `T` stuns the monster.

## Project Structure

```
Assets/
├── House.unity                  Main game scene
├── Game/
│   ├── Player/                  Crawling, hands, clap detection, headlight, crib intro/tutorial
│   ├── Interaction/             Grabbable, Climbable, Pushable, push-open doors
│   ├── Monster/                 Patrol, chase, toy-hit stun
│   ├── Stealth/                 Hiding spots, noise system, sound effects
│   └── World/                   Endings (parents' room / wrong room), dark lighting
├── Interior Objects (USE THIS)/ Furniture, toys, monster model, music
└── Scenes/Sandbox/              Each team member's test scene
```

## Asset Libraries and Attribution

- Free Wood Door Pack by Biostart: https://assetstore.unity.com/packages/3d/props/interior/free-wood-door-pack-280509
- Casual Character Collection 3 by Hodaart (parent characters)
- Stylized 3D Monster (monster model)
- Rubber Duck, Teddy Bear, and Blocks and Ball (throwable toys)
- Cardboard Box (Rigged) (hiding boxes)
- Poison Orb (particle effects)
- House Interior Stuff and Picture Frames (furniture and decor)
- Happy Music, Scary Music, and Monster Sound Effect
- Meta XR SDK (hand tracking and camera rig)

Thank you for playing!
